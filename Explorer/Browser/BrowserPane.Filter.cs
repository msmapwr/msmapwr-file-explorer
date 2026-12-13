using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed partial class BrowserPane
{
    private FileEntry[] directoryItems = [];
    private CancellationTokenSource? filtering;

    internal Task Locate(string directory, string? path) => Navigate(directory, locate: path);

    internal void SetFilterHint(string hint) => ToolTipService.SetToolTip(FilterButton, hint);

    internal void FocusFilter()
    {
        if (read != null || Location is null or Computer) return;
        Heading.Visibility = Visibility.Collapsed;
        FilterBox.Visibility = Visibility.Visible;
        FilterGlyph.Glyph = "\uE711";
        FilterBox.Focus(FocusState.Keyboard);
        FilterBox.SelectAll();
    }

    private void CloseFilter()
    {
        FilterBox.Visibility = Visibility.Collapsed;
        Heading.Visibility = Visibility.Visible;
        FilterGlyph.Glyph = "\uE71C";
        FilterBox.Text = "";
        // A collapsed TextBox may skip TextChanged.
        if (read == null) ApplyFilter("");
    }

    private void ToggleFilter(object sender, RoutedEventArgs e)
    {
        if (FilterBox.Visibility == Visibility.Visible) CloseFilter();
        else FocusFilter();
    }

    private void FilterKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape) CloseFilter();
        else if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        Entries.Focus(FocusState.Keyboard);
    }

    private static FileEntry[] Match(FileEntry[] items, string text, CancellationToken token)
    {
        var query = new NameQuery(text);
        if (query.Empty) return items;
        List<FileEntry> result = [];
        foreach (var entry in items)
        {
            token.ThrowIfCancellationRequested();
            if (query.Matches(entry.Name, entry.Folder)) result.Add(entry);
        }
        return result.ToArray();
    }

    private void FilterChanged(object sender, TextChangedEventArgs e)
    {
        if (FilterBox.Visibility == Visibility.Visible) ApplyFilter(FilterBox.Text);
    }

    private async void ApplyFilter(string text)
    {
        if (read != null || Location is null or Computer) return;
        filtering?.Cancel();
        using var request = new CancellationTokenSource();
        filtering = request;
        EndMarquee();
        UpdateButtons();
        var items = directoryItems;
        var token = request.Token;
        try
        {
            if (text.Length != 0) await Task.Delay(100, token);
            var rows = text.Length == 0 ? items : await Task.Run(() => Match(items, text, token), token);
            if (token.IsCancellationRequested) return;
            var selected = Selection().Select(item => item.Path).ToHashSet(StringComparer.Ordinal);
            committed = rows;
            Entries.ItemsSource = rows;
            RestoreSelection(selected);
            ShowCount();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (filtering == request)
            {
                filtering = null;
                UpdateButtons();
            }
        }
    }
}
