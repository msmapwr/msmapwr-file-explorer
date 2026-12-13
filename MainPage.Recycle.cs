using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFE;

public sealed partial class MainPage
{
    private List<RecycleBatch.Entry> undoBatch = [];

    private void RecycleClick(object sender, RoutedEventArgs args) => RecycleSelection();
    private void UndoClick(object sender, RoutedEventArgs args) => RestoreSelection();

    private async void RecycleSelection()
    {
        if (busy || dialogOpen || !Active.CanTransfer) return;
        var items = Active.Selection();
        var directory = Active.Location;
        dialogOpen = true;
        UpdateToolbar();
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"将 {items.Length} 项移至回收站？",
                Content = directory + "\n\n" + string.Join("\n", items.Take(5).Select(x => x.Name)) +
                    (items.Length > 5 ? "\n…" : "") + "\n\n若 Windows 提示永久删除，请取消操作。",
                PrimaryButtonText = "移至回收站", CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            busy = true;
            var batch = await Task.Run(() => RecycleBatch.Delete(items));
            if (batch.Count > 0) undoBatch = batch;
            Operation.Text = batch.Count == items.Length
                ? $"已移至回收站 {batch.Count} 项。按 Ctrl+Z 还原。"
                : $"已确认回收 {batch.Count} / {items.Length} 项。未确认的项目请检查原目录和回收站。";
        }
        catch (Exception error) { Operation.Text = $"回收未完成。{error.Message}"; }
        finally
        {
            dialogOpen = false;
            if (busy) await RefreshViews();
            busy = false;
            UpdateToolbar();
        }
    }

    private async void RestoreSelection()
    {
        if (busy || dialogOpen || undoBatch.Count == 0) return;
        busy = true;
        UpdateToolbar();
        try
        {
            int count = undoBatch.Count;
            var result = new TaskCompletionSource<List<RecycleBatch.Entry>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = new Thread(() =>
            {
                try { result.SetResult(RecycleBatch.Restore(undoBatch)); }
                catch (Exception e) { result.SetException(e); }
            });
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            undoBatch = await result.Task;
            Operation.Text = $"已还原 {count - undoBatch.Count} / {count} 项。" +
                (undoBatch.Count == 0 ? "" : "请检查同名冲突、原目录和回收站，未还原项可重试。");
        }
        catch (Exception error) { Operation.Text = $"还原未完成。{error.Message}"; }
        finally
        {
            await RefreshViews();
            busy = false;
            UpdateToolbar();
        }
    }
}
