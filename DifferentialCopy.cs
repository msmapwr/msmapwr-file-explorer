using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MFE;

internal sealed class DifferentialCopy(bool replaceChanged, bool verify, IProgress<string> progress, CancellationToken token)
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly byte[] hashBuffer = new byte[128 * 1024];
    private long lastUpdate;
    private long bytes;
    private int copied;
    private int skipped;

    private delegate uint CopyProgress(long size, long transferred, long streamSize, long streamTransferred,
        uint streamNumber, uint reason, nint source, nint target, nint data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CopyFileExW(string source, string target, CopyProgress callback,
        nint data, nint cancel, uint flags);

    public string Summary => $"已复制 {copied:N0} 个文件，跳过 {skipped:N0} 项";

    public void Run(FileEntry[] selected, string destination)
    {
        for (var parent = new DirectoryInfo(destination); parent != null; parent = parent.Parent)
        {
            if (parent.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"目标路径含链接：{parent.FullName}");
        }
        foreach (var entry in selected)
        {
            token.ThrowIfCancellationRequested();
            CopyEntry(entry.Path, Path.Combine(destination, entry.Name));
        }
    }

    private void CopyEntry(string source, string target)
    {
        token.ThrowIfCancellationRequested();
        var attributes = File.GetAttributes(source);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            skipped++;
            return;
        }

        FileAttributes? existing = null;
        try { existing = File.GetAttributes(target); }
        catch (FileNotFoundException) { }

        if (existing?.HasFlag(FileAttributes.ReparsePoint) == true)
            throw new IOException($"目标是链接，已停止复制：{target}");
        if (attributes.HasFlag(FileAttributes.Directory))
        {
            Directory.CreateDirectory(target);
            foreach (string child in Directory.EnumerateFileSystemEntries(source))
                CopyEntry(child, Path.Combine(target, Path.GetFileName(child)));
            return;
        }

        var original = new FileInfo(source);
        var previous = new FileInfo(target);
        if (existing != null) previous.Refresh();
        if (existing != null && (!replaceChanged ||
            previous.Length == original.Length && previous.LastWriteTimeUtc == original.LastWriteTimeUtc))
        {
            skipped++;
            return;
        }

        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, $".mfe-{Guid.NewGuid():N}.tmp");
        bool staged = false;
        try
        {
            const uint failIfExists = 1;
            if (!CopyFileExW(source, temporary, Report, 0, 0, failIfExists))
            {
                int error = Marshal.GetLastWin32Error();
                token.ThrowIfCancellationRequested();
                throw new IOException($"{source}：{new Win32Exception(error).Message}");
            }
            staged = true;
            token.ThrowIfCancellationRequested();
            if (verify)
            {
                if (clock.ElapsedMilliseconds - lastUpdate >= 200)
                {
                    lastUpdate = clock.ElapsedMilliseconds;
                    progress.Report($"正在校验 {original.Name} · {Summary}");
                }
                using var output = File.OpenRead(temporary);
                if (!Hash(input).SequenceEqual(Hash(output)))
                    throw new IOException($"SHA-256 校验失败：{source}");
            }
            token.ThrowIfCancellationRequested();
            if (existing != null)
            {
                var current = new FileInfo(target);
                if (!current.Exists || current.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    current.Length != previous.Length || current.LastWriteTimeUtc != previous.LastWriteTimeUtc)
                    throw new IOException($"复制期间目标已变化：{target}");
            }
            File.Move(temporary, target, overwrite: existing != null && replaceChanged);
            staged = false;
            bytes += input.Length;
            copied++;
        }
        finally
        {
            if (staged)
            {
                File.SetAttributes(temporary, FileAttributes.Normal);
                File.Delete(temporary);
            }
        }
    }

    private byte[] Hash(Stream stream)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int length;
        while ((length = stream.Read(hashBuffer)) > 0)
        {
            token.ThrowIfCancellationRequested();
            hash.AppendData(hashBuffer, 0, length);
        }
        return hash.GetHashAndReset();
    }

    private uint Report(long size, long transferred, long streamSize, long streamTransferred,
        uint streamNumber, uint reason, nint source, nint target, nint data)
    {
        if (token.IsCancellationRequested) return 1; // PROGRESS_CANCEL deletes the partial copy.
        if (clock.ElapsedMilliseconds - lastUpdate >= 200)
        {
            lastUpdate = clock.ElapsedMilliseconds;
            double total = (bytes + transferred) / 1048576d;
            progress.Report($"{Summary} · {total:N1} MiB · 平均 {total / clock.Elapsed.TotalSeconds:N1} MiB/s");
        }
        return 0;
    }
}
