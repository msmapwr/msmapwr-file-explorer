using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;

namespace MFE;

public sealed partial class MainPage
{
    private enum NameOperation { NewFolder, NewFile, Rename }

    private void FileShortcut(object sender, KeyRoutedEventArgs args)
    {
        if (busy || dialogOpen || (!Active.AddressConfirmed && args.Key != VirtualKey.Z) ||
            FocusManager.GetFocusedElement(XamlRoot) is TextBox) return;

        static bool Down(VirtualKey key) =>
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (args.Key is not (VirtualKey.C or VirtualKey.X or VirtualKey.V or VirtualKey.N or VirtualKey.F2 or VirtualKey.Delete or VirtualKey.Z)
            || Down(VirtualKey.Menu)) return;
        bool control = Down(VirtualKey.Control);
        bool shift = Down(VirtualKey.Shift);
        switch (args.Key)
        {
            case VirtualKey.C or VirtualKey.X when control && !shift && Active.CanTransfer:
                PutFilesOnClipboard(args.Key == VirtualKey.X);
                break;
            case VirtualKey.V when control && !shift:
                PasteFiles();
                break;
            case VirtualKey.N when control && shift:
                RequestName(NameOperation.NewFolder);
                break;
            case VirtualKey.Delete when !control && !shift && Active.CanTransfer:
                RecycleSelection();
                break;
            case VirtualKey.Z when control && !shift && undoBatch.Count > 0:
                RestoreSelection();
                break;
            case VirtualKey.F2 when !control && !shift && Active.SelectionCount == 1:
                RequestName(NameOperation.Rename);
                break;
            default: return;
        }
        args.Handled = true;
    }

    private Task RefreshViews() => rightInitialized
        ? Task.WhenAll(LeftPane.Refresh(), RightPane.Refresh())
        : LeftPane.Refresh();

    private void CutClick(object sender, RoutedEventArgs args) => PutFilesOnClipboard(true);
    private void ClipboardCopyClick(object sender, RoutedEventArgs args) => PutFilesOnClipboard(false);
    private void PasteClick(object sender, RoutedEventArgs args) => PasteFiles();
    private void CreateFolder(object sender, RoutedEventArgs args) => RequestName(NameOperation.NewFolder);
    private void CreateFile(object sender, RoutedEventArgs args) => RequestName(NameOperation.NewFile);
    private void RenameClick(object sender, RoutedEventArgs args) => RequestName(NameOperation.Rename);

    private static async Task<IStorageItem> ResolveItem(FileEntry entry)
    {
        if (entry.Folder) return await StorageFolder.GetFolderFromPathAsync(entry.Path);
        return await StorageFile.GetFileFromPathAsync(entry.Path);
    }

    private async void PutFilesOnClipboard(bool cut)
    {
        if (busy || dialogOpen || !Active.CanTransfer) return;
        var selection = Active.Selection();
        busy = true;
        UpdateToolbar();
        try
        {
            var items = new List<IStorageItem>(selection.Length);
            foreach (var entry in selection) items.Add(await ResolveItem(entry));
            var package = new DataPackage
            {
                RequestedOperation = cut ? DataPackageOperation.Move : DataPackageOperation.Copy
            };
            package.SetStorageItems(items);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            Operation.Text = $"已{(cut ? "剪切" : "复制")} {items.Count} 项到剪贴板";
        }
        catch (Exception error) { Operation.Text = $"剪贴板写入失败。{error.Message}"; }
        finally
        {
            busy = false;
            UpdateToolbar();
        }
    }

    private async void PasteFiles()
    {
        var pane = Active;
        if (busy || dialogOpen || !pane.AddressConfirmed || pane.Location is not string destination) return;
        busy = true;
        UpdateToolbar();
        try
        {
            var data = Clipboard.GetContent();
            if (!data.Contains(StandardDataFormats.StorageItems))
            {
                Operation.Text = "剪贴板中没有可粘贴的文件。";
                return;
            }
            bool move = data.RequestedOperation == DataPackageOperation.Move;
            var files = await data.GetStorageItemsAsync();
            List<FileEntry> selected = [];
            foreach (var file in files)
            {
                var path = file.Path;
                if (path.Length <= 3 || !char.IsAsciiLetter(path[0]) || path[1..3] != @":\" ||
                    new DriveInfo(path[..3]).DriveType == DriveType.Network)
                    throw new IOException("仅支持本地文件和文件夹。");
                selected.Add(new(path, file.Name, file.IsOfType(StorageItemTypes.Folder), 0, default));
            }
            if (selected.Count == 0) throw new IOException("没有可以粘贴的项目。");
            if (pane != Active || !pane.AddressConfirmed || pane.Location != destination)
            {
                Operation.Text = "目标位置已切换，请重新粘贴。";
                return;
            }
            await TransferItems(selected.ToArray(), destination, move, false);
        }
        catch (Exception error) { Operation.Text = $"粘贴失败。{error.Message}"; }
        finally
        {
            busy = false;
            UpdateToolbar();
        }
    }

    private async void RequestName(NameOperation operation)
    {
        if (busy || dialogOpen || !Active.AddressConfirmed || Active.Location is not string directory) return;
        if (operation == NameOperation.Rename && Active.SelectionCount != 1) return;
        var original = operation == NameOperation.Rename ? Active.Selection().SingleOrDefault() : null;
        if (operation == NameOperation.Rename && original == null) return;
        var title = operation switch
        {
            NameOperation.NewFolder => "新建文件夹",
            NameOperation.NewFile => "新建空白文件",
            _ => "重命名"
        };
        var input = new TextBox { Text = original?.Name ?? "", Header = "名称", MaxLength = 255 };
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(input);
        panel.Children.Add(warning);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = title, Content = panel, PrimaryButtonText = "确定",
            CloseButtonText = "取消", DefaultButton = ContentDialogButton.Primary
        };
        dialog.Opened += (_, _) =>
        {
            input.Focus(FocusState.Programmatic);
            input.SelectAll();
            if (original is { Folder: false } && Path.GetFileNameWithoutExtension(original.Name).Length > 0)
                input.SelectionLength = Path.GetFileNameWithoutExtension(original.Name).Length;
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            string name = input.Text;
            if (string.IsNullOrWhiteSpace(name) || name.EndsWith('.') || name.EndsWith(' ') ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                warning.Text = "请输入有效名称，末尾不能是空格或句点。";
                args.Cancel = true;
            }
        };
        dialogOpen = true;
        UpdateToolbar();
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            string name = input.Text;
            if (original?.Name == name) return;
            busy = true;
            if (original != null)
            {
                var item = await ResolveItem(original);
                await item.RenameAsync(name, NameCollisionOption.FailIfExists);
            }
            else
            {
                var folder = await StorageFolder.GetFolderFromPathAsync(directory);
                if (operation == NameOperation.NewFolder)
                    await folder.CreateFolderAsync(name, CreationCollisionOption.FailIfExists);
                else
                    await folder.CreateFileAsync(name, CreationCollisionOption.FailIfExists);
            }
            Operation.Text = $"{title}成功 · {name}";
            await RefreshViews();
        }
        catch (Exception error) { Operation.Text = $"{title}失败。{error.Message}"; }
        finally
        {
            busy = false;
            dialogOpen = false;
            UpdateToolbar();
        }
    }
}
