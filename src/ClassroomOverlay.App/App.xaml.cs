using System.Windows;

namespace ClassroomOverlay.App;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\ClassroomOverlay.App.SingleInstance";
    private const string WakeEventName = @"Local\ClassroomOverlay.App.Wake";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _wakeEvent;
    private RegisteredWaitHandle? _wakeRegistration;
    private OverlayWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            WakeExistingInstance();
            Shutdown();
            return;
        }

        _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WakeEventName);
        _wakeRegistration = ThreadPool.RegisterWaitForSingleObject(
            _wakeEvent,
            (_, _) => Dispatcher.BeginInvoke((Action)ShowWindow),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        var adapter = AdapterFactory.Create(e.Args);
        _window = new OverlayWindow(adapter);

        var startHidden = e.Args.Any(arg => string.Equals(arg, "--start-hidden", StringComparison.Ordinal));
        if (startHidden)
        {
            _window.Opacity = 0;
        }

        _window.Show();
        if (startHidden)
        {
            _window.Hide();
            _window.Opacity = 1;
        }
    }

    private static void WakeExistingInstance()
    {
        try
        {
            using var wakeEvent = EventWaitHandle.OpenExisting(WakeEventName);
            wakeEvent.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The first instance is still starting. A second launch can be tried immediately.
        }
    }

    private void ShowWindow()
    {
        if (_window is null)
        {
            return;
        }

        if (_window.Visibility != Visibility.Visible)
        {
            _window.Show();
        }

        _window.Topmost = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _wakeRegistration?.Unregister(null);
        _wakeEvent?.Dispose();

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }

            _singleInstanceMutex.Dispose();
        }

        base.OnExit(e);
    }
}
