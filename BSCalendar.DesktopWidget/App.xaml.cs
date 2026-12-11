using System.Threading;
using Microsoft.UI.Xaml;

namespace BSCalendar.DesktopWidget;

public partial class App : Application
{
    private Window? _window;
    private readonly Mutex? _singleInstanceMutex; // rooted for process lifetime

    public App()
    {
        // One instance only (packaged or unpackaged): a duplicate activates
        // the running widget and exits before doing any window/XAML work.
        _singleInstanceMutex = Interop.SingleInstance.TryAcquire();
        if (_singleInstanceMutex is null)
        {
            Interop.AppLog.Info("Another BSCalendar instance is already running; exiting duplicate.");
            Interop.SingleInstance.ActivateExistingInstance();
            System.Environment.Exit(0);
        }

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
