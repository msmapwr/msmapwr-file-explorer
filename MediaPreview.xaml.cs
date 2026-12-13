using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.System;

namespace MFE;

public sealed partial class MediaPreview : ContentDialog
{
    private readonly FileEntry[] rows;
    private int index;
    private int previousIndex, nextIndex;
    private CancellationTokenSource? loading;
    private MediaPlayer? player;
    private MediaSource? source;
    internal int SelectedIndex => index;

    internal MediaPreview(FileEntry[] entries, int selected)
    {
        InitializeComponent();
        rows = entries;
        index = selected;
    }

    private int Find(int direction)
    {
        for (int i = index + direction; i >= 0 && i < rows.Length; i += direction)
            if (rows[i].IsMedia) return i;
        return -1;
    }

    private void PreviousClick(object sender, RoutedEventArgs e) => ShowItem(previousIndex);
    private void NextClick(object sender, RoutedEventArgs e) => ShowItem(nextIndex);
    private void StartPreview(ContentDialog sender, ContentDialogOpenedEventArgs args) => ShowItem(index);
    private void StopPreview(ContentDialog sender, ContentDialogClosedEventArgs args) => Release();

    private void PreviewKey(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Space:
            case VirtualKey.Escape:
                Hide();
                break;
            case VirtualKey.Left: ShowItem(previousIndex); break;
            case VirtualKey.Right: ShowItem(nextIndex); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Release()
    {
        loading?.Cancel();
        loading = null;
        Picture.Source = null;
        if (player != null)
        {
            player.Pause();
            Video.SetMediaPlayer(null);
            player.Dispose();
            player = null;
        }
        source?.Dispose();
        source = null;
        Video.Visibility = Visibility.Collapsed;
    }

    private async void ShowItem(int next)
    {
        if (next < 0) return;
        Release();
        index = next;
        var entry = rows[next];
        FileName.Text = entry.Name;
        previousIndex = Find(-1);
        nextIndex = Find(1);
        Previous.IsEnabled = previousIndex >= 0;
        Next.IsEnabled = nextIndex >= 0;
        Message.Text = "正在加载…";
        using var request = new CancellationTokenSource();
        loading = request;
        var token = request.Token;
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(entry.Path).AsTask(token);
            token.ThrowIfCancellationRequested();
            if (entry.IsVideo)
            {
                var queue = DispatcherQueue;
                var current = player = new MediaPlayer();
                current.MediaFailed += (_, _) => queue.TryEnqueue(() =>
                {
                    if (player != current) return;
                    Release();
                    Message.Text = "无法播放视频，请检查文件或解码器。";
                });
                Video.SetMediaPlayer(current);
                Video.Visibility = Visibility.Visible;
                source = MediaSource.CreateFromStorageFile(file);
                current.Source = source;
                current.Play();
            }
            else
            {
                using var stream = await file.OpenReadAsync().AsTask(token);
                var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
                var image = new BitmapImage();
                if (decoder.PixelWidth >= decoder.PixelHeight)
                    image.DecodePixelWidth = (int)Math.Min(1024u, decoder.PixelWidth);
                else image.DecodePixelHeight = (int)Math.Min(768u, decoder.PixelHeight);
                stream.Seek(0);
                await image.SetSourceAsync(stream).AsTask(token);
                token.ThrowIfCancellationRequested();
                Picture.Source = image;
            }
            Message.Text = "";
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            Release();
            Message.Text = "无法预览，请检查文件格式和访问权限。";
        }
        finally { if (loading == request) loading = null; }
    }
}
