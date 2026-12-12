using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MFE;

public sealed partial class MainPage : Page
{
    private bool rightFocused;
    private bool busy;

    public MainPage() => InitializeComponent();

    internal bool ProtectTransferOnClose()
    {
        if (busy) Operation.Text = "传输正在进行。请等待完成，或在 Windows 传输窗口中取消后关闭。";
        return busy;
    }

    private void Start(object sender, RoutedEventArgs args)
    {
        Loaded -= Start;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        LeftPane.Initialize("左栏", home);
        RightPane.Initialize("右栏", Path.GetPathRoot(home)!);
        LeftPane.Transfer += Transfer;
        RightPane.Transfer += Transfer;
    }

    private void LeftFocus(object sender, RoutedEventArgs e) => rightFocused = false;
    private void RightFocus(object sender, RoutedEventArgs e) => rightFocused = true;
    private void SwitchPane(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs e)
    {
        (rightFocused ? LeftPane : RightPane).FocusAddress();
        e.Handled = true;
    }

    private async void Transfer(BrowserPane source, bool move)
    {
        var other = source == LeftPane ? RightPane : LeftPane;
        var selected = source.Selection();
        if (busy || !source.AddressConfirmed || selected.Length == 0) return;
        if (!other.AddressConfirmed || other.Location is not string destination)
        {
            Operation.Text = "请在对栏确认地址并等待目录加载完成。";
            return;
        }
        if (selected.Any(item => StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(item.Path), destination) ||
            (item.Folder && (StringComparer.OrdinalIgnoreCase.Equals(item.Path, destination) ||
            destination.StartsWith(item.Path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))))
        {
            Operation.Text = "请选择其他目标目录，文件夹不能传到自身或子目录。";
            return;
        }

        busy = true;
        LeftPane.SetBusy(true);
        RightPane.SetBusy(true);
        var verb = move ? "移动" : "复制";
        Operation.Text = $"正在{verb} {selected.Length} 项到 {destination}…";
        try
        {
            var completed = await ShellTransfer.Run(selected.Select(x => x.Path).ToArray(), destination, move);
            Operation.Text = completed ? $"{verb}操作已结束。" : $"{verb}已取消或部分项目已跳过。";
        }
        catch (Exception error) { Operation.Text = $"{verb}未完成。{error.Message}"; }
        finally
        {
            await Task.WhenAll(LeftPane.Refresh(), RightPane.Refresh());
            busy = false;
            LeftPane.SetBusy(false);
            RightPane.SetBusy(false);
        }
    }
}
