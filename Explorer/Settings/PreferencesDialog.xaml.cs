using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed partial class PreferencesDialog : ContentDialog
{
    private readonly Dictionary<Shortcut, TextBox> editors = [];
    internal ExplorerPreferences Result { get; private set; } = new();

    internal PreferencesDialog(ExplorerPreferences current)
    {
        InitializeComponent();
        foreach (var (id, label) in ExplorerPreferences.Labels)
        {
            var row = new Grid();
            var editor = new TextBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Right, MaxLength = 24 };
            AutomationProperties.SetName(editor, label + "快捷键");
            AutomationProperties.SetAutomationId(editor, "Key" + id);
            editor.PreviewKeyDown += RecordShortcut;
            editors.Add(id, editor);
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(editor);
            Fields.Children.Add(row);
        }
        Fill(current);
    }

    private static void RecordShortcut(object sender, KeyRoutedEventArgs args)
    {
        static bool Down(VirtualKey key) => Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (args.Key is < VirtualKey.A or > VirtualKey.Z || !Down(VirtualKey.Control) || Down(VirtualKey.Menu)) return;
        bool shift = Down(VirtualKey.Shift);
        if (!shift && args.Key is VirtualKey.C or VirtualKey.V or VirtualKey.X or VirtualKey.A or VirtualKey.Z or VirtualKey.Y) return;
        args.Handled = true;
        var editor = (TextBox)sender;
        editor.Text = (shift ? "Ctrl+Shift+" : "Ctrl+") + args.Key;
        editor.SelectAll();
    }

    private void Fill(ExplorerPreferences preferences)
    {
        ThemeChoice.SelectedIndex = (int)preferences.Theme;
        SidebarChoice.IsChecked = preferences.ShowSidebar;
        Ratio.SelectedIndex = (preferences.LeftPercent - 30) / 10;
        foreach (var (id, editor) in editors) editor.Text = preferences.Keys[id];
        Error.Visibility = Visibility.Collapsed;
    }

    private void ResetClick(object sender, RoutedEventArgs args) => Fill(new());

    private void ValidateSettings(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        Result = new()
        {
            Theme = (ElementTheme)ThemeChoice.SelectedIndex,
            ShowSidebar = SidebarChoice.IsChecked == true,
            LeftPercent = 30 + 10 * Ratio.SelectedIndex,
            Keys = editors.ToDictionary(pair => pair.Key, pair => pair.Value.Text)
        };
        if (Result.Validate() is not string error) return;
        args.Cancel = true;
        Error.Text = error;
        Error.Visibility = Visibility.Visible;
    }
}
