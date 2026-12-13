using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace MFE;

public sealed partial class BrowserPane
{
    private static readonly Dictionary<string, Task<BitmapImage?>> icons = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim iconSlots = new(4);

    private void IconLoaded(object sender, RoutedEventArgs args) => UpdateIcon((Image)sender);

    private void IconChanged(FrameworkElement sender, DataContextChangedEventArgs args) =>
        UpdateIcon((Image)sender);

    private void IconUnloaded(object sender, RoutedEventArgs args)
    {
        var image = (Image)sender;
        (image.Tag as CancellationTokenSource)?.Cancel();
        image.Source = null;
    }

    private static async void UpdateIcon(Image image)
    {
        (image.Tag as CancellationTokenSource)?.Cancel();
        image.Source = null;
        if (!image.IsLoaded || image.Parent is not Grid parent) return;
        var fallback = (FontIcon)parent.Children[0];
        fallback.Visibility = Visibility.Visible;
        if (image.DataContext is not FileEntry entry) return;

        string extension = System.IO.Path.GetExtension(entry.Name);
        if (extension.Length == 0 && !entry.Folder) return;
        extension = extension.ToLowerInvariant();
        if (!entry.Folder && extension is ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" or ".heic" or ".mp4" or ".mov" or ".mkv" or ".avi" or ".webm")
        {
            using var request = new CancellationTokenSource();
            image.Tag = request;
            var preview = await ReadIcon(entry, request.Token);
            if (image.Tag != request) return;
            image.Tag = null;
            if (request.IsCancellationRequested || !ReferenceEquals(image.DataContext, entry) || preview == null) return;
            image.Source = preview;
            fallback.Visibility = Visibility.Collapsed;
            return;
        }
        string key = extension is ".exe" or ".lnk" or ".ico" ? entry.Path : extension;
        if (entry.Folder) key = "<folder>";
        if (!icons.TryGetValue(key, out var pending))
        {
            if (icons.Count >= 128) icons.Remove(icons.Keys.First());
            icons[key] = pending = ReadIcon(entry);
        }
        var bitmap = await pending;
        if (bitmap == null || !image.IsLoaded || !ReferenceEquals(image.DataContext, entry)) return;
        image.Source = bitmap;
        fallback.Visibility = Visibility.Collapsed;
    }

    private static async Task<BitmapImage?> ReadIcon(FileEntry entry, CancellationToken token = default)
    {
        try { await iconSlots.WaitAsync(token); }
        catch (OperationCanceledException) { return null; }
        try
        {
            IStorageItemProperties item = entry.Folder
                ? await StorageFolder.GetFolderFromPathAsync(entry.Path)
                : await StorageFile.GetFileFromPathAsync(entry.Path);
            token.ThrowIfCancellationRequested();
            using var thumbnail = await item.GetThumbnailAsync(
                token.CanBeCanceled ? ThumbnailMode.SingleItem : ThumbnailMode.ListView, 48).AsTask(token);
            if (thumbnail == null || (!token.CanBeCanceled && thumbnail.Type != ThumbnailType.Icon)) return null;
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(thumbnail);
            return bitmap;
        }
        catch (Exception)
        {
            // Missing files, restricted access and unavailable icons use the glyph.
            return null;
        }
        finally
        {
            iconSlots.Release();
        }
    }
}
