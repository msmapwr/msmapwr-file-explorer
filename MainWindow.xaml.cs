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
        AppWindow.Closing += (_, args) =>
        {
            if (RootFrame.Content is MainPage page && page.ProtectTransferOnClose()) args.Cancel = true;
        };
    }
}
