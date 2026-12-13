using System.Diagnostics;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed partial class GitWorkspace
{
    private CancellationTokenSource? running;

    private Task stopDialog = Task.CompletedTask;
    private void StopClick(object sender, RoutedEventArgs e) => stopDialog = ConfirmStop();

    private async Task ConfirmStop()
    {
        if (running is not { } command) return;
        StopCommand.IsEnabled = false;
        try
        {
            if (await Confirm("中止命令？", "强制结束 Git 可能留下锁文件或未完成的更改。", "中止") != null && running == command)
                command.Cancel();
        }
        finally { StopCommand.IsEnabled = true; }
    }

    private string CommandDirectory() => string.IsNullOrWhiteSpace(Location.Text)
        ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : Folder();

    private async void CommandClick(object sender, RoutedEventArgs e) => await Busy(async () =>
    {
        var directory = CommandDirectory();
        var args = await Confirm("执行 Git 命令", $"{directory}\n直接调用 git.exe，命令可能删除文件或改写历史。请仅运行可信参数。交互操作请使用终端。",
            "执行", "例如 status --short");
        if (string.IsNullOrWhiteSpace(args)) { Status.Text = "已取消。"; return; }
        if (args.StartsWith("git ", StringComparison.OrdinalIgnoreCase)) args = args[4..];
        using var command = new CancellationTokenSource();
        running = command;
        Native.Visibility = Visibility.Collapsed;
        StopCommand.Visibility = Visibility.Visible;
        string result;
        try { result = await new GitRepository(directory).NativeCommand(args, command.Token); }
        catch (OperationCanceledException) { result = "命令已中止，请核对工作区状态。"; }
        finally
        {
            running = null;
            StopCommand.Visibility = Visibility.Collapsed;
            Native.Visibility = Visibility.Visible;
        }
        await stopDialog;
        await new ContentDialog
        {
            XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme, Title = "Git 命令结果",
            Content = new TextBox { IsReadOnly = true, AcceptsReturn = true, Text = result.Replace('\0', '\n'),
                MaxHeight = 420, TextWrapping = TextWrapping.Wrap, FontFamily = new("Consolas") },
            CloseButtonText = "关闭"
        }.ShowAsync();
        if (repo != null || Directory.Exists(Path.Combine(directory, ".git")))
        {
            ClearRepo();
            await LoadRepo(directory);
        }
        else Status.Text = result.Split('\n')[0];
    });

    private void TerminalClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
            {
                WorkingDirectory = CommandDirectory(), UseShellExecute = true, Arguments = "/D /K"
            })?.Dispose();
            Status.Text = "终端操作完成后，请刷新仓库。";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private async void FileClick(object sender, RoutedEventArgs e)
    {
        try { await MediaPreview.PickAsync(Root); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void RowsKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Space || !ReferenceEquals(Nav.SelectedItem, Changes)) return;
        e.Handled = true;
        PreviewClick(sender, e);
    }

    private void PreviewClick(object sender, RoutedEventArgs e)
    {
        if (working || repo == null || !ReferenceEquals(Nav.SelectedItem, Changes) || Rows.SelectedItem is not GitRow row) return;
        try
        {
            var path = Path.GetFullPath(row.Title, repo.Root);
            if (!File.Exists(path)) { Status.Text = "工作区中没有此文件。"; return; }
            var viewer = new MediaPreview([MediaPreview.Entry(path)], 0, Root.RequestedTheme);
            var original = repo;
            viewer.Closed += (_, _) =>
            {
                if (!closed && !working && repo == original && Nav.IsEnabled) Open();
            };
            viewer.Activate();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
