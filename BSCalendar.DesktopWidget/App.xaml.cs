using Microsoft.UI.Xaml;

namespace BSCalendar.DesktopWidget;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Interop.StartupRegistration.RegisterOnFirstRun();
        _window = new MainWindow();
        _window.Activate();
    }
}
