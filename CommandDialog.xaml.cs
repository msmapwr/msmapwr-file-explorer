using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed record PaletteAction(string Label, string Keys, Action Execute)
{
    public override string ToString() => Label;
}

public sealed partial class CommandDialog : ContentDialog
{
    private readonly List<PaletteAction> actions;
    internal PaletteAction? Result { get; private set; }

    internal CommandDialog(List<PaletteAction> available)
    {
        actions = available;
        InitializeComponent();
        Opened += (_, _) =>
        {
            Filter();
            Query.Focus(FocusState.Programmatic);
        };
    }

    private void QueryChanged(object sender, TextChangedEventArgs e) => Filter();

    private void Filter()
    {
        var query = Query.Text.Trim();
        var matches = actions.Where(item => item.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Keys.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Commands.ItemsSource = matches;
        Empty.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (matches.Length > 0) Select(0);
    }

    private void Select(int index)
    {
        Commands.SelectedIndex = index;
        Commands.ScrollIntoView(Commands.SelectedItem);
    }

    private void QueryKey(object sender, KeyRoutedEventArgs e)
    {
        int count = Commands.Items.Count;
        if (count > 0 && e.Key is VirtualKey.Up or VirtualKey.Down)
        {
            e.Handled = true;
            Select((Commands.SelectedIndex + (e.Key == VirtualKey.Up ? -1 : 1) + count) % count);
        }
        else ListKey(sender, e);
    }

    private void ListKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        if (Commands.SelectedItem is PaletteAction item) Run(item);
    }

    private void RunClick(object sender, ItemClickEventArgs e) => Run((PaletteAction)e.ClickedItem);

    private void Run(PaletteAction item)
    {
        Result = item;
        Hide();
    }
}
