using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed partial class GitWorkspace : UserControl
{
    private GitRepository? repo;
    private CancellationTokenSource? preview;
    private bool working, closed;
    private int staged;

    internal bool Working => working;
    internal event Action? ReturnRequested;

    public GitWorkspace(string? initial, ElementTheme theme = ElementTheme.Default, bool embedded = false)
    {
        InitializeComponent();
        Root.RequestedTheme = theme;
        if (embedded) BackToFiles.Visibility = Visibility.Visible;
        Location.TextChanged += (_, _) =>
        {
            if (!working && repo != null)
                Nav.IsEnabled = string.Equals(Location.Text, repo.Root, StringComparison.OrdinalIgnoreCase);
        };
        Nav.SelectedItem = Changes;
        if (!string.IsNullOrWhiteSpace(initial))
        {
            Location.Text = initial;
            Root.Loaded += OpenInitial;
        }
    }

    internal void Shutdown()
    {
        closed = true;
        preview?.Cancel();
    }

    private void ReturnClick(object sender, RoutedEventArgs e)
    {
        if (!working) ReturnRequested?.Invoke();
    }

    private void OpenInitial(object sender, RoutedEventArgs e)
    {
        Root.Loaded -= OpenInitial;
        Open();
    }

    private async Task Busy(Func<Task> task)
    {
        if (working || closed) return;
        working = true;
        Native.IsEnabled = Terminal.IsEnabled = BackToFiles.IsEnabled = false;
        Tools.IsEnabled = Nav.IsEnabled = WelcomeButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Status.Text = "Git 正在处理…";
        try { await task(); }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally
        {
            ToolTipService.SetToolTip(Status, Status.Text);
            Progress.Visibility = Visibility.Collapsed;
            Native.IsEnabled = Terminal.IsEnabled = BackToFiles.IsEnabled = true;
            Tools.IsEnabled = WelcomeButton.IsEnabled = true;
            Nav.IsEnabled = repo == null || string.Equals(Location.Text, repo.Root, StringComparison.OrdinalIgnoreCase);
            working = false;
        }
    }

    private void PathKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) { e.Handled = true; Open(); }
    }

    private void OpenClick(object sender, RoutedEventArgs e) => Open();

    private async void BrowseClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId);
            var result = await picker.PickSingleFolderAsync();
            if (result == null || closed) return;
            Location.Text = result.Path;
            Open();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private string Folder()
    {
        var path = Location.Text.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path) || !Directory.Exists(path))
            throw new IOException("请选择已有的本地目录。");
        return Path.GetFullPath(path);
    }

    private void ClearRepo()
    {
        preview?.Cancel();
        repo = null;
        Rows.ItemsSource = null;
        Nav.Visibility = Visibility.Collapsed;
        Welcome.Visibility = Visibility.Visible;
    }

    private async void Open() => await Busy(async () =>
    {
        ClearRepo();
        await LoadRepo(Folder());
    });

    private async Task LoadRepo(string directory)
    {
        var next = await GitRepository.Open(directory);
        await next.Refresh();
        if (!string.Equals(RepoTitle.Tag as string, next.Root, StringComparison.OrdinalIgnoreCase))
            Summary.Text = "";
        repo = next;
        RepoTitle.Tag = next.Root;
        Location.Text = next.Root;
        RepoTitle.Text = new DirectoryInfo(next.Root).Name;
        ToolTipService.SetToolTip(RepoTitle, next.Root);
        Welcome.Visibility = Visibility.Collapsed;
        Nav.Visibility = Visibility.Visible;
        Nav.SelectedItem = Changes;
        await Render();
    }

    private async void SectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (repo != null && !working) await Busy(Render);
    }

    private async Task Render()
    {
        var git = repo!;
        var previous = Rows.SelectedItem as GitRow;
        preview?.Cancel();
        Branch.Text = git.Branch;
        staged = git.Changes.Count(r => r.Staged);
        bool changes = ReferenceEquals(Nav.SelectedItem, Changes), branches = ReferenceEquals(Nav.SelectedItem, Branches);
        Rows.ItemsSource = null;
        Empty.Text = DetailTitle.Text = "";
        Diff.Blocks.Clear();
        CommitArea.Visibility = changes ? Visibility.Visible : Visibility.Collapsed;
        RowAction.Visibility = changes || branches ? Visibility.Visible : Visibility.Collapsed;
        PreviewFile.IsEnabled = false;
        PreviewFile.Visibility = StageAll.Visibility = changes ? Visibility.Visible : Visibility.Collapsed;
        StageAll.IsEnabled = !git.Conflict && staged < git.Changes.Count;
        NewBranch.Visibility = branches ? Visibility.Visible : Visibility.Collapsed;
        NewBranch.IsEnabled = !git.Unborn && git.Changes.Count == 0;
        RowAction.IsEnabled = false;
        RowAction.Content = branches ? "切换分支" : "暂存";
        Commit.Content = $"提交已暂存的更改 ({staged})";
        UpdateCommit();
        var rows = changes ? git.Changes : branches ? await git.Branches() : await git.History();
        SectionTitle.Text = (changes ? "更改" : branches ? "本地分支" : "提交历史") + $"  ·  {rows.Count}";
        Empty.Text = rows.Count > 0 ? "" : changes ? "工作区干净" : "尚无提交";
        Rows.ItemsSource = rows;
        if (rows.Count > 0)
        {
            int selected = changes && previous != null
                ? rows.FindIndex(item => item.Title == previous.Title && (!previous.Unmerged || !git.Conflict || item.Unmerged))
                : -1;
            Rows.SelectedIndex = Math.Max(0, selected);
            Rows.ScrollIntoView(Rows.SelectedItem);
        }
        Status.Text = git.Conflict ? $"还有 {git.ConflictCount} 项冲突。按空格编辑文本，保存后逐项确认。删除和二进制冲突请用终端处理。" :
            branches && git.Changes.Count > 0 ? "请先处理工作区更改，再创建或切换分支。" :
            changes ? $"已暂存 {staged} 项   ·   未暂存 {rows.Count - staged} 项" :
            branches ? "选择分支查看最新提交。" : "显示最近 150 条提交。";
    }

    private void SummaryChanged(object sender, TextChangedEventArgs args) => UpdateCommit();
    private void UpdateCommit()
    {
        if (Commit != null) Commit.IsEnabled = staged > 0 && repo?.Conflict == false && !string.IsNullOrWhiteSpace(Summary.Text);
    }

    private async void RowChanged(object sender, SelectionChangedEventArgs e)
    {
        preview?.Cancel();
        if (repo == null || Rows.SelectedItem is not GitRow row) return;
        bool changes = ReferenceEquals(Nav.SelectedItem, Changes);
        PreviewFile.IsEnabled = changes;
        RowAction.IsEnabled = changes ? !repo.Conflict || row.TextConflictCandidate : repo.Changes.Count == 0 && !row.Detail.StartsWith("当前分支");
        if (changes)
        {
            PreviewFile.Content = row.TextConflictCandidate ? "打开冲突文件" : "预览工作区文件";
            RowAction.Content = row.TextConflictCandidate ? "标记为已解决并暂存" :
                row.Unmerged ? "请在终端处理" : row.Staged ? "取消暂存" : "暂存";
        }
        DetailTitle.Text = row.Title;
        Diff.Blocks.Clear();
        DiffScroll.ChangeView(0, 0, null, true);
        using var request = new CancellationTokenSource();
        preview = request;
        try
        {
            var text = await repo.Diff(row, !changes, request.Token);
            if (request.IsCancellationRequested) return;
            DrawDiff(text.Length == 0 ? "没有可显示的文本差异。" : text);
        }
        catch (Exception ex) { if (!request.IsCancellationRequested) DrawDiff(ex.Message); }
        finally { if (preview == request) preview = null; }
    }

    private void DrawDiff(string text)
    {
        var added = AddedColor.Foreground;
        var removed = RemovedColor.Foreground;
        var accent = Branch.Foreground;
        var paragraph = new Paragraph();
        int count = 0;
        foreach (var line in text.Split('\n'))
        {
            if (++count > 2000) { paragraph.Inlines.Add(new Run { Text = "… 仅显示前 2000 行" }); break; }
            var run = new Run { Text = line + "\n" };
            var color = line.StartsWith('+') ? added : line.StartsWith('-') ? removed : line.StartsWith("@@") ? accent : null;
            if (color != null) run.Foreground = color;
            paragraph.Inlines.Add(run);
        }
        Diff.Blocks.Add(paragraph);
    }

    private async Task<string?> Confirm(string title, string message, string action, string? placeholder = null)
    {
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        var input = new TextBox { PlaceholderText = placeholder ?? "" };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(input, placeholder ?? "输入");
        if (placeholder != null) panel.Children.Add(input);
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme, Title = title,
            Content = panel, PrimaryButtonText = action, CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;
        return input.Text.Trim();
    }

    private async void InitClick(object sender, RoutedEventArgs e) => await Busy(async () =>
    {
        var folder = Folder();
        if (Path.Exists(Path.Combine(folder, ".git"))) throw new IOException("此目录已有仓库，请直接打开。");
        if (await Confirm("初始化 Git 仓库？", folder, "初始化") == null) { Status.Text = "已取消。"; return; }
        await new GitRepository(folder).Run("init", "-b", "main");
        await LoadRepo(folder);
    });

    private async void CloneClick(object sender, RoutedEventArgs e) => await Busy(async () =>
    {
        var folder = Folder();
        if (Directory.EnumerateFileSystemEntries(folder).Any()) throw new IOException("请先选择空目录作为克隆目标。");
        var address = await Confirm("克隆仓库", folder, "克隆", "HTTPS 仓库地址");
        if (address == null) { Status.Text = "已取消。"; return; }
        if (!Uri.TryCreate(address, UriKind.Absolute, out var url) || url.Scheme != "https" || url.UserInfo != "" || url.Query != "" || url.Fragment != "")
            throw new IOException("请输入不含凭据或查询参数的 HTTPS 仓库地址。");
        await new GitRepository(folder).Run("clone", "--", url.AbsoluteUri, ".");
        await LoadRepo(folder);
    });

    private async Task Update(Func<GitRepository, Task<string?>> action)
    {
        if (repo is not { } git) return;
        await Busy(async () =>
        {
            Location.Text = git.Root;
            var message = await action(git);
            try { await git.Refresh(); }
            catch { ClearRepo(); throw; }
            await Render();
            if (message != null) Status.Text = git.Conflict ? $"还有 {git.ConflictCount} 项冲突。{message}" : message;
        });
    }

    private async void RefreshClick(object sender, RoutedEventArgs e) => await Update(_ => Task.FromResult<string?>(null));
    private async void RowActionClick(object sender, RoutedEventArgs e)
    {
        if (Rows.SelectedItem is not GitRow row) return;
        bool changes = ReferenceEquals(Nav.SelectedItem, Changes);
        await Update(async git =>
        {
            if (changes && row.TextConflictCandidate)
                return await git.ResolveText(row, async () => await Confirm("标记为已解决？",
                    $"{git.Root}\n{row.Title}\n将暂存此文件在磁盘上的全部内容。请确认已保存修改并核对合并结果。", "确认暂存") != null);
            if (changes) await git.ToggleStage(row);
            else if (await Confirm("切换分支？", row.Title, "切换") != null)
                await git.Run("switch", "--no-guess", "--", row.Title);
            return null;
        });
    }

    private async void StageAllClick(object sender, RoutedEventArgs e) => await Update(async git =>
    {
        if (git.Conflict) return "请先处理冲突。";
        if (await Confirm("全部暂存？", $"{git.Root}\n包括新文件、修改和删除。部分暂存的文件将按工作区版本重新暂存。", "全部暂存") == null)
            return "已取消。";
        await git.Run("add", "-A", "--", ".");
        return null;
    });

    private async void CommitClick(object sender, RoutedEventArgs e) => await Update(async git =>
    {
        var tree = await git.Run("write-tree");
        var branch = await git.Run("symbolic-ref", "HEAD");
        if (await Confirm("提交到本地仓库？", $"{git.Root}\n{git.Branch}\n全部 {staged} 项已暂存更改\n\n{Summary.Text}", "提交") == null)
            return "已取消提交。";
        if (tree != await git.Run("write-tree") || branch != await git.Run("symbolic-ref", "HEAD"))
            return "暂存区或分支已变化，已取消提交。";
        await git.Run("commit", "-m", Summary.Text.Trim());
        Summary.Text = "";
        return "已提交到本地仓库。";
    });

    private async void CreateBranch(object sender, RoutedEventArgs e) => await Update(async git =>
    {
        var name = await Confirm("创建并切换分支", git.Branch, "创建", "新分支名称");
        if (string.IsNullOrEmpty(name)) return "已取消。";
        await git.Run("check-ref-format", "--branch", name);
        await git.Run("switch", "-c", name);
        return $"已切换到 {name}";
    });

    private async void FetchClick(object sender, RoutedEventArgs e) => await Update(async git =>
    {
        await git.Run("fetch");
        return "抓取完成。";
    });

    private async void PullClick(object sender, RoutedEventArgs e) => await Update(async git =>
    {
        if (git.Changes.Count > 0) return "请先处理工作区更改。";
        if (await Confirm("快进拉取？", git.Branch, "拉取") == null) return "已取消。";
        await git.Run("pull", "--ff-only", "--no-rebase");
        return "拉取完成。";
    });

    private async void PushClick(object sender, RoutedEventArgs e) => await Update(async git =>
    {
        var head = (await git.Run("symbolic-ref", "HEAD")).TrimEnd();
        var target = (await git.Run("for-each-ref", "--format=%(upstream:remotename)%00%(upstream:remoteref)", head)).TrimEnd().Split('\0');
        if (target.Length != 2 || target[0] is "" or "." || !target[1].StartsWith("refs/heads/"))
            return "当前分支尚未配置远端上游。";
        if (await Confirm("推送当前分支？", $"{git.Branch}\n→ {target[0]} / {target[1][11..]}", "推送") == null)
            return "已取消。";
        if (head != (await git.Run("symbolic-ref", "HEAD")).TrimEnd()) return "当前分支已变化，已取消推送。";
        await git.Run("push", "--no-force", "--", target[0], $"{head}:{target[1]}");
        return "推送完成。";
    });
}
