using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.DragDrop;

namespace MFE;

public sealed partial class MainPage
{
    private const string DragFormat = "MFE.InternalFileSelection";
    private sealed record PaneDrag(BrowserPane Source, string Directory, string Destination, FileEntry[] Items);
    private PaneDrag? drag;

    private void BindFileInteractions(BrowserPane pane)
    {
        var list = pane.FileList;
        pane.PreviewRequested += PreviewMedia;
        list.ContextRequested += (_, args) => ShowFileMenu(pane, args);
        list.AllowDrop = true;
        list.DragItemsStarting += (_, args) =>
        {
            var other = pane == LeftPane ? RightPane : LeftPane;
            if (!IsSplit || busy || dialogOpen || !pane.AddressConfirmed || !other.AddressConfirmed ||
                args.Items.Count == 0)
            {
                args.Cancel = true;
                return;
            }

            var items = args.Items.Cast<FileEntry>().ToArray();
            if (InvalidTarget(items, other.Location!))
            {
                Operation.Text = "请将文件拖到其他目录，不能拖到自身或子目录。";
                args.Cancel = true;
                return;
            }

            drag = new(pane, pane.Location!, other.Location!, items);
            args.Data.SetData(DragFormat, "selection");
            args.Data.RequestedOperation = DataPackageOperation.Copy;
        };
        list.DragItemsCompleted += (_, _) => drag = null;
        list.DragOver += (_, args) => SetDropEffect(pane, args);
        list.Drop += async (_, args) =>
        {
            SetDropEffect(pane, args);
            if (args.AcceptedOperation == DataPackageOperation.None || drag is not { } source) return;
            drag = null;
            await TransferItems(source.Items, pane.Location!, args.AcceptedOperation == DataPackageOperation.Move, false);
        };
    }

    private void SetDropEffect(BrowserPane pane, DragEventArgs args)
    {
        args.Handled = true;
        args.AcceptedOperation = DataPackageOperation.None;
        if (drag is not { } source || !IsSplit || busy || dialogOpen || pane == source.Source ||
            pane.Location != source.Destination || !pane.AddressConfirmed ||
            !source.Source.AddressConfirmed || source.Source.Location != source.Directory ||
            !args.DataView.Contains(DragFormat)) return;

        bool move = args.Modifiers.HasFlag(DragDropModifiers.Shift);
        args.AcceptedOperation = move ? DataPackageOperation.Move : DataPackageOperation.Copy;
        args.DragUIOverride.Caption = $"{(move ? "移动" : "复制")} {source.Items.Length} 项到 {pane.Location}";
    }

    private async void PreviewClick(object sender, RoutedEventArgs e)
    {
        if (busy || dialogOpen) return;
        if (Active.SelectionCount == 1 && Active.FileList.SelectedItem is FileEntry { Folder: false })
            PreviewMedia(Active);
        else
        {
            try { await MediaPreview.PickAsync(this); }
            catch (Exception ex) { Operation.Text = ex.Message; }
        }
    }

    private void PreviewMedia(BrowserPane pane)
    {
        if (dialogOpen || busy || !pane.AddressConfirmed || pane.SelectionCount != 1) return;
        var rows = pane.VisibleItems;
        var list = pane.FileList;
        int selected = list.SelectedIndex;
        if (selected < 0 || rows[selected].Folder) return;
        try
        {
            var viewer = new MediaPreview(rows, selected, ActualTheme);
            viewer.Closed += (_, _) =>
            {
                if (!IsLoaded || !IsEnabled || pane.VisibleItems != rows || list.SelectedIndex != selected ||
                    pane.SelectionCount != 1 || pane != Active || dialogOpen) return;
                list.SelectedIndex = viewer.SelectedIndex;
                list.ScrollIntoView(rows[viewer.SelectedIndex]);
                list.Focus(FocusState.Keyboard);
            };
            viewer.Activate();
        }
        catch (Exception error) { Operation.Text = $"预览失败。{error.Message}"; }
    }

    private void ShowFileMenu(BrowserPane pane, ContextRequestedEventArgs args)
    {
        if (busy || dialogOpen || !pane.AddressConfirmed) return;
        args.Handled = true;
        Activate(pane == RightPane);
        var list = pane.FileList;
        var options = new FlyoutShowOptions();
        FrameworkElement anchor = list;
        if (args.TryGetPosition(list, out var point))
        {
            options.Position = point;
            var element = args.OriginalSource as DependencyObject;
            while (element != null && element != list && element is not ListViewItem)
                element = VisualTreeHelper.GetParent(element);
            if (element is not ListViewItem row) list.SelectedItems.Clear();
            else if (!row.IsSelected) list.SelectedItem = row.Content;
        }
        else if (list.SelectedIndex >= 0 && list.ContainerFromIndex(list.SelectedIndex) is ListViewItem selected)
        {
            anchor = selected;
        }

        var directory = pane.Location;
        var items = pane.Selection();
        var menu = new MenuFlyout();
        void Add(string label, Action action, string shortcut = "")
        {
            var item = new MenuFlyoutItem { Text = label, KeyboardAcceleratorTextOverride = shortcut };
            item.Click += (_, _) =>
            {
                if (busy || dialogOpen || pane != Active || !pane.AddressConfirmed ||
                    pane.Location != directory || !items.SequenceEqual(pane.Selection())) return;
                action();
            };
            menu.Items.Add(item);
        }

        if (items.Length != 0)
        {
            if (items.Length == 1) Add("打开", () => _ = pane.Open(items[0]), "Enter");
            if (items.Length == 1 && !items[0].Folder) Add("预览", () => PreviewMedia(pane), "Space");
            Add("剪切", () => PutFilesOnClipboard(true), "Ctrl+X");
            Add("复制", () => PutFilesOnClipboard(false), "Ctrl+C");
            if (items.Length == 1) Add("重命名", () => RequestName(NameOperation.Rename), "F2");
            Add("移至回收站", RecycleSelection, "Delete");
            if (IsSplit && Copy.IsEnabled)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
                Add(Copy.Label, () => Transfer(pane, false));
                Add(Move.Label, () => Transfer(pane, true));
                Add("高级复制", () => Transfer(pane, false, true));
            }
        }
        else
        {
            Add("新建文件夹", () => RequestName(NameOperation.NewFolder), "Ctrl+Shift+N");
            Add("新建空白文件", () => RequestName(NameOperation.NewFile));
            Add("粘贴", PasteFiles, "Ctrl+V");
            Add("刷新", () => _ = pane.Refresh(), "F5");
        }
        menu.ShowAt(anchor, options);
    }
}
