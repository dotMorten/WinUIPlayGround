using Microsoft.UI.Xaml;

namespace WinUIXMas;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    public static MainWindow? Window { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Window = new MainWindow();
        Window.Activate();
    }
}
