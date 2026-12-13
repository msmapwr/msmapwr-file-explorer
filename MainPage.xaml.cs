using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace MFE;

public sealed partial class MainPage : Page
{
    private BrowserPane Active => rightFocused ? RightPane : LeftPane;
    private bool rightFocused;
    private bool rightInitialized;
    private bool IsSplit => Split.IsChecked == true;
    private Task<DriveOverview[]>? driveRead;
    private bool hideSidebar;
    private bool busy;
    private bool dialogOpen;
    private CancellationTokenSource? copying;

    public MainPage() => InitializeComponent();

    internal bool ProtectTransferOnClose()
    {
        if (copying != null) Operation.Text = "请等待复制完成或点击取消复制。";
        else if (busy) Operation.Text = "传输正在进行。请等待完成，或在 Windows 传输窗口中取消后关闭。";
        return busy;
    }

    private void Start(object sender, RoutedEventArgs args)
    {
        Loaded -= Start;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        AddPlace(Places, "用户目录", "\uE77B", home);
        AddPlace(Places, "桌面", "\uE7F4", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        AddPlace(Places, "下载", "\uE896", Windows.Storage.UserDataPaths.GetDefault().Downloads);
        AddPlace(Places, "文档", "\uE8A5", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        AddPlace(Places, "图片", "\uEB9F", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        AddPlace(Places, "音乐", "\uE8D6", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
        AddPlace(Places, "视频", "\uE714", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        LeftPane.Changed += UpdateToolbar;
        RightPane.Changed += UpdateToolbar;
        LeftPane.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => Activate(false)), true);
        RightPane.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => Activate(true)), true);
        LeftPane.DeferUpdates = RightPane.DeferUpdates = () => busy || dialogOpen || drag != null;
        BindFileInteractions(LeftPane);
        BindFileInteractions(RightPane);
        LeftPane.Initialize("左栏", GetDrives);
        PreviewKeyDown += FileShortcut;
        Activate(false);
        Layout.SizeChanged += (_, _) => UpdateSidebar();
        UpdateSidebar();
    }

    private void AddPlace(StackPanel list, string label, string glyph, string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 16 });
        row.Children.Add(new TextBlock { Text = label, MaxWidth = 128, TextTrimming = TextTrimming.CharacterEllipsis });
        var button = new Button
        {
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            Content = row,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, path);
        button.Click += (_, _) => Active.OpenLocation(path);
        list.Children.Add(button);
    }

    private async Task<DriveOverview[]> GetDrives()
    {
        if (driveRead is { IsCompleted: false }) return await driveRead;
        driveRead = Task.Run(DriveOverview.Read);
        var drives = await driveRead;
        Disks.Children.Clear();
        foreach (var drive in drives) AddPlace(Disks, drive.Label, "\uEDA2", drive.Root);
        return drives;
    }

    private void UpdateSidebar() =>
        Sidebar.Visibility = !hideSidebar && Layout.ActualWidth >= 940 ? Visibility.Visible : Visibility.Collapsed;

    private void ToggleSidebar(object sender, RoutedEventArgs args)
    {
        hideSidebar = Sidebar.Visibility == Visibility.Visible;
        Sidebar.Visibility = hideSidebar ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ToggleSplitKey(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (dialogOpen) return;
        args.Handled = true;
        Split.IsChecked = !IsSplit;
        ApplyLayout();
    }

    private void ToggleSplit(object sender, RoutedEventArgs args) => ApplyLayout();

    private void ApplyLayout()
    {
        var dual = IsSplit;
        LeftPane.FileList.CanDragItems = RightPane.FileList.CanDragItems = dual;
        var showBoth = dual ? Visibility.Visible : Visibility.Collapsed;
        Divider.Visibility = SwitchHint.Visibility = Equalize.Visibility = showBoth;
        Copy.Visibility = Move.Visibility = Advanced.Visibility = showBoth;
        LeftPane.Visibility = dual || !rightFocused ? Visibility.Visible : Visibility.Collapsed;
        RightPane.Visibility = dual || rightFocused ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumnSpan(LeftPane, dual ? 1 : 3);
        Grid.SetColumn(RightPane, dual ? 2 : 0);
        Grid.SetColumnSpan(RightPane, dual ? 1 : 3);
        if (dual && !rightInitialized)
        {
            rightInitialized = true;
            RightPane.Initialize("右栏", GetDrives);
        }
        Activate(rightFocused);
    }

    private void ResizePanes(object sender, DragDeltaEventArgs args)
    {
        double width = Panes.ActualWidth - Divider.ActualWidth;
        if (width < 640) return;
        SetSplit(Math.Clamp((LeftPane.ActualWidth + args.HorizontalChange) / width, 320 / width, 1 - 320 / width));
    }

    private void ResetSplit(object sender, RoutedEventArgs args) => SetSplit(0.5);

    private void SetSplit(double fraction)
    {
        LeftWidth.Width = new GridLength(fraction, GridUnitType.Star);
        RightWidth.Width = new GridLength(1 - fraction, GridUnitType.Star);
    }

    private void LeftFocus(object sender, RoutedEventArgs e) => Activate(false);
    private void RightFocus(object sender, RoutedEventArgs e) => Activate(true);

    private void Activate(bool right)
    {
        if (!IsSplit && right != rightFocused) return;
        rightFocused = right;
        LeftPane.SetActive(IsSplit && !right);
        RightPane.SetActive(IsSplit && right);
        ActiveLabel.Text = IsSplit ? (right ? "右栏" : "左栏") : "单栏";
        Copy.Label = right ? "复制到左栏" : "复制到右栏";
        Move.Label = right ? "移动到左栏" : "移动到右栏";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Copy, Copy.Label);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Move, Move.Label);
        UpdateToolbar();
    }

    private void UpdateToolbar()
    {
        var other = rightFocused ? LeftPane : RightPane;
        bool ready = !busy && !dialogOpen && Active.AddressConfirmed;
        Create.IsEnabled = Paste.IsEnabled = ready;
        Cut.IsEnabled = ClipboardCopy.IsEnabled = ready && Active.CanTransfer;
        Recycle.IsEnabled = Cut.IsEnabled;
        UndoRecycle.IsEnabled = !busy && !dialogOpen && undoBatch.Count > 0;
        Rename.IsEnabled = Cut.IsEnabled && Active.SelectionCount == 1;
        Advanced.IsEnabled = Copy.IsEnabled = Move.IsEnabled = IsSplit && Cut.IsEnabled && other.AddressConfirmed;
    }

    private void ComputerClick(object sender, RoutedEventArgs args) => Active.OpenLocation(BrowserPane.Computer);
    private void CopyClick(object sender, RoutedEventArgs args) => Transfer(Active, false);
    private void MoveClick(object sender, RoutedEventArgs args) => Transfer(Active, true);

    private void EditActiveAddress(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        e.Handled = true;
        if (!dialogOpen) Active.FocusAddress();
    }

    private async void RefreshActive(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        e.Handled = true;
        if (!dialogOpen) await Active.Refresh();
    }

    private void SwitchPane(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        if (!IsSplit || dialogOpen) return;
        (rightFocused ? LeftPane : RightPane).FocusAddress();
        e.Handled = true;
    }

    private void SearchClick(object sender, RoutedEventArgs args) => Search();

    private void FilterShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (dialogOpen) return;
        args.Handled = true;
        Active.FocusFilter();
    }

    private void SearchShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Search();
    }

    private async void Search()
    {
        var pane = Active;
        if (dialogOpen || pane.Location is not string location) return;
        dialogOpen = true;
        try
        {
            var dialog = new SearchDialog(location) { XamlRoot = XamlRoot };
            await dialog.ShowAsync();
            if (dialog.Destination != null) await pane.Locate(dialog.Destination, dialog.SelectedPath);
        }
        finally { dialogOpen = false; }
    }

    private void AdvancedClick(object sender, RoutedEventArgs args) => Transfer(Active, false, true);
    private void CancelClick(object sender, RoutedEventArgs args) => copying?.Cancel();

    private async Task AdvancedCopy(FileEntry[] selected, string destination)
    {
        var replace = new CheckBox { Content = "替换大小或修改时间不同的同名文件" };
        var verify = new CheckBox { Content = "复制后校验 SHA-256" };
        var options = new StackPanel { Spacing = 8 };
        options.Children.Add(new TextBlock { Text = $"来源  {Path.GetDirectoryName(selected[0].Path)}（{selected.Length} 项）", TextWrapping = TextWrapping.Wrap });
        options.Children.Add(new TextBlock { Text = $"目标  {destination}", TextWrapping = TextWrapping.Wrap });
        options.Children.Add(new TextBlock { Text = "默认跳过同名文件，合并目录，跳过链接。", TextWrapping = TextWrapping.Wrap });
        options.Children.Add(replace);
        options.Children.Add(verify);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = "高级复制", Content = options,
            PrimaryButtonText = "开始复制", CloseButtonText = "取消"
        };
        dialogOpen = true;
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                Operation.Text = "已取消复制。";
                return;
            }
        }
        finally { dialogOpen = false; }

        using var request = new CancellationTokenSource();
        copying = request;
        CancelCopy.Visibility = Visibility.Visible;
        var progress = new Progress<string>(message =>
        {
            if (copying == request) Operation.Text = message;
        });
        var job = new DifferentialCopy(replace.IsChecked == true, verify.IsChecked == true, progress, request.Token);
        try
        {
            await Task.Run(() => job.Run(selected, destination));
            Operation.Text = $"复制结束 · {job.Summary}";
        }
        catch (OperationCanceledException) { Operation.Text = $"已取消 · {job.Summary}"; }
        catch (Exception error) { Operation.Text = $"复制停止 · {job.Summary} · {error.Message}"; }
        finally
        {
            copying = null;
            CancelCopy.Visibility = Visibility.Collapsed;
        }
    }

    private async void Transfer(BrowserPane source, bool move, bool advanced = false)
    {
        if (!IsSplit || dialogOpen) return;
        var other = source == LeftPane ? RightPane : LeftPane;
        var selected = source.Selection();
        if (busy || !source.AddressConfirmed || selected.Length == 0) return;
        if (!other.AddressConfirmed || other.Location is not string destination)
        {
            Operation.Text = "请在对栏确认地址并等待目录加载完成。";
            return;
        }
        await TransferItems(selected, destination, move, advanced);
    }

    private async Task TransferItems(FileEntry[] selected, string destination, bool move, bool advanced)
    {
        if (InvalidTarget(selected, destination))
        {
            Operation.Text = "请选择其他目标目录，文件夹不能传到自身或子目录。";
            return;
        }

        busy = true;
        UpdateToolbar();
        var verb = move ? "移动" : "复制";
        Operation.Text = $"正在{verb} {selected.Length} 项到 {destination}…";
        try
        {
            if (advanced)
            {
                await AdvancedCopy(selected, destination);
                return;
            }
            var completed = await ShellTransfer.Run(selected.Select(x => x.Path).ToArray(), destination, move);
            Operation.Text = completed ? $"{verb}操作已结束。" : $"{verb}已取消或部分项目已跳过。";
        }
        catch (Exception error) { Operation.Text = $"{verb}未完成。{error.Message}"; }
        finally
        {
            await RefreshViews();
            busy = false;
            UpdateToolbar();
        }
    }

    private static bool InvalidTarget(FileEntry[] selected, string destination) =>
        selected.Any(item => StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(item.Path), destination) ||
            (item.Folder && (StringComparer.OrdinalIgnoreCase.Equals(item.Path, destination) ||
            destination.StartsWith(item.Path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))));
}
