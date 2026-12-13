using Microsoft.UI.Xaml;

namespace MFE;

public partial class GitApplication : Application
{
    private GitWindow? window;

    public GitApplication() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new GitWindow(Environment.GetCommandLineArgs().ElementAtOrDefault(1));
        window.Activate();
    }
}
