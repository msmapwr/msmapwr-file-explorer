using System.IO;
using Microsoft.UI.Xaml;

namespace MFE;

public sealed partial class BrowserPane
{
    private FileSystemWatcher? watcher;
    private readonly DispatcherTimer changes = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private int dirty;
    internal Func<bool>? DeferUpdates { get; set; }

    private void SetupWatch()
    {
        Unloaded += (_, _) => StopWatching();
        Loaded += (_, _) => Watch(Location);
        changes.Tick += async (_, _) =>
        {
            if (read != null || filtering != null || scrolling != null || Visibility != Visibility.Visible ||
                DeferUpdates?.Invoke() == true || Address.Visibility == Visibility.Visible) return;
            if (Interlocked.Exchange(ref dirty, 0) != 0 && Location is string path)
                await Navigate(path, position, automatic: true);
            else changes.Stop();
        };
    }

    private void StopWatching()
    {
        changes.Stop();
        watcher?.Dispose();
        watcher = null;
        Interlocked.Exchange(ref dirty, 0);
    }

    private void Watch(string? path)
    {
        if (watcher?.Path == path) return;
        StopWatching();
        if (path is null or Computer) return;
        try
        {
            var queue = DispatcherQueue;
            var current = watcher = new FileSystemWatcher(path);
            void Notify()
            {
                if (Interlocked.Exchange(ref dirty, 1) == 0)
                    queue.TryEnqueue(() => { if (watcher != null) changes.Start(); });
            }
            current.Created += (_, _) => Notify();
            current.Deleted += (_, _) => Notify();
            current.Renamed += (_, _) => Notify();
            current.Changed += (_, _) => Notify();
            current.Error += (_, _) => Notify();
            current.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            StopWatching();
            Status.Text += " · 自动刷新不可用，请按 F5";
        }
    }
}
