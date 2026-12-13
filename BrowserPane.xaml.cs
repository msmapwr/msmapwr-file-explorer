using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace MFE;

public sealed record FileEntry(string Path, string Name, bool Folder, long Size, DateTime Modified)
{
    private static readonly HashSet<string> Videos = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".avi", ".webm" };
    private static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic" };
    private ReadOnlySpan<char> Extension => System.IO.Path.GetExtension(Name.AsSpan());
    public bool IsVideo => !Folder && Videos.GetAlternateLookup<ReadOnlySpan<char>>().Contains(Extension);
    public bool IsMedia => IsVideo || !Folder && Pictures.GetAlternateLookup<ReadOnlySpan<char>>().Contains(Extension);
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
    public const string Computer = "此电脑";
    private Func<Task<DriveOverview[]>> getDrives = null!;
    private readonly List<string> trailPaths = [];
    public event Action? Changed;
    internal FileEntry[] VisibleItems => committed;
    internal event Action<BrowserPane>? PreviewRequested;
    internal ListView FileList => Entries;
    public int SelectionCount => Entries.SelectedItems.Count;
    public bool CanTransfer => AddressConfirmed && Entries.SelectedItems.Count > 0;
    private FileEntry[] committed = [];
    private bool refreshPending;
    public bool AddressConfirmed => read is null && filtering == null && Location is not null and not Computer &&
        StringComparer.OrdinalIgnoreCase.Equals(Address.Text, Location);
    public string? Location => position < 0 ? null : history[position];


    public BrowserPane()
    {
        InitializeComponent();
        SetupMarquee();
        SetupWatch();
        PreviewKeyDown += PaneKeyDown;
        Entries.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(OpenDouble), true);
    }

    public void Initialize(string side, Func<Task<DriveOverview[]>> drives)
    {
        getDrives = drives;
        Address.TextChanged += (_, _) => UpdateButtons();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Address, side + "地址");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Entries, side + "文件");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Volumes, side + "驱动器");
        OpenLocation(Computer);
    }

    public void SetActive(bool active)
    {
        Surface.BorderBrush = (Brush)Application.Current.Resources[
            active ? "AccentFillColorDefaultBrush" : "CardStrokeColorDefaultBrush"];
    }

    public void OpenLocation(string path) => _ = Navigate(path);

    private void OpenDrive(object sender, ItemClickEventArgs args) =>
        OpenLocation(((DriveOverview)args.ClickedItem).Root);

    private void UpdateTrail(string path)
    {
        trailPaths.Clear();
        trailPaths.Add(Computer);
        List<string> labels = [Computer];
        if (path != Computer)
        {
            var current = path[..3];
            trailPaths.Add(current);
            labels.Add(path[..2]);
            foreach (var part in path[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, part);
                labels.Add(part);
                trailPaths.Add(current);
            }
        }
        Crumbs.ItemsSource = labels.ToArray();
    }

    private void CrumbClick(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Index >= 0 && args.Index < trailPaths.Count) OpenLocation(trailPaths[args.Index]);
    }

    public void FocusAddress()
    {
        Address.Visibility = Visibility.Visible;
        Trail.Visibility = Visibility.Collapsed;
        Address.Focus(FocusState.Keyboard);
        Address.SelectAll();
    }

    private void EditAddress(object sender, RoutedEventArgs args) => FocusAddress();

    private void AddressBlur(object sender, RoutedEventArgs args)
    {
        if (Address.Text == Location && read == null) ShowTrail();
    }

    private void ShowTrail()
    {
        Trail.Visibility = Visibility.Visible;
        Address.Visibility = Visibility.Collapsed;
    }

    public FileEntry[] Selection() => Entries.SelectedItems.Cast<FileEntry>().ToArray();

    private void UpdateButtons()
    {
        FilterBox.IsReadOnly = read != null;
        FilterButton.Visibility = Location is null or Computer ? Visibility.Collapsed : Visibility.Visible;
        FilterButton.IsEnabled = read == null;
        Sort.IsEnabled = read is null && filtering == null;
        Sort.Visibility = Location is null or Computer ? Visibility.Collapsed : Visibility.Visible;
        Up.IsEnabled = Location is not null and not Computer;
        Changed?.Invoke();
    }

    private void ShowCount()
    {
        int count = Entries.SelectedItems.Count;
        Status.Text = !ReferenceEquals(committed, directoryItems)
            ? $"匹配 {committed.Length:N0} / {directoryItems.Length:N0} 项"
            : committed.Length == 0 ? "空文件夹" : $"{committed.Length:N0} 项";
        if (count > 0) Status.Text += $"，已选 {count:N0} 项";
    }

    public Task Refresh()
    {
        Interlocked.Exchange(ref dirty, 0);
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

    private async Task Navigate(string path, int? target = null, bool sortOnly = false, bool automatic = false, string? locate = null)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        long firstBatch = 0;
        var focused = FocusManager.GetFocusedElement(XamlRoot);
        if (ReferenceEquals(focused, Sort) || focused is ListViewItem item && Entries.IndexFromContainer(item) >= 0)
            RefreshButton.Focus(FocusState.Programmatic);
        EndMarquee();
        filtering?.Cancel();
        filtering = null;
        read?.Cancel();
        using var request = new CancellationTokenSource();
        read = request;
        Entries.IsHitTestVisible = false;
        UpdateButtons();
        var token = request.Token;
        var sort = Sort.SelectedIndex;

        var snapshot = committed;
        var all = directoryItems;
        string query = target == position && locate == null ? FilterBox.Text : "";
        int anchorIndex = -1;
        int first = automatic && Entries.ItemsPanelRoot is ItemsStackPanel panel ? panel.FirstVisibleIndex : -1;
        var anchor = (uint)first < (uint)snapshot.Length ? snapshot[first] : null;
        var selected = sortOnly || automatic ? Selection().Select(item => item.Path).ToHashSet(StringComparer.Ordinal) : null;
        var initialAddress = Address.Text;
        bool preserveDraft = target == position && initialAddress != Location;
        Status.Text = sortOnly ? "正在排序…" : "正在读取…";
        try
        {
            path = path.Trim().Trim('"');
            DriveOverview[]? drives = null;
            FileEntry[] items;
            FileEntry[] unfiltered = [];
            if (path == Computer)
            {
                drives = await getDrives();
                items = [];
            }
            else
            {
                if (!Path.IsPathFullyQualified(path)) throw new IOException("请输入完整的本地目录路径。");
                path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1..3] != @":\")
                    throw new IOException("请输入本机磁盘路径。");
                var folder = new DirectoryInfo(path);
                items = await Task.Run(() =>
                {
                    if (sortOnly)
                    {
                        unfiltered = SortEntries(all, sort);
                        return Match(unfiltered, query, token);
                    }
                    if (new DriveInfo(path[..3]).DriveType == DriveType.Network)
                        throw new IOException("请输入本机磁盘路径。");
                    List<FileEntry> rows = [];
                    foreach (var file in folder.EnumerateFileSystemInfos())
                    {
                        token.ThrowIfCancellationRequested();
                        bool directory = file is DirectoryInfo;
                        rows.Add(new(file.FullName, file.Name, directory, file is FileInfo f ? f.Length : 0, file.LastWriteTimeUtc));
                        // Avoid extra list resets when enumeration finishes within a few frames.
                        if (!automatic && query.Length == 0 && (rows.Count == 64 ||
                            (rows.Count is 1024 or 8192 && elapsed.ElapsedMilliseconds >= 80)))
                        {
                            var preview = rows.ToArray();
                            DispatcherQueue.TryEnqueue(() =>
                            {
                                if (read != request) return;
                                if (firstBatch == 0) firstBatch = elapsed.ElapsedMilliseconds;
                                Volumes.Visibility = Visibility.Collapsed;
                                ListArea.Visibility = Visibility.Visible;
                                Heading.Text = "文件名";
                                Status.Text = $"已读取 {preview.Length:N0} 项，正在加载…";
                                Entries.ItemsSource = preview;
                            });
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    unfiltered = SortEntries(rows, sort);
                    var sorted = Match(unfiltered, query, token);
                    if (anchor != null)
                        anchorIndex = Array.FindIndex(sorted, x => x.Path == anchor.Path);
                    return sorted;
                }, token);
            }
            if (read != request) return;
            if (target != position || locate != null) CloseFilter();
            if (target.HasValue) position = target.Value;
            else if (!StringComparer.OrdinalIgnoreCase.Equals(Location, path))
            {
                history.RemoveRange(position + 1, history.Count - position - 1);
                history.Add(path);
                position++;
            }
            if (focused is ListViewItem driveItem && Volumes.IndexFromContainer(driveItem) >= 0 &&
                ReferenceEquals(focused, FocusManager.GetFocusedElement(XamlRoot)))
                RefreshButton.Focus(FocusState.Programmatic);
            Volumes.ItemsSource = drives;
            Volumes.Visibility = drives == null ? Visibility.Collapsed : Visibility.Visible;
            ListArea.Visibility = drives == null ? Visibility.Visible : Visibility.Collapsed;
            Heading.Text = drives == null ? "文件名" : "设备和驱动器";
            UpdateTrail(path);
            directoryItems = unfiltered;
            committed = items;
            Entries.ItemsSource = items;
            if (locate != null)
            {
                Entries.SelectedIndex = Array.FindIndex(items, item => item.Path.Equals(locate, StringComparison.OrdinalIgnoreCase));
                if (Entries.SelectedItem != null) Entries.ScrollIntoView(Entries.SelectedItem);
            }
            else if (selected != null) RestoreSelection(selected);
            if (anchorIndex >= 0) Entries.ScrollIntoView(items[anchorIndex], ScrollIntoViewAlignment.Leading);
            if (!preserveDraft && Address.Text == initialAddress)
            {
                Address.Text = path;
                if (Address.FocusState != FocusState.Unfocused)
                    (drives == null ? Entries : Volumes).Focus(FocusState.Programmatic);
                ShowTrail();
            }
            if (drives == null)
            {
                ShowCount();
                if (query.Length == 0 && items.Length >= 10000 && !sortOnly && !automatic)
                    Status.Text += $" · 首批 {firstBatch} ms · 加载 {elapsed.ElapsedMilliseconds} ms";
            }
            else Status.Text = drives.Length == 0 ? "没有可用的本地驱动器" : $"{drives.Length} 个驱动器";
            Watch(path);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (read != request) return;
            bool computer = Location == Computer;
            Volumes.Visibility = computer ? Visibility.Visible : Visibility.Collapsed;
            ListArea.Visibility = computer ? Visibility.Collapsed : Visibility.Visible;
            Heading.Text = computer ? "设备和驱动器" : "文件名";
            Entries.ItemsSource = committed;
            if (!preserveDraft && Address.Text == initialAddress) Address.Text = Location ?? path;
            Status.Text = error.Message;
        }
        finally
        {
            if (read == request)
            {
                read = null;
                Entries.IsHitTestVisible = true;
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
            (current == Computer ? Volumes : Entries).Focus(FocusState.Programmatic);
            ShowTrail();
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
            case VirtualKey.Up when Location is string path && path != Computer:
                OpenLocation(Directory.GetParent(path)?.FullName ?? Computer);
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
        if (e.Key == VirtualKey.Space && AddressConfirmed && SelectionCount == 1 &&
            Entries.SelectedItem is FileEntry { IsMedia: true } &&
            !Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
        {
            e.Handled = true;
            PreviewRequested?.Invoke(this);
            return;
        }
        if (e.Key == VirtualKey.Escape && FilterBox.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            CloseFilter();
            return;
        }
        if (e.Key == VirtualKey.Enter && Entries.SelectedItem is FileEntry entry) { e.Handled = true; await Open(entry); }
    }
    internal async Task Open(FileEntry entry)
    {
        if (read != null || filtering != null) return;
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
