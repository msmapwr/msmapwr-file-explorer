using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MFE;

public sealed record SearchHit(string Path, string Name, bool Folder)
{
    public override string ToString() => Name;
}

public sealed partial class SearchDialog : ContentDialog
{
    private const int Limit = 250_000;
    private readonly List<SearchHit> index = [];
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private CancellationTokenSource? filtering;
    private int lastCount = -1;
    private volatile bool done;
    private bool finalUpdate;
    private string note = "";
    public string? SelectedPath { get; private set; }
    public string? Destination { get; private set; }

    public SearchDialog(string location)
    {
        InitializeComponent();
        Scope.Text = location;
        timer.Tick += (_, _) => UpdateResults();
        Opened += (_, _) =>
        {
            Query.Focus(FocusState.Programmatic);
            timer.Start();
            _ = Task.Run(() => Scan(location));
        };
    }

    private void Scan(string location)
    {
        try
        {
            var roots = location == BrowserPane.Computer
                ? DriveOverview.Read().Select(drive => drive.Root)
                : new[] { location };
            var pending = new Queue<string>(roots);
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            while (pending.TryDequeue(out var path))
            {
                if (lifetime.IsCancellationRequested) return;
                try
                {
                    foreach (var info in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
                    {
                        if (lifetime.IsCancellationRequested) return;
                        bool folder = info is DirectoryInfo;
                        lock (index)
                        {
                            index.Add(new(info.FullName, info.Name, folder));
                            if (index.Count >= Limit)
                            {
                                note = "已达索引上限，请缩小搜索目录";
                                return;
                            }
                        }
                        if (folder) pending.Enqueue(info.FullName);
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    note = "部分目录无法读取";
                }
            }
        }
        catch (Exception error) { note = error.Message; }
        finally { done = true; }
    }

    private void QueryChanged(object sender, TextChangedEventArgs args) => UpdateResults(force: true);

    private async void UpdateResults(bool force = false)
    {
        if (lifetime.IsCancellationRequested || Results == null) return;
        bool finished = done;
        int count;
        lock (index) count = index.Count;
        if (!force && (filtering != null || count == lastCount && finished == finalUpdate)) return;
        lastCount = count;
        finalUpdate = finished;
        if (finished) timer.Stop();
        filtering?.Cancel();
        using var request = new CancellationTokenSource();
        filtering = request;
        var token = request.Token;
        var query = new NameQuery(Query.Text);
        var selected = Results.SelectedItem;
        if (force)
        {
            Results.ItemsSource = null;
            Count.Text = "正在匹配…";
        }
        try
        {
            if (force) await Task.Delay(120, token);
            var matches = await Task.Run(() =>
            {
                List<SearchHit> hits = [];
                if (query.Empty) return hits;
                for (int i = 0; i < count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    SearchHit item;
                    lock (index) item = index[i];
                    if (!query.Matches(item.Name, item.Folder)) continue;
                    hits.Add(item);
                    if (hits.Count == 201) break;
                }
                return hits;
            }, token);
            if (token.IsCancellationRequested) return;
            var status = finished ? $"已索引 {count:N0} 项  {note}" : $"正在索引 {count:N0} 项";
            Count.Text = query.Empty ? status :
                $"{status} · {(matches.Count > 200 ? "显示前 200 项" : $"{matches.Count} 个匹配")}";
            if (matches.Count > 200) matches.RemoveAt(200);
            if (Results.ItemsSource is List<SearchHit> previous && previous.SequenceEqual(matches)) return;
            Results.ItemsSource = matches;
            if (!force && selected is SearchHit hit && matches.Contains(hit)) Results.SelectedItem = hit;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally { if (filtering == request) filtering = null; }
    }

    private void StopSearch(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        timer.Stop();
        lifetime.Cancel();
        filtering?.Cancel();
    }

    private void ResultChanged(object sender, SelectionChangedEventArgs args) => Locate.IsEnabled = Results.SelectedItem != null;
    private void LocateClick(object sender, RoutedEventArgs args) => NavigateToResult();
    private void OpenResult(object sender, DoubleTappedRoutedEventArgs args) => NavigateToResult();

    private void ResultKey(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key == VirtualKey.Enter) NavigateToResult();
    }

    private void NavigateToResult()
    {
        if (Results.SelectedItem is not SearchHit hit) return;
        SelectedPath = hit.Folder ? null : hit.Path;
        Destination = hit.Folder ? hit.Path : Path.GetDirectoryName(hit.Path);
        Hide();
    }
}
