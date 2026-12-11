using Microsoft.UI.Xaml;

namespace BSCalendar.DesktopWidget;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        // Fail loudly in the log instead of vanishing: a native XAML init
        // failure (e.g. AUDIT-2 §2.1) otherwise leaves no diagnostic at all.
        UnhandledException += (_, e) =>
            Interop.AppLog.Error($"UnhandledException (handled={e.Handled})", e.Exception);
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
