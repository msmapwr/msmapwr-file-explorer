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
    public bool AddressConfirmed => read is null && Location is not null &&
        StringComparer.OrdinalIgnoreCase.Equals(Address.Text, Location);
    public string? Location => position < 0 ? null : history[position];
    public event Action<BrowserPane, bool>? Transfer;

    public BrowserPane()
    {
        InitializeComponent();
        PreviewKeyDown += PaneKeyDown;
        Entries.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(OpenDouble), true);
    }

    public void Initialize(string side, string path)
    {
        Address.TextChanged += (_, _) => UpdateButtons();
        Heading.Text = side;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Address, side + "地址");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Entries, side + "文件");
        _ = Navigate(path);
    }

    public void FocusAddress() { Address.Focus(FocusState.Keyboard); Address.SelectAll(); }
    public FileEntry[] Selection() => Entries.SelectedItems.Cast<FileEntry>().ToArray();
    public void SetBusy(bool busy) { transferBusy = busy; UpdateButtons(); }
    private void UpdateButtons()
    {
        Copy.IsEnabled = Move.IsEnabled = !transferBusy && AddressConfirmed && Entries.SelectedItems.Count > 0;
        Sort.IsEnabled = read is null;
    }

    private void ShowCount()
    {
        int count = Entries.SelectedItems.Count;
        Status.Text = committed.Length == 0 ? "空文件夹" : $"{committed.Length:N0} 项";
        if (count > 0) Status.Text += $"，已选 {count:N0} 项";
    }

    public Task Refresh()
    {
        if (read is null)
            return Location is string path ? Navigate(path, position) : Task.CompletedTask;
        refreshPending = true;
        return Task.CompletedTask;
    }
    private void SelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (read != null) return;
        UpdateButtons();
        ShowCount();
    }
    private void CopyClick(object sender, RoutedEventArgs args) => Transfer?.Invoke(this, false);
    private void MoveClick(object sender, RoutedEventArgs args) => Transfer?.Invoke(this, true);

    private static FileEntry[] SortEntries(IEnumerable<FileEntry> rows, int sort)
    {
        var ordered = rows.OrderByDescending(x => x.Folder);
        if (sort == 1) ordered = ordered.ThenByDescending(x => x.Size);
        if (sort == 2) ordered = ordered.ThenByDescending(x => x.Modified);
        return ordered.ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private void RestoreSelection(HashSet<string> selected)
    {
        if (selected.Count == 0) return;
        int index = 0;
        while (index < committed.Length)
        {
            if (!selected.Contains(committed[index].Path))
            {
                index++;
                continue;
            }
            int start = index++;
            while (index < committed.Length && selected.Contains(committed[index].Path)) index++;
            Entries.SelectRange(new Microsoft.UI.Xaml.Data.ItemIndexRange(start, (uint)(index - start)));
        }
        if (Entries.SelectedItem != null) Entries.ScrollIntoView(Entries.SelectedItem);
    }

    private async Task Navigate(string path, int? target = null, bool sortOnly = false)
    {
        var focused = FocusManager.GetFocusedElement(XamlRoot);
        if (ReferenceEquals(focused, Sort) || focused is ListViewItem item && Entries.IndexFromContainer(item) >= 0)
            Address.Focus(FocusState.Programmatic);
        read?.Cancel();
        using var request = new CancellationTokenSource();
        read = request;
        UpdateButtons();
        var token = request.Token;
        var sort = Sort.SelectedIndex;

        var snapshot = committed;
        var selected = sortOnly ? Selection().Select(item => item.Path).ToHashSet(StringComparer.Ordinal) : null;
        var initialAddress = Address.Text;
        bool preserveDraft = target == position && initialAddress != Location;
        Status.Text = sortOnly ? "正在排序…" : "正在读取…";
        try
        {
            path = path.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(path)) throw new IOException("请输入完整的本地目录路径。");
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1..3] != @":\")
                throw new IOException("请输入本机磁盘路径。");
            var folder = new DirectoryInfo(path);
            var items = await Task.Run(() =>
            {
                if (sortOnly) return SortEntries(snapshot, sort);
                if (new DriveInfo(path[..3]).DriveType == DriveType.Network)
                    throw new IOException("请输入本机磁盘路径。");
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
                token.ThrowIfCancellationRequested();
                return SortEntries(rows, sort);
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
            if (selected != null) RestoreSelection(selected);
            if (!preserveDraft && Address.Text == initialAddress) Address.Text = path;
            ShowCount();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (read != request) return;
            Entries.ItemsSource = committed;
            if (!preserveDraft && Address.Text == initialAddress) Address.Text = Location ?? path;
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
        if (e.Key == VirtualKey.Escape && Location is string current)
        {
            e.Handled = true;
            Address.Text = current;
            Address.SelectAll();
        }
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await Navigate(Address.Text);
        }
    }
    private void PaneKeyDown(object sender, KeyRoutedEventArgs e)
    {
        static bool Down(VirtualKey key) =>
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (e.Key is not (VirtualKey.L or VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.F5))
            return;
        bool control = Down(VirtualKey.Control);
        bool alt = Down(VirtualKey.Menu);
        if (Down(VirtualKey.Shift) || control && alt) return;
        bool handle = e.Key switch
        {
            VirtualKey.L => control,
            VirtualKey.Up or VirtualKey.Left or VirtualKey.Right => alt,
            VirtualKey.F5 => !control && !alt,
            _ => false
        };
        if (!handle) return;
        e.Handled = true;
        NavigateByKey(e.Key);
    }

    private void NavigateByKey(VirtualKey key)
    {
        switch (key)
        {
            case VirtualKey.L: FocusAddress(); break;
            case VirtualKey.Left when position > 0:
                _ = Navigate(history[position - 1], position - 1);
                break;
            case VirtualKey.Right when position + 1 < history.Count:
                _ = Navigate(history[position + 1], position + 1);
                break;
            case VirtualKey.Up when Location is string path && Directory.GetParent(path) is { } parent:
                _ = Navigate(parent.FullName);
                break;
            case VirtualKey.F5: _ = Refresh(); break;
        }
    }

    private void BackClick(object sender, RoutedEventArgs e) => NavigateByKey(VirtualKey.Left);
    private void ForwardClick(object sender, RoutedEventArgs e) => NavigateByKey(VirtualKey.Right);
    private void UpClick(object sender, RoutedEventArgs e) => NavigateByKey(VirtualKey.Up);
    private async void RefreshClick(object sender, RoutedEventArgs e) => await Refresh();

    private async void SortChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Location is string path) await Navigate(path, position, sortOnly: true);
    }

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
