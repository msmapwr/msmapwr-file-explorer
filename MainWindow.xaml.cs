using Microsoft.UI.Xaml;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MFE;

/// <summary>
/// The application window. This hosts a Frame that displays pages. Add your
/// UI and logic to MainPage.xaml / MainPage.xaml.cs instead of here so you
/// can use Page features such as navigation events and the Loaded lifecycle.
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");

        // Navigate the root frame to the main page on startup.
        RootFrame.Navigate(typeof(MainPage));
        ((MainPage)RootFrame.Content).ApplyWindowTheme = theme =>
        {
            WindowRoot.RequestedTheme = theme;
            ThemeBackground.Visibility = theme == ElementTheme.Default ? Visibility.Collapsed : Visibility.Visible;
            AppWindow.TitleBar.ButtonForegroundColor = theme switch
            {
                ElementTheme.Dark => Microsoft.UI.Colors.White,
                ElementTheme.Light => Microsoft.UI.Colors.Black,
                _ => null
            };
        };
        ((MainPage)RootFrame.Content).LaunchGit = path =>
        {
            if (GitHost.Content != null) return;
            var git = new GitWorkspace(path, WindowRoot.RequestedTheme, true);
            git.ReturnRequested += () =>
            {
                git.Shutdown();
                GitHost.Content = null;
                GitHost.Visibility = Visibility.Collapsed;
                RootFrame.IsEnabled = true;
                RootFrame.Visibility = Visibility.Visible;
                RootFrame.Focus(FocusState.Programmatic);
            };
            RootFrame.IsEnabled = false;
            RootFrame.Visibility = Visibility.Collapsed;
            GitHost.Content = git;
            GitHost.Visibility = Visibility.Visible;
        };
        Closed += (_, _) => (GitHost.Content as GitWorkspace)?.Shutdown();
        AppWindow.Closing += (_, args) =>
        {
            if (GitHost.Content is GitWorkspace { Working: true }) args.Cancel = true;
            if (RootFrame.Content is MainPage page && page.ProtectTransferOnClose()) args.Cancel = true;
        };
    }
}
