using System.Diagnostics;
using System.IO;
using System.Text;

namespace MFE;

public sealed record GitRow(string Title, string Detail, string Id, bool Staged = false)
{
    public override string ToString() => Title;
}

internal sealed class GitRepository(string directory)
{
    internal string Root { get; } = Path.GetFullPath(directory);
    internal string Branch { get; private set; } = "";
    internal bool Unborn { get; private set; }
    internal List<GitRow> Changes { get; private set; } = [];
    internal bool Conflict { get; private set; }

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
        Conflict = false;
        foreach (var field in fields.Skip(1))
        {
            var path = field[3..];
            var code = field[..2];
            if (code.Contains('U') || code is "AA" or "DD")
            {
                Conflict = true;
                rows.Add(new(path, "冲突", code));
                continue;
            }
            if (code[0] is not (' ' or '?')) rows.Add(new(path, "已暂存 · " + Describe(code[0]), code, true));
            if (code[1] != ' ') rows.Add(new(path, code == "??" ? "未跟踪" : "工作区 · " + Describe(code[1]), code));
        }
        Changes = rows.OrderByDescending(row => row.Staged).ToList();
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

    internal Task<string> ToggleStage(GitRow row)
    {
        if (Conflict) throw new IOException("请先处理冲突。");
        if (!row.Staged) return Run("add", "-A", "--", row.Title);
        return Unborn ? Run("rm", "--cached", "--", row.Title) : Run("restore", "--staged", "--", row.Title);
    }
}
