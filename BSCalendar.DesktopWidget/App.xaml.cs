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
        // Startup registration does COM activation + file I/O: keep it off
        // the UI thread so first launch never janks (audit §6).
        _ = Interop.StartupRegistration.RegisterOnFirstRunAsync();
        _window = new MainWindow();
        _window.Activate();
    }
}
