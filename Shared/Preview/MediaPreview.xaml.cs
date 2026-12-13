using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;
using Windows.System;

namespace MFE;

public sealed partial class MediaPreview : Window
{
    private readonly FileEntry[] rows;
    private int index;
    private int previousIndex, nextIndex;
    private CancellationTokenSource? loading;
    private MediaPlayer? player;
    private MediaSource? source;
    private PdfDocument? pdf;
    private uint page;
    private PreviewDocument? document;
    private bool dirty, saving, confirming, closed;
    internal int SelectedIndex => index;

    internal static FileEntry Entry(string path) => new(path, Path.GetFileName(path), false, 0, default);

    internal static async Task PickAsync(FrameworkElement owner)
    {
        var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(owner.XamlRoot.ContentIslandEnvironment.AppWindowId);
        picker.FileTypeFilter.Add("*");
        var files = await picker.PickMultipleFilesAsync();
        if (files == null || files.Count == 0 || !owner.IsLoaded) return;
        new MediaPreview(files.Select(file => Entry(file.Path)).ToArray(), 0, owner.ActualTheme).Activate();
    }

    internal MediaPreview(FileEntry[] entries, int selected, ElementTheme theme)
    {
        InitializeComponent();
        rows = entries;
        index = selected;
        Root.RequestedTheme = theme;
        CanvasView.SizeChanged += (_, args) =>
        {
            Picture.Width = args.NewSize.Width;
            Picture.Height = args.NewSize.Height;
        };
        AppWindow.Resize(new Windows.Graphics.SizeInt32(960, 680));
        Root.Loaded += StartPreview;
        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = saving || dirty || confirming;
            if (dirty && !saving && !confirming) ConfirmClose();
        };
        Closed += (_, _) => { closed = true; Release(); };
    }

    private async void ConfirmClose()
    {
        confirming = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Root.XamlRoot, Title = "放弃未保存的更改？", Content = rows[index].Name,
                PrimaryButtonText = "放弃修改", CloseButtonText = "继续编辑", DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                dirty = false;
                Close();
            }
        }
        finally { confirming = false; }
    }

    private void StartPreview(object sender, RoutedEventArgs e)
    {
        Root.Loaded -= StartPreview;
        ShowItem(index);
    }

    private int Find(int direction)
    {
        if (!rows[index].IsMedia && !rows[index].IsAudio) return -1;
        for (int i = index + direction; i >= 0 && i < rows.Length; i += direction)
            if (rows[index].IsAudio ? rows[i].IsAudio : rows[i].IsMedia) return i;
        return -1;
    }

    private void PreviousClick(object sender, RoutedEventArgs e) => Move(-1);
    private void NextClick(object sender, RoutedEventArgs e) => Move(1);

    private void Move(int direction)
    {
        if (pdf == null) ShowItem(direction < 0 ? previousIndex : nextIndex);
        else if (loading == null && page + direction >= 0 && page + direction < pdf.PageCount)
            ShowItem(index, (uint)(page + direction), pdf);
    }

    private void ZoomIn(object sender, RoutedEventArgs e) => Zoom(1.4f);
    private void ZoomOut(object sender, RoutedEventArgs e) => Zoom(1 / 1.4f);
    private void Zoom(float factor) => CanvasView.ChangeView(null, null, Math.Clamp(CanvasView.ZoomFactor * factor, 1, 8));
    private void Fit(object sender, RoutedEventArgs e) => CanvasView.ChangeView(0, 0, 1, true);

    private async void OpenExternal(object sender, RoutedEventArgs e)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(rows[index].Path);
            if (!closed && !await Launcher.LaunchFileAsync(file, new LauncherOptions { DisplayApplicationPicker = true }))
                Message.Text = "未打开文件。";
        }
        catch (Exception ex) { if (!closed) Message.Text = ex.Message; }
    }

    private void PreviewKey(object sender, KeyRoutedEventArgs e)
    {
        if (confirming) return;
        if (e.Key == VirtualKey.Escape) { e.Handled = true; if (!saving) { if (dirty) ConfirmClose(); else Close(); } return; }
        if (document != null)
        {
            if (e.Key == VirtualKey.S && Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
            {
                e.Handled = true;
                SaveClick(sender, e);
            }
            return;
        }
        switch (e.Key)
        {
            case VirtualKey.Space:
                if (player == null) Close();
                else if (player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing) player.Pause();
                else player.Play();
                break;
            case VirtualKey.Left: Move(-1); break;
            case VirtualKey.Right: Move(1); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Edited(object sender, TextChangedEventArgs e)
    {
        if (document is not { Editable: true }) return;
        dirty = PreviewDocument.Normalize(Editor.Text) != document.Text;
        Save.IsEnabled = dirty && !saving;
        Title = (dirty ? "* " : "") + rows[index].Name;
    }

    private async void SaveClick(object sender, RoutedEventArgs e)
    {
        if (!dirty || saving || confirming || document is not { Editable: true } doc) return;
        saving = Editor.IsReadOnly = true;
        Save.IsEnabled = false;
        try
        {
            string text = PreviewDocument.Normalize(Editor.Text);
            await Task.Run(() => doc.Save(rows[index].Path, text));
            dirty = false;
            Title = rows[index].Name;
            Message.Text = $"已保存 · {doc.Description}";
        }
        catch (Exception ex) { Message.Text = "保存失败 · " + ex.Message; }
        finally { saving = Editor.IsReadOnly = false; Save.IsEnabled = dirty; }
    }

    private void Release()
    {
        loading?.Cancel();
        loading = null;
        Picture.Source = null;
        pdf = null;
        if (player != null)
        {
            player.Pause();
            Video.SetMediaPlayer(null);
            player.Dispose();
            player = null;
        }
        source?.Dispose();
        source = null;
        CanvasView.Visibility = ZoomTools.Visibility = Video.Visibility = Song.Visibility = Visibility.Collapsed;
    }

    private async Task ShowBitmap(IRandomAccessStream stream, CancellationToken token)
    {
        var image = new BitmapImage();
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        if (decoder.PixelWidth >= decoder.PixelHeight) image.DecodePixelWidth = (int)Math.Min(4096u, decoder.PixelWidth);
        else image.DecodePixelHeight = (int)Math.Min(4096u, decoder.PixelHeight);
        stream.Seek(0);
        await image.SetSourceAsync(stream).AsTask(token);
        token.ThrowIfCancellationRequested();
        Picture.Source = image;
        CanvasView.Visibility = ZoomTools.Visibility = Visibility.Visible;
        CanvasView.ChangeView(0, 0, 1, true);
    }

    private async void ShowItem(int next, uint number = 0, PdfDocument? existing = null)
    {
        if (next < 0 || document != null || closed) return;
        Release();
        index = next;
        var entry = rows[next];
        Title = FileName.Text = entry.Name;
        ToolTipService.SetToolTip(FileName, entry.Path);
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
            if (entry.IsVideo || entry.IsAudio)
            {
                var queue = DispatcherQueue;
                var current = player = new MediaPlayer();
                current.MediaFailed += (_, _) => queue.TryEnqueue(() =>
                {
                    if (player != current) return;
                    Release();
                    Message.Text = "无法播放，请检查文件或系统解码器。";
                });
                Video.SetMediaPlayer(current);
                Video.Visibility = Visibility.Visible;
                if (entry.IsAudio)
                {
                    Track.Text = Path.GetFileNameWithoutExtension(entry.Name);
                    Song.Visibility = Visibility.Visible;
                }
                source = MediaSource.CreateFromStorageFile(file);
                current.Source = source;
                current.Play();
                Message.Text = "空格播放或暂停 · 左右键切换媒体";
            }
            else if (entry.IsMedia)
            {
                using var stream = await file.OpenReadAsync().AsTask(token);
                await ShowBitmap(stream, token);
                if (!token.IsCancellationRequested) Message.Text = "左右键切换媒体 · Ctrl + 滚轮缩放";
            }
            else if (file.FileType.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                var book = existing ?? await PdfDocument.LoadFromFileAsync(file).AsTask(token);
                using var sheet = book.GetPage(number);
                using var stream = new InMemoryRandomAccessStream();
                var options = new PdfPageRenderOptions();
                if (sheet.Size.Width > sheet.Size.Height) options.DestinationWidth = 2400;
                else options.DestinationHeight = 2400;
                await sheet.RenderToStreamAsync(stream, options).AsTask(token);
                stream.Seek(0);
                await ShowBitmap(stream, token);
                token.ThrowIfCancellationRequested();
                pdf = book;
                page = number;
                Previous.IsEnabled = number > 0;
                Next.IsEnabled = number + 1 < book.PageCount;
                Message.Text = $"第 {number + 1} / {book.PageCount} 页 · 左右键翻页";
            }
            else
            {
                var doc = await Task.Run(() => PreviewDocument.Read(entry.Path, token), token);
                token.ThrowIfCancellationRequested();
                if (doc != null)
                {
                    Editor.Text = doc.Text;
                    if (doc.Editable && PreviewDocument.Normalize(Editor.Text) != doc.Text)
                        throw new IOException("编辑器无法完整保留该文件的文本。");
                    Editor.IsReadOnly = !doc.Editable;
                    Editor.Visibility = Visibility.Visible;
                    document = doc;
                    Save.Visibility = doc.Editable ? Visibility.Visible : Visibility.Collapsed;
                    Save.IsEnabled = false;
                    Message.Text = doc.Description;
                    Editor.Focus(FocusState.Programmatic);
                    Editor.Select(0, 0);
                    return;
                }
                var properties = await file.GetBasicPropertiesAsync().AsTask(token);
                token.ThrowIfCancellationRequested();
                Message.Text = $"{file.DisplayType} · {properties.Size:N0} B · 不支持直接预览或文本超过 1 MiB，请选择打开方式。";
                using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 512).AsTask(token);
                if (thumbnail != null) await ShowBitmap(thumbnail, token);
            }
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Release();
            Message.Text = "无法预览 · " + ex.Message;
        }
        finally { if (loading == request) loading = null; }
    }
}
