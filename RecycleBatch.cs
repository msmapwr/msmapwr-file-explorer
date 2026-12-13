using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MFE;

internal static class RecycleBatch
{
    internal record Entry(string Original, string BinPath, Guid Id, Guid ParentId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share,
        nint security, uint creation, uint flags, nint template);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint size, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct Identity { public ulong Volume; public Guid Id; }

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out Identity id, uint size);

    private static SafeFileHandle Open(string path)
    {
        var file = CreateFileW(path, 0, 7, 0, 3, 0x02000000, 0); // OPEN_EXISTING, BACKUP_SEMANTICS
        if (file.IsInvalid) throw new IOException($"无法验证 {path}");
        return file;
    }

    private static Guid Id(SafeFileHandle file) =>
        GetFileInformationByHandleEx(file, 18, out var id, 24) ? id.Id : throw new IOException("无法读取文件标识。");

    private static string Current(SafeFileHandle file)
    {
        var buffer = new StringBuilder(1024);
        var length = GetFinalPathNameByHandleW(file, buffer, 1024, 0);
        return length is > 4 and < 1024 ? buffer.ToString()[4..] : "";
    }

    private static Guid CheckedId(string path)
    {
        using var file = Open(path);
        if (!Current(file).Equals(path, StringComparison.OrdinalIgnoreCase))
            throw new IOException("不支持通过链接操作。");
        return Id(file);
    }

    internal static async Task<List<Entry>> Delete(FileEntry[] items)
    {
        var parent = Path.GetDirectoryName(items[0].Path)!;
        var drive = new DriveInfo(parent);
        var bin = Path.Combine(drive.Name, "$Recycle.Bin") + "\\";
        if (drive.DriveType != DriveType.Fixed || drive.DriveFormat != "NTFS" ||
            items.Any(x => x.Path.Length >= 248 || x.Path.StartsWith(bin, StringComparison.OrdinalIgnoreCase) ||
                x.Path.Equals(bin.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
            throw new IOException("只支持固定 NTFS 卷上的普通短路径，不能操作回收站内部。");

        var parentId = CheckedId(parent);
        var handles = new List<(string Path, SafeFileHandle File, Guid Id)>();
        try
        {
            foreach (var item in items)
            {
                if (File.GetLastWriteTimeUtc(item.Path) != item.Modified ||
                    File.GetAttributes(item.Path).HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException("项目已更改或为链接，请刷新后检查。");
                var file = Open(item.Path);
                try
                {
                    if (!Current(file).Equals(item.Path, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("无法确认项目位置。");
                    handles.Add((item.Path, file, Id(file)));
                }
                catch { file.Dispose(); throw; }
            }
            await ShellTransfer.Recycle(items.Select(x => x.Path).ToArray());
            List<Entry> result = [];
            foreach (var h in handles)
            {
                var path = Current(h.File);
                if (path.StartsWith(bin, StringComparison.OrdinalIgnoreCase))
                    result.Add(new(h.Path, path, h.Id, parentId));
            }
            return result;
        }
        finally { foreach (var h in handles) h.File.Dispose(); }
    }

    internal static List<Entry> Restore(List<Entry> batch)
    {
        var pending = batch.ToDictionary(x => x.BinPath, StringComparer.OrdinalIgnoreCase);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        dynamic bin = shell.NameSpace(10);
        // Snapshot the matching Shell items before modifying the collection.
        List<(Entry Entry, object Item)> matches = [];
        foreach (dynamic item in bin.Items())
        {
            if (pending.TryGetValue((string)item.Path, out Entry? entry))
                matches.Add((entry, item));
            if (matches.Count == pending.Count) break;
        }
        foreach (var (entry, item) in matches)
        {
            try
            {
                var parent = Path.GetDirectoryName(entry.Original)!;
                if (Path.Exists(entry.Original) || CheckedId(parent) != entry.ParentId ||
                    CheckedId(entry.BinPath) != entry.Id) continue;
                ((dynamic)item).InvokeVerb("undelete");
                for (int i = 0; i < 40 && !Path.Exists(entry.Original); i++) Thread.Sleep(50);
                if (CheckedId(entry.Original) == entry.Id) pending.Remove(entry.BinPath);
            }
            catch (Exception e) when (e is IOException or COMException or UnauthorizedAccessException) { }
        }
        return pending.Values.ToList();
    }
}
