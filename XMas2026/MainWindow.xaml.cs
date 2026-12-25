using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace WinUIXMas;

/// <summary>A window whose title bar floats over the film and matches how dark the picture is.</summary>
public sealed partial class MainWindow : Window
{
    private bool? _dark;

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");
        RootFrame.Navigate(typeof(MainPage));
    }

    public void UseDarkTitleBar(bool dark)
    {
        if (_dark == dark)
        {
            return;
        }

        _dark = dark;
        AppTitleBar.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
        var ink = dark ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 27, 42, 94);
        AppWindow.TitleBar.ButtonForegroundColor = ink;
        AppWindow.TitleBar.ButtonHoverForegroundColor = ink;
        AppWindow.TitleBar.ButtonHoverBackgroundColor = Color.FromArgb(40, ink.R, ink.G, ink.B);
        AppWindow.TitleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 140, 150, 185);
    }

    public void ToggleFullScreen()
    {
        if (!LeaveFullScreen())
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            AppTitleBar.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Returns false if the window was not full screen.</summary>
    public bool LeaveFullScreen()
    {
        if (AppWindow.Presenter.Kind != AppWindowPresenterKind.FullScreen)
        {
            return false;
        }

        AppWindow.SetPresenter(AppWindowPresenterKind.Default);
        AppTitleBar.Visibility = Visibility.Visible;
        return true;
    }
}
