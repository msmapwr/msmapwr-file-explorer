using System.Diagnostics;
using System.IO;
using System.Text;

namespace MFE;

public sealed record GitRow(string Title, string Detail, string Id, bool Staged = false)
{
    internal bool TextConflictCandidate => Id is "UU" or "AA";
    internal bool Unmerged => TextConflictCandidate || Id is "DD" or "AU" or "UA" or "DU" or "UD";
    public override string ToString() => Title;
}

internal sealed class GitRepository(string directory)
{
    internal string Root { get; } = Path.GetFullPath(directory);
    internal string Branch { get; private set; } = "";
    internal bool Unborn { get; private set; }
    internal List<GitRow> Changes { get; private set; } = [];
    internal int ConflictCount { get; private set; }
    internal bool Conflict => ConflictCount > 0;

    private static string Executable()
    {
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            var path = folder.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(path)) continue;
            var exe = Path.Combine(path, "git.exe");
            if (File.Exists(exe)) return exe;
        }
        throw new IOException("未找到 Git for Windows，请安装并加入 PATH，随后重新启动应用。");
    }

    private static async Task<string> Read(StreamReader reader, int limit, CancellationToken token)
    {
        char[] buffer = new char[8192];
        var text = new StringBuilder();
        int count;
        while ((count = await reader.ReadAsync(buffer, token)) > 0)
        {
            if (text.Length <= limit) text.Append(buffer, 0, Math.Min(count, limit + 1 - text.Length));
        }
        return text.ToString();
    }

    internal Task<string> Run(params string[] args) => Execute(CancellationToken.None, false, args);

    private Task<string> Execute(CancellationToken token, bool preview, params string[] args) =>
        Invoke(token, preview, args, null);

    internal Task<string> NativeCommand(string arguments, CancellationToken token) =>
        Invoke(token, false, [], arguments);

    private async Task<string> Invoke(CancellationToken token, bool preview, string[] args, string? arguments)
    {
        var info = new ProcessStartInfo(Executable())
        {
            WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var key in new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR" })
            info.Environment.Remove(key);
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";
        info.Environment["GCM_INTERACTIVE"] = "never";
        info.Environment["LC_ALL"] = "C";
        if (arguments != null)
        {
            info.Environment["GIT_EDITOR"] = "false";
            info.Environment["GIT_SEQUENCE_EDITOR"] = "false";
            info.Arguments = arguments;
        }
        else foreach (var arg in new[] { "--no-pager", "--literal-pathspecs", "-c", "core.quotepath=false", "-c", "color.ui=false" }.Concat(args))
            info.ArgumentList.Add(arg);

        using var process = Process.Start(info) ?? throw new IOException("Git 未能启动。");
        process.StandardInput.Close();
        using var cancel = token.Register(() =>
        {
            try { process.Kill(true); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        int limit = preview || arguments != null ? 256 * 1024 : 8 * 1024 * 1024;
        var output = Read(process.StandardOutput, limit, token);
        var error = Read(process.StandardError, arguments == null ? 4096 : limit, token);
        await process.WaitForExitAsync(token).ConfigureAwait(false);
        var text = await output.ConfigureAwait(false);
        var message = await error.ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (arguments != null)
        {
            if (message.Length > limit) message = message[..limit] + "\n… 错误信息已截断";
            var outputText = text.Length > limit ? text[..limit] + "\n… 输出已截断" : text;
            return $"git · 退出码 {process.ExitCode}\n{outputText}\n{message}";
        }
        if (process.ExitCode != 0 && !(process.ExitCode == 1 && args.Contains("--no-index")))
            throw new IOException(message.Trim() is { Length: > 0 } reason ? reason : $"Git 执行失败 ({process.ExitCode})");
        if (text.Length <= limit) return text;
        if (!preview) throw new IOException("仓库输出超过 8 MiB，请缩小仓库范围后重试。");
        return text[..limit] + "\n… 差异过长，已截断";
    }

    internal static async Task<GitRepository> Open(string folder)
    {
        var probe = new GitRepository(folder);
        var root = (await probe.Run("rev-parse", "--show-toplevel")).TrimEnd('\r', '\n');
        return new GitRepository(root);
    }

    private static string Describe(char code) => code switch
    {
        'A' => "新增",
        'D' => "删除",
        'M' => "修改",
        'T' => "类型变化",
        _ => code.ToString()
    };

    internal async Task Refresh()
    {
        var data = await Run("status", "--porcelain=v1", "-z", "-b", "--no-renames", "-uall");
        var fields = data.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        Branch = fields[0][3..];
        Unborn = Branch.StartsWith("No commits yet on ", StringComparison.Ordinal);
        List<GitRow> rows = [];
        foreach (var field in fields.Skip(1))
        {
            var path = field[3..];
            var code = field[..2];
            var conflict = code switch
            {
                "UU" => "双方修改",
                "AA" => "双方新增",
                "UD" => "对方删除",
                "DU" => "我方删除",
                "DD" => "双方删除",
                "AU" => "我方新增",
                "UA" => "对方新增",
                _ => null
            };
            if (conflict != null)
            {
                rows.Add(new(path, "冲突 · " + conflict, code));
                continue;
            }
            if (code[0] is not (' ' or '?')) rows.Add(new(path, "已暂存 · " + Describe(code[0]), code, true));
            if (code[1] != ' ') rows.Add(new(path, code == "??" ? "未跟踪" : "工作区 · " + Describe(code[1]), code));
        }
        ConflictCount = rows.Count(row => row.Unmerged);
        Changes = rows.OrderByDescending(row => row.Unmerged).ThenByDescending(row => row.Staged).ToList();
    }

    internal async Task<List<GitRow>> History()
    {
        if (Unborn) return [];
        var log = await Run("log", "-150", "-z", "--format=%H%x00%an%x00%as%x00%s");
        var fields = log.Split('\0');
        List<GitRow> rows = [];
        for (int i = 0; i + 3 < fields.Length; i += 4)
            rows.Add(new(fields[i + 3], $"{fields[i][..8]}  ·  {fields[i + 1]}  ·  {fields[i + 2]}", fields[i]));
        return rows;
    }

    internal async Task<List<GitRow>> Branches()
    {
        var refs = await Run("for-each-ref", "--format=%(HEAD)%00%(refname:short)%00%(objectname)%00%(upstream:short)", "refs/heads/");
        return refs.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line =>
        {
            var f = line.TrimEnd('\r').Split('\0');
            return new GitRow(f[1], (f[0] == "*" ? "当前分支" : "本地分支") + "  ·  " + (f[3] == "" ? f[2][..8] : f[3]), f[2]);
        }).ToList();
    }

    internal Task<string> Diff(GitRow row, bool revision, CancellationToken token)
    {
        if (revision) return Execute(token, true, "show", "--no-ext-diff", "--no-textconv", "--format=fuller", row.Id, "--");
        List<string> args = ["diff", "--no-ext-diff", "--no-textconv", "--no-renames"];
        if (row.Staged) args.Add("--cached");
        if (row.Id == "??") args.AddRange((string[])["--no-index", "--", "/dev/null", row.Title]);
        else args.AddRange((string[])["--", row.Title]);
        return Execute(token, true, args.ToArray());
    }

    internal async Task<string> ResolveText(GitRow row, Func<Task<bool>> confirm)
    {
        if (!row.TextConflictCandidate) return "请在终端处理此冲突。";
        var path = Path.GetFullPath(row.Title, Root);
        if (!File.Exists(path)) return "工作区文件不存在，请在终端处理。";
        Task<string> Stages() => Run("ls-files", "-u", "-z", "--", row.Title);
        var stages = await Stages();
        var entries = stages.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var expected = row.Id == "UU" ? "123" : "23";
        if (entries.Length != expected.Length || entries.Where((entry, i) =>
            !(entry.StartsWith("100644 ") || entry.StartsWith("100755 ")) ||
            !entry.EndsWith($" {expected[i]}\t{row.Title}", StringComparison.Ordinal)).Any())
            return "冲突状态已变化或涉及特殊文件，请在终端检查。";

        var attr = await Run("check-attr", "-z", "conflict-marker-size", "--", row.Title);
        var size = attr.Split('\0')[2];
        int width = int.TryParse(size, out var n) && n > 0 ? Math.Min(n, 7) : 7;
        string[] markers = "<=>|".Select(c => new string(c, width)).ToArray();
        async Task<byte[]> ReadBytes(FileStream input)
        {
            if (input.Length > PreviewDocument.Limit || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("请在终端处理链接或超过 1 MiB 的文件。");
            var bytes = new byte[(int)input.Length];
            await input.ReadExactlyAsync(bytes);
            return bytes;
        }

        byte[] before;
        using (var input = File.OpenRead(path)) before = await ReadBytes(input);
        var doc = await Task.Run(() => PreviewDocument.DecodeText(path, before));
        if (doc is not { Editable: true }) return "仅支持可编辑文本，请在终端处理此文件。";
        using var lines = new StringReader(doc.Text);
        while (lines.ReadLine() is { } line)
            if (markers.Any(marker => line.StartsWith(marker, StringComparison.Ordinal)))
                return "仍有疑似冲突标记，请按空格编辑并保存。若为正文，请在终端确认。";

        if (!await confirm()) return "已取消，未暂存。";
        using var locked = File.OpenRead(path);
        var after = await ReadBytes(locked);
        if (!before.AsSpan().SequenceEqual(after) || await Stages() != stages)
            return "文件或冲突状态已变化，未暂存。请重新检查。";
        await Run("add", "--", row.Title);
        return $"已暂存 {row.Title}，请检查结果。";
    }

    internal Task<string> ToggleStage(GitRow row)
    {
        if (Conflict) throw new IOException("请先处理冲突。");
        if (!row.Staged) return Run("add", "-A", "--", row.Title);
        return Unborn ? Run("rm", "--cached", "--", row.Title) : Run("restore", "--staged", "--", row.Title);
    }
}
