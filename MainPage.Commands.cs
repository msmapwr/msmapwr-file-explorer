using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed partial class MainPage
{
    internal Action<ElementTheme> ApplyWindowTheme { get; set; } = null!;

    private async Task<ContentDialogResult> ShowDialog(ContentDialog dialog)
    {
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = preferences.Theme;
        return await dialog.ShowAsync();
    }

    private ExplorerPreferences preferences = new();
    private readonly List<KeyboardAccelerator> customKeys = [];

    private void ApplyPreferences(ExplorerPreferences settings)
    {
        preferences = settings;
        ApplyWindowTheme(settings.Theme);
        hideSidebar = !settings.ShowSidebar;
        UpdateSidebar();
        SetSplit(settings.LeftPercent / 100d);

        foreach (var old in customKeys) KeyboardAccelerators.Remove(old);
        customKeys.Clear();
        foreach (var (command, key) in settings.Keys)
        {
            var accelerator = new KeyboardAccelerator
            {
                Key = (VirtualKey)key[^1],
                Modifiers = VirtualKeyModifiers.Control |
                    (key.Contains("Shift") ? VirtualKeyModifiers.Shift : VirtualKeyModifiers.None)
            };
            accelerator.Invoked += (_, args) =>
            {
                if (dialogOpen) return;
                args.Handled = true;
                ExecuteShortcut(command);
            };
            customKeys.Add(accelerator);
            KeyboardAccelerators.Add(accelerator);
        }

        string Hint(Shortcut id) => $"{ExplorerPreferences.Labels[id]} ({settings.Keys[id]})";
        ToolTipService.SetToolTip(PaletteButton, Hint(Shortcut.Palette));
        ToolTipService.SetToolTip(SettingsButton, Hint(Shortcut.Settings));
        ToolTipService.SetToolTip(SearchButton, Hint(Shortcut.Search));
        ToolTipService.SetToolTip(Split, Hint(Shortcut.Split));
        LeftPane.SetFilterHint(Hint(Shortcut.Filter));
        RightPane.SetFilterHint(Hint(Shortcut.Filter));
    }

    private void ExecuteShortcut(Shortcut id)
    {
        switch (id)
        {
            case Shortcut.Palette: ShowPalette(); break;
            case Shortcut.Settings: ShowSettings(); break;
            case Shortcut.Search: Search(); break;
            case Shortcut.Filter: Active.FocusFilter(); break;
            case Shortcut.Split:
                Split.IsChecked = !IsSplit;
                ApplyLayout();
                break;
        }
    }

    private List<PaletteAction> AvailableActions()
    {
        var pane = Active;
        List<PaletteAction> actions = [];
        void AddShortcut(Shortcut id) => actions.Add(new(ExplorerPreferences.Labels[id], preferences.Keys[id], () => ExecuteShortcut(id)));
        AddShortcut(Shortcut.Search);
        if (pane.Location is not null and not BrowserPane.Computer) AddShortcut(Shortcut.Filter);
        AddShortcut(Shortcut.Split);
        AddShortcut(Shortcut.Settings);
        actions.Add(new("打开 Msmapwr Git", "", OpenGit));
        actions.Add(new("此电脑", "", () => pane.OpenLocation(BrowserPane.Computer)));
        actions.Add(new("编辑地址", "Ctrl+L", pane.FocusAddress));
        actions.Add(new("刷新", "F5", () => _ = pane.Refresh()));
        actions.Add(new("切换导航栏", "", ChangeSidebar));
        if (IsSplit)
        {
            actions.Add(new("等宽分栏", "", () => SetSplit(0.5)));
            actions.Add(new("切换到对栏", "F6", (rightFocused ? LeftPane : RightPane).FocusAddress));
        }
        if (Create.IsEnabled)
        {
            actions.Add(new("新建文件夹", "Ctrl+Shift+N", () => RequestName(NameOperation.NewFolder)));
            actions.Add(new("新建空白文件", "", () => RequestName(NameOperation.NewFile)));
            actions.Add(new("粘贴", "Ctrl+V", PasteFiles));
        }
        if (Rename.IsEnabled)
        {
            actions.Add(new("重命名", "F2", () => RequestName(NameOperation.Rename)));
            if (pane.FileList.SelectedItem is FileEntry { Folder: false })
                actions.Add(new("预览", "Space", () => PreviewMedia(pane)));
        }
        if (Cut.IsEnabled)
        {
            actions.Add(new("复制", "Ctrl+C", () => PutFilesOnClipboard(false)));
            actions.Add(new("剪切", "Ctrl+X", () => PutFilesOnClipboard(true)));
            actions.Add(new("移至回收站", "Delete", RecycleSelection));
        }
        if (UndoRecycle.IsEnabled) actions.Add(new("撤销删除", "Ctrl+Z", RestoreSelection));
        if (Advanced.IsEnabled)
        {
            actions.Add(new(Copy.Label, "", () => Transfer(pane, false)));
            actions.Add(new(Move.Label, "", () => Transfer(pane, true)));
            actions.Add(new("高级复制", "", () => Transfer(pane, false, true)));
        }
        return actions;
    }

    private void GitClick(object sender, RoutedEventArgs args) => OpenGit();

    internal Action<string?> LaunchGit { get; set; } = null!;

    private void OpenGit()
    {
        var path = Active.AddressConfirmed ? Active.Location : null;
        if (Active.SelectionCount == 1 && Active.FileList.SelectedItem is FileEntry { Folder: true } folder && path != null)
            path = folder.Path;
        if (!busy && !dialogOpen) LaunchGit(path == BrowserPane.Computer ? null : path);
    }

    private void PaletteClick(object sender, RoutedEventArgs args) => ShowPalette();
    private void SettingsClick(object sender, RoutedEventArgs args) => ShowSettings();

    private async void ShowPalette()
    {
        if (busy || dialogOpen || drag != null) return;
        var palette = new CommandDialog(AvailableActions());
        dialogOpen = true;
        try { await ShowDialog(palette); }
        finally { dialogOpen = false; UpdateToolbar(); }
        palette.Result?.Execute();
    }

    private async void ShowSettings()
    {
        if (busy || dialogOpen || drag != null) return;
        dialogOpen = true;
        try
        {
            var dialog = new PreferencesDialog(preferences);
            if (await ShowDialog(dialog) != ContentDialogResult.Primary) return;
            await dialog.Result.SaveAsync();
            ApplyPreferences(dialog.Result);
            Operation.Text = "设置已保存。";
        }
        catch (Exception e) { Operation.Text = $"设置未能应用。{e.Message}"; }
        finally { dialogOpen = false; UpdateToolbar(); }
    }
}
