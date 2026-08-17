using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ClassroomOverlay.App.Interop;
using ClassroomOverlay.Core.Asr;
using ClassroomOverlay.Core.Transcription;

namespace ClassroomOverlay.App;

public partial class OverlayWindow : Window
{
    private readonly TranscriptionSession _session;
    private HotkeyManager? _hotkeys;
    private bool _pinned;
    private bool _showOriginal;

    public OverlayWindow(IAsrAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        InitializeComponent();
        Topmost = true;
        ShowActivated = false;

        _session = new TranscriptionSession(adapter);
        _session.StableTextChanged += (_, _) => Dispatcher.Invoke(UpdateText);
        _session.PendingTextChanged += (_, _) => Dispatcher.Invoke(UpdateText);

        AdapterText.Text = _session.Metadata.Describe();
        UpdateText();

        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        ApplyNoActivateStyle(handle);

        _hotkeys = new HotkeyManager(handle);
        _hotkeys.Register(ToggleOverlay, NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_O);
        _hotkeys.Register(() => _session.Start(), NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_S);
        _hotkeys.Register(() => _session.Stop(), NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_X);

        HwndSource.FromHwnd(handle)?.AddHook(WndProc);
    }

    private static void ApplyNoActivateStyle(IntPtr handle)
    {
        var exStyle = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_hotkeys?.TryHandle(msg, wParam) == true)
        {
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void ToggleOverlay()
    {
        if (Visibility == Visibility.Visible)
        {
            Hide();
        }
        else
        {
            Show();
        }
    }

    private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && !_pinned)
        {
            DragMove();
        }
    }

    private void OnStartClick(object sender, RoutedEventArgs e)
    {
        _session.Start();
    }

    private void OnStopClick(object sender, RoutedEventArgs e)
    {
        _session.Stop();
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        _session.Clear();
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        var text = _showOriginal ? _session.StableOriginalText : _session.StableText;
        if (!string.IsNullOrEmpty(text))
        {
            Clipboard.SetText(text);
        }
    }

    private void OnPinClick(object sender, RoutedEventArgs e)
    {
        _pinned = !_pinned;
        PinButton.Content = _pinned ? "已固定" : "固定";
    }

    private void OnOriginalClick(object sender, RoutedEventArgs e)
    {
        _showOriginal = !_showOriginal;
        OriginalButton.Content = _showOriginal ? "整理" : "原文";
        UpdateText();
    }

    private void UpdateText()
    {
        StableTextBox.Text = _showOriginal ? _session.StableOriginalText : _session.StableText;
        PendingTextBox.Text = string.IsNullOrEmpty(_session.PendingText)
            ? "（尚未稳定的临时尾句）"
            : _session.PendingText;
        StatusText.Text = _session.IsRunning ? "识别中" : "已停止";
    }

    protected override void OnClosed(EventArgs e)
    {
        _hotkeys?.Dispose();
        _session.Dispose();
        base.OnClosed(e);
    }
}
