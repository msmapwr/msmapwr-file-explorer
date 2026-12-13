using Microsoft.UI.Xaml;

namespace MFE;

public partial class GitApplication : Application
{
    private Window? window;

    public GitApplication() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var workspace = new GitWorkspace(Environment.GetCommandLineArgs().ElementAtOrDefault(1));
        window = new Window
        {
            Title = "Msmapwr Git", Content = workspace,
            SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop()
        };
        window.AppWindow.Closing += (_, e) => e.Cancel = workspace.Working;
        window.Closed += (_, _) => workspace.Shutdown();
        window.Activate();
    }
}
