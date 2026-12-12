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

    private static async void UpdateIcon(Image image)
    {
        image.Source = null;
        if (image.Parent is not Grid parent) return;
        var fallback = (FontIcon)parent.Children[0];
        fallback.Visibility = Visibility.Visible;
        if (image.DataContext is not FileEntry entry) return;

        string extension = System.IO.Path.GetExtension(entry.Name);
        if (extension.Length == 0 && !entry.Folder) return;
        string key = extension.ToLowerInvariant() is ".exe" or ".lnk" or ".ico" ? entry.Path : extension;
        if (entry.Folder) key = "<folder>";
        if (!icons.TryGetValue(key, out var pending))
        {
            if (icons.Count >= 128) icons.Remove(icons.Keys.First());
            icons[key] = pending = ReadIcon(entry);
        }
        var bitmap = await pending;
        if (bitmap == null || !ReferenceEquals(image.DataContext, entry)) return;
        image.Source = bitmap;
        fallback.Visibility = Visibility.Collapsed;
    }

    private static async Task<BitmapImage?> ReadIcon(FileEntry entry)
    {
        await iconSlots.WaitAsync();
        try
        {
            IStorageItemProperties item = entry.Folder
                ? await StorageFolder.GetFolderFromPathAsync(entry.Path)
                : await StorageFile.GetFileFromPathAsync(entry.Path);
            using var thumbnail = await item.GetThumbnailAsync(ThumbnailMode.ListView, 32);
            if (thumbnail?.Type != ThumbnailType.Icon) return null;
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
