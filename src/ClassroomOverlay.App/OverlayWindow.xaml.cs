using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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
        OpacitySlider.Value = 90;
        OpacitySlider.ValueChanged += OnOpacityValueChanged;
        ApplySurfaceOpacity();

        _session = new TranscriptionSession(adapter);
        _session.StableTextChanged += (_, _) => Dispatcher.Invoke(UpdateText);
        _session.PendingTextChanged += (_, _) => Dispatcher.Invoke(UpdateText);
        _session.StatusChanged += (_, _) => Dispatcher.Invoke(UpdateText);

        HeaderBar.ToolTip = _session.Metadata.Describe();
        UpdateText();

        SourceInitialized += OnSourceInitialized;
        SizeChanged += (_, _) => ApplyWindowShape();
        DpiChanged += (_, _) => ApplyWindowShape();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        ApplyNoActivateStyle(handle);
        ApplySurfaceOpacity();
        ApplyWindowShape();

        _hotkeys = new HotkeyManager(handle);
        _hotkeys.Register(ToggleOverlay, NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_O);
        _hotkeys.Register(StartSession, NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_S);
        _hotkeys.Register(StopSession, NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_X);

        HwndSource.FromHwnd(handle)?.AddHook(WndProc);
    }

    private static void ApplyNoActivateStyle(IntPtr handle)
    {
        var exStyle = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));
    }

    private void ApplyWindowShape()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var width = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        var radius = (int)Math.Ceiling(22 * Math.Max(dpi.DpiScaleX, dpi.DpiScaleY));
        WindowAccent.ApplyRoundedCorners(handle, width, height, radius);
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
        StartSession();
    }

    private void OnStopClick(object sender, RoutedEventArgs e)
    {
        StopSession();
    }

    private void StartSession()
    {
        try
        {
            _session.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "课堂转写配置", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        UpdateText();
    }

    private void StopSession()
    {
        _session.Stop();
        UpdateText();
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
        PinButton.Content = _pinned ? "允许拖动" : "锁定位置";
    }

    private void OnOriginalClick(object sender, RoutedEventArgs e)
    {
        _showOriginal = !_showOriginal;
        OriginalButton.Content = _showOriginal ? "查看整理稿" : "查看原文";
        UpdateText();
    }

    private void OnOpacityToggleClick(object sender, RoutedEventArgs e)
    {
        OpacityPanel.Visibility = OpacityPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void OnApiSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_session.IsRunning)
        {
            MessageBox.Show(
                this,
                "请先停止转写，再修改 API 配置。",
                "API 设置",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var settings = new ApiSettingsWindow
        {
            Owner = this,
            Topmost = true,
        };
        if (settings.ShowDialog() == true)
        {
            StatusText.Text = "API 已配置";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
        }
    }

    private void OnOpacityValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        ApplySurfaceOpacity();
    }

    private void ApplySurfaceOpacity()
    {
        var percentage = Math.Clamp(OpacitySlider.Value, 55, 95);
        var surfaceAlpha = (byte)Math.Round(percentage / 100 * byte.MaxValue);
        WindowSurface.Background = new SolidColorBrush(Color.FromArgb(surfaceAlpha, 0xF8, 0xFA, 0xFC));
        OpacityValueText.Text = $"{percentage:0}%";
        OpacityButton.Content = $"透明度 {percentage:0}%";

        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            var acrylicAlpha = (byte)Math.Clamp(Math.Round(surfaceAlpha * 0.78), 72, 210);
            WindowAccent.TryApplyAcrylic(handle, acrylicAlpha);
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void UpdateText()
    {
        var stableText = _showOriginal ? _session.StableOriginalText : _session.StableText;
        StableTextBox.Text = stableText;
        EmptyStateText.Visibility = string.IsNullOrWhiteSpace(stableText)
            ? Visibility.Visible
            : Visibility.Collapsed;

        var hasPendingText = !string.IsNullOrWhiteSpace(_session.PendingText);
        PendingTextBox.Text = hasPendingText ? _session.PendingText : string.Empty;
        PendingPanel.Visibility = hasPendingText ? Visibility.Visible : Visibility.Collapsed;

        StatusText.Text = _session.ConnectionState == AsrConnectionState.Stopped
            ? (_session.IsRunning ? "识别中" : "已停止")
            : _session.StatusMessage;
        StatusDot.Fill = _session.ConnectionState switch
        {
            AsrConnectionState.Listening => new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)),
            AsrConnectionState.Connecting => new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
            AsrConnectionState.Error => new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)),
            _ => new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
        };
        StartButton.Visibility = _session.IsRunning ? Visibility.Collapsed : Visibility.Visible;
        StopButton.Visibility = _session.IsRunning ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void OnClosed(EventArgs e)
    {
        _hotkeys?.Dispose();
        _session.Dispose();
        base.OnClosed(e);
    }
}
