using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace MFE;

public sealed record FileEntry(string Path, string Name, bool Folder, long Size, DateTime Modified)
{
    public string ModifiedText => Modified.ToLocalTime().ToString("g");
    public string Glyph => Folder ? "\uE8B7" : "\uE7C3";
    public string Detail => Folder ? "文件夹" : Size < 1024 ? $"{Size} B" : $"{Size / 1024d:N0} KB";
    public override string ToString() => Name;
}

public sealed partial class BrowserPane : UserControl
{
    private readonly List<string> history = [];
    private int position = -1;
    private CancellationTokenSource? read;
    private bool transferBusy;
    private FileEntry[] committed = [];
    private bool refreshPending;
    public bool DestinationReady => read is null && Location is not null &&
        StringComparer.OrdinalIgnoreCase.Equals(Address.Text, Location);
    public string? Location => position < 0 ? null : history[position];
    public event Action<BrowserPane, bool>? Transfer;

    public BrowserPane()
    {
        InitializeComponent();
        Entries.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(OpenDouble), true);
    }

    public void Initialize(string side, string path)
    {
        Heading.Text = side;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Address, side + "地址");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Entries, side + "文件");
        _ = Navigate(path);
    }

    public void FocusAddress() { Address.Focus(FocusState.Keyboard); Address.SelectAll(); }
    public FileEntry[] Selection() => Entries.SelectedItems.Cast<FileEntry>().ToArray();
    public void SetBusy(bool busy) { transferBusy = busy; UpdateButtons(); }
    private void UpdateButtons() => Copy.IsEnabled = Move.IsEnabled = !transferBusy && read is null && Entries.SelectedItems.Count > 0;
    public Task Refresh()
    {
        if (read is null)
            return Location is string path ? Navigate(path, position) : Task.CompletedTask;
        refreshPending = true;
        return Task.CompletedTask;
    }
    private void SelectionChanged(object sender, SelectionChangedEventArgs args) => UpdateButtons();
    private void CopyClick(object sender, RoutedEventArgs args) => Transfer?.Invoke(this, false);
    private void MoveClick(object sender, RoutedEventArgs args) => Transfer?.Invoke(this, true);

    private async Task Navigate(string path, int? target = null)
    {
        read?.Cancel();
        using var request = new CancellationTokenSource();
        read = request;
        UpdateButtons();
        var token = request.Token;
        var sort = Sort.SelectedIndex;

        Status.Text = "正在读取…";
        try
        {
            path = path.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(path)) throw new IOException("请输入完整的本地目录路径。");
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1..3] != @":\" ||
                new DriveInfo(path[..3]).DriveType == DriveType.Network)
                throw new IOException("请输入本机磁盘路径。");
            var folder = new DirectoryInfo(path);
            var items = await Task.Run(() =>
            {
                List<FileEntry> rows = [];
                foreach (var file in folder.EnumerateFileSystemInfos())
                {
                    token.ThrowIfCancellationRequested();
                    bool directory = file is DirectoryInfo;
                    rows.Add(new(file.FullName, file.Name, directory, file is FileInfo f ? f.Length : 0, file.LastWriteTimeUtc));
                    if (rows.Count == 64)
                    {
                        var preview = rows.ToArray();
                        DispatcherQueue.TryEnqueue(() =>
                        {
                            if (read == request) Entries.ItemsSource = preview;
                        });
                    }
                }
                var ordered = rows.OrderByDescending(x => x.Folder);
                if (sort == 1) ordered = ordered.ThenByDescending(x => x.Size);
                if (sort == 2) ordered = ordered.ThenByDescending(x => x.Modified);
                token.ThrowIfCancellationRequested();
                return ordered.ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            }, token);
            if (read != request) return;
            if (target.HasValue) position = target.Value;
            else if (!StringComparer.OrdinalIgnoreCase.Equals(Location, path))
            {
                history.RemoveRange(position + 1, history.Count - position - 1);
                history.Add(path);
                position++;
            }
            committed = items;
            Entries.ItemsSource = items;
            Address.Text = path;
            Status.Text = items.Length == 0 ? "空文件夹" : $"{items.Length:N0} 项";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (read != request) return;
            Entries.ItemsSource = committed;
            Address.Text = Location ?? path;
            Status.Text = error.Message;
        }
        finally
        {
            if (read == request)
            {
                read = null;
                Back.IsEnabled = position > 0;
                Forward.IsEnabled = position + 1 < history.Count;
                UpdateButtons();
                if (refreshPending)
                {
                    refreshPending = false;
                    await Refresh();
                }
            }
        }
    }

    private async void AddressKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) { e.Handled = true; await Navigate(Address.Text); }
    }
    private async void BackClick(object sender, RoutedEventArgs e) { if (position > 0) await Navigate(history[position - 1], position - 1); }
    private async void ForwardClick(object sender, RoutedEventArgs e) { if (position + 1 < history.Count) await Navigate(history[position + 1], position + 1); }
    private async void UpClick(object sender, RoutedEventArgs e) { if (Location is string path && Directory.GetParent(path) is { } parent) await Navigate(parent.FullName); }
    private async void RefreshClick(object sender, RoutedEventArgs e) => await Refresh();
    private async void SortChanged(object sender, SelectionChangedEventArgs e) { if (Location is string path) await Navigate(path, position); }

    private async void OpenDouble(object sender, DoubleTappedRoutedEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element != null && element is not ListViewItem) element = VisualTreeHelper.GetParent(element);
        if (element is ListViewItem { Content: FileEntry entry }) await Open(entry);
    }
    private async void ListKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && Entries.SelectedItem is FileEntry entry) { e.Handled = true; await Open(entry); }
    }
    private async Task Open(FileEntry entry)
    {
        if (read != null) return;
        if (entry.Folder) await Navigate(entry.Path);
        else
        {
            try
            {
                var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(entry.Path);
                if (!await Launcher.LaunchFileAsync(file)) Status.Text = "Windows 未能打开此文件。";
            }
            catch (Exception error) { Status.Text = error.Message; }
        }
    }
}
