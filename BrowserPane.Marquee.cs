using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Data;
using Windows.Foundation;
using Windows.System;

namespace MFE;

public sealed partial class BrowserPane
{
    private readonly DispatcherTimer scrollTick = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private ScrollViewer? scrolling;
    private Point origin, pointer;
    private double startOffset;
    private ItemIndexRange[] prior = [];
    private (int, int) range = (-1, -1);

    private void SetupMarquee()
    {
        ListArea.AddHandler(PointerPressedEvent, new PointerEventHandler(StartMarquee), true);
        ListArea.PointerMoved += (_, e) =>
        {
            if (scrolling == null) return;
            pointer = e.GetCurrentPoint(ListArea).Position;
            DrawMarquee();
        };
        ListArea.PointerReleased += (_, _) => EndMarquee();
        ListArea.PointerCaptureLost += (_, _) => EndMarquee();
        scrollTick.Tick += (_, _) =>
        {
            if (scrolling == null) return;
            int step = pointer.Y < 16 ? -24 : pointer.Y > ListArea.ActualHeight - 16 ? 24 : 0;
            if (step != 0) scrolling.ChangeView(null, Math.Clamp(scrolling.VerticalOffset + step, 0, scrolling.ScrollableHeight), null, true);
            DrawMarquee();
        };
    }

    private void StartMarquee(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(ListArea);
        if (!AddressConfirmed || committed.Length == 0 || !point.Properties.IsLeftButtonPressed ||
            point.PointerDeviceType != Microsoft.UI.Input.PointerDeviceType.Mouse ||
            point.Position.X > ListArea.ActualWidth - 16) return;
        for (var node = e.OriginalSource as DependencyObject; node != null && node != ListArea; node = VisualTreeHelper.GetParent(node))
            if (node is ListViewItem or Microsoft.UI.Xaml.Controls.Primitives.ScrollBar) return;
        DependencyObject? parent = Entries.ItemsPanelRoot;
        while (parent != null && parent is not ScrollViewer) parent = VisualTreeHelper.GetParent(parent);
        if (parent is not ScrollViewer view || !ListArea.CapturePointer(e.Pointer)) return;
        e.Handled = true;
        scrolling = view;
        startOffset = view.VerticalOffset;
        origin = pointer = point.Position;
        prior = e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control) ? Entries.SelectedRanges.ToArray() : [];
        if (prior.Length == 0) Entries.SelectedItems.Clear();
        scrollTick.Start();
    }

    private void DrawMarquee()
    {
        if (scrolling == null || Entries.ItemsPanelRoot is not ItemsStackPanel panel ||
            panel.FirstVisibleIndex < 0 || Entries.ContainerFromIndex(panel.FirstVisibleIndex) is not ListViewItem row ||
            row.ActualHeight <= 0) return;
        double y = origin.Y + startOffset - scrolling.VerticalOffset;
        double top = Math.Min(y, pointer.Y), bottom = Math.Max(y, pointer.Y);
        if (bottom - top < 3 && Marquee.Visibility == Visibility.Collapsed) return;
        double visibleTop = Math.Clamp(top, 0, ListArea.ActualHeight);
        Marquee.Margin = new Thickness(Math.Max(0, Math.Min(origin.X, pointer.X)), visibleTop, 0, 0);
        Marquee.Width = Math.Min(ListArea.ActualWidth, Math.Abs(pointer.X - origin.X));
        Marquee.Height = Math.Clamp(bottom - visibleTop, 0, ListArea.ActualHeight - visibleTop);
        Marquee.Visibility = Visibility.Visible;
        double zero = row.TransformToVisual(ListArea).TransformPoint(default).Y - panel.FirstVisibleIndex * row.ActualHeight;
        int first = Math.Max(0, (int)Math.Floor((top - zero) / row.ActualHeight));
        int last = Math.Min(committed.Length - 1, (int)Math.Floor((bottom - zero) / row.ActualHeight));
        if (range == (first, last)) return;
        var (oldFirst, oldLast) = range;
        range = (first, last);
        // Change only the edges of a growing selection during auto-scroll.
        if (oldFirst >= 0 && oldLast >= oldFirst && first <= oldFirst && last >= oldLast)
        {
            if (first < oldFirst) Entries.SelectRange(new ItemIndexRange(first, (uint)(oldFirst - first)));
            if (last > oldLast) Entries.SelectRange(new ItemIndexRange(oldLast + 1, (uint)(last - oldLast)));
            return;
        }
        if (oldFirst >= 0)
        {
            Entries.SelectedItems.Clear();
            foreach (var selected in prior) Entries.SelectRange(selected);
        }
        if (last >= first) Entries.SelectRange(new ItemIndexRange(first, (uint)(last - first + 1)));
    }

    private void EndMarquee()
    {
        if (scrolling == null) return;
        scrolling = null;
        scrollTick.Stop();
        range = (-1, -1);
        prior = [];
        Marquee.Visibility = Visibility.Collapsed;
        ListArea.ReleasePointerCaptures();
    }
}
