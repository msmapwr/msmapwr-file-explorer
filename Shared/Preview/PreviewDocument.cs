using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace MFE;

internal sealed class PreviewDocument
{
    internal const int Limit = 1024 * 1024;
    private byte[] original = [];
    private Encoding encoding = new UTF8Encoding(false, true);
    private string newline = Environment.NewLine;
    internal string Text { get; private set; } = "";
    internal bool Editable { get; private set; }
    internal string Description { get; private set; } = "只读摘要";

    internal static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    internal static PreviewDocument? Read(string path, CancellationToken token)
    {
        using var file = File.OpenRead(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is ".rar" or ".7z" or ".tar" or ".tgz" or ".tbz2" or ".txz" ||
            path.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase))
            return new() { Text = ListArchive(path, token) };
        if (ext is ".docx" or ".docm" or ".xlsx" or ".xlsm" or ".pptx" or ".pptm" or ".odt" or ".ods"
            or ".odp" or ".zip" or ".jar" or ".epub" or ".apk" or ".cbz" or ".nupkg")
            return new() { Text = Archive(file, ext, token) };
        if (file.Length > Limit || ext is ".exe" or ".dll" or ".lnk" or ".msi" or ".sys") return null;
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        return DecodeText(path, bytes);
    }

    internal static PreviewDocument? DecodeText(string path, byte[] bytes)
    {
        var doc = new PreviewDocument { original = bytes };
        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble)) doc.encoding = new UTF8Encoding(true, true);
        else if (bytes.AsSpan().StartsWith(Encoding.Unicode.Preamble)) doc.encoding = new UnicodeEncoding(false, true, true);
        else if (bytes.AsSpan().StartsWith(Encoding.BigEndianUnicode.Preamble)) doc.encoding = new UnicodeEncoding(true, true, true);
        string raw;
        try { raw = doc.encoding.GetString(bytes.AsSpan(doc.encoding.Preamble.Length)); }
        catch (DecoderFallbackException) { return null; }
        if (raw.Any(c => c < ' ' && c is not ('\r' or '\n' or '\t'))) return null;
        doc.Text = Normalize(raw);
        if (raw.Contains("\r\n")) doc.newline = "\r\n";
        else if (raw.Contains('\n')) doc.newline = "\n";
        else if (raw.Contains('\r')) doc.newline = "\r";
        doc.Editable = doc.Text.Replace("\n", doc.newline) == raw &&
            (File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) == 0;
        doc.Description = doc.encoding.WebName + (doc.Editable ? " · 可编辑" : " · 只读");
        return doc;
    }

    internal void Save(string path, string text)
    {
        if (!Editable) throw new IOException("文件只读。");
        byte[] bytes = [.. encoding.Preamble, .. encoding.GetBytes(text.Replace("\n", newline))];
        if (bytes.Length > Limit) throw new IOException("编辑器支持最大 1 MiB 的文本。");
        var temp = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        var created = false;
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                output.Write(bytes);
                output.Flush(true);
            }
            using var disk = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (disk.Length != original.Length || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("文件已在外部更改，请另行保留编辑内容后重新打开。");
            var current = new byte[original.Length];
            disk.ReadExactly(current);
            if (!original.AsSpan().SequenceEqual(current))
                throw new IOException("文件已在外部更改，请另行保留编辑内容后重新打开。");
            File.Replace(temp, path, null);
            created = false;
            original = bytes;
            Text = text;
        }
        finally { if (created) File.Delete(temp); }
    }

    private static string ListArchive(string path, CancellationToken token)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardInput = true, RedirectStandardError = true,
            ArgumentList = { "-tf", path }
        };
        using var process = Process.Start(start) ?? throw new IOException("无法启动系统归档工具。");
        process.StandardInput.Close();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var cancel = timeout.Token.Register(() =>
        {
            try { process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        });
        var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        char[] buffer = new char[128 * 1024];
        var count = process.StandardOutput.ReadBlock(buffer, 0, buffer.Length);
        if (count == buffer.Length) timeout.Cancel();
        process.WaitForExit();
        errors.GetAwaiter().GetResult();
        token.ThrowIfCancellationRequested();
        if (count == buffer.Length) return new string(buffer) + "\n… 内容已截断";
        if (process.ExitCode != 0) throw new IOException("系统无法读取此压缩包，可能已加密、损坏或读取超时。");
        return count == 0 ? "空压缩包" : new string(buffer, 0, count);
    }

    private static string Archive(Stream file, string ext, CancellationToken token)
    {
        if (file.Length > 128 * Limit) throw new IOException("压缩包超过预览上限。");
        using var zip = new ZipArchive(file);
        var text = new StringBuilder();
        long remaining = 8 * Limit;
        XDocument Xml(string name)
        {
            token.ThrowIfCancellationRequested();
            var part = zip.GetEntry(name) ?? throw new InvalidDataException("文档结构不完整。");
            if ((remaining -= part.Length) < 0) throw new IOException("文档内容超过预览上限。");
            using var stream = part.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 8 * Limit
            });
            return XDocument.Load(reader);
        }
        void Line(string line)
        {
            token.ThrowIfCancellationRequested();
            if (text.Length < 128 * 1024) text.AppendLine(line[..Math.Min(line.Length, 128 * 1024 - text.Length)]);
        }
        IEnumerable<string> Parts(string prefix) => zip.Entries.Select(e => e.FullName)
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".xml", StringComparison.Ordinal))
            .OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).Take(100);
        if (ext is ".xlsx" or ".xlsm")
        {
            const string shared = "xl/sharedStrings.xml";
            var strings = zip.GetEntry(shared) == null ? [] : Xml(shared).Descendants()
                .Where(x => x.Name.LocalName == "si").Select(x => x.Value).ToArray();
            foreach (var sheet in Parts("xl/worksheets/sheet"))
            {
                Line(sheet);
                foreach (var row in Xml(sheet).Descendants().Where(x => x.Name.LocalName == "row"))
                {
                    foreach (var cell in row.Elements().Where(x => x.Name.LocalName == "c"))
                    {
                        var value = cell.Elements().FirstOrDefault(x => x.Name.LocalName is "v" or "is")?.Value ?? "";
                        if ((string?)cell.Attribute("t") == "s" && int.TryParse(value, out int i) && (uint)i < strings.Length)
                            value = strings[i];
                        text.Append(value.AsSpan(0, Math.Min(value.Length, 4096))).Append('\t');
                        if (text.Length >= 128 * 1024) break;
                    }
                    Line("");
                    if (text.Length >= 128 * 1024) break;
                }
                if (text.Length >= 128 * 1024) break;
            }
        }
        else if (ext is ".docx" or ".docm" or ".pptx" or ".pptm" or ".odt" or ".ods" or ".odp")
        {
            IEnumerable<string> parts = ext switch
            {
                ".pptx" or ".pptm" => Parts("ppt/slides/slide"),
                ".docx" or ".docm" => new[] { "word/document.xml" },
                _ => new[] { "content.xml" }
            };
            foreach (var part in parts)
            {
                if (part.StartsWith("ppt/")) Line(part);
                foreach (var p in Xml(part).Descendants().Where(x => x.Name.LocalName is "p" or "h"))
                {
                    Line(p.Value);
                    if (text.Length >= 128 * 1024) break;
                }
                if (text.Length >= 128 * 1024) break;
            }
        }
        else
        {
            Line($"共 {zip.Entries.Count} 项，最多显示前 2000 项");
            foreach (var item in zip.Entries.Take(2000)) Line($"{item.Length:N0} B\t{item.FullName}");
        }
        if (text.Length >= 128 * 1024) text.AppendLine("\n… 内容已截断");
        return text.Length == 0 ? "没有可提取的文本。" : text.ToString();
    }
}
