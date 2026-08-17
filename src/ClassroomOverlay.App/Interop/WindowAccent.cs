using System.Runtime.InteropServices;

namespace ClassroomOverlay.App.Interop;

/// <summary>
/// Best-effort Windows 10/11 acrylic (frosted glass) backdrop. If the API is not
/// available the call fails silently and the window falls back to its translucent
/// XAML background, so the overlay still renders.
/// </summary>
internal static class WindowAccent
{
    private const int WcaAccentPolicy = 19;
    private const int AccentEnableAcrylicBlurBehind = 4;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    public static bool TryApplyAcrylic(IntPtr hwnd, byte tintOpacity = 0xCC)
    {
        try
        {
            var accent = new AccentPolicy
            {
                AccentState = AccentEnableAcrylicBlurBehind,
                AccentFlags = 0,
                GradientColor = unchecked((int)(((uint)tintOpacity << 24) | 0x00FCFAF8)),
                AnimationId = 0,
            };

            var size = Marshal.SizeOf<AccentPolicy>();
            var pointer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, pointer, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute = WcaAccentPolicy,
                    Data = pointer,
                    SizeOfData = size,
                };

                return SetWindowCompositionAttribute(hwnd, ref data) != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Uses the Windows 11 DWM corner preference when available. On Windows 10,
    /// clips the HWND itself so the acrylic backdrop cannot leak into square
    /// pixels outside the visual corner radius.
    /// </summary>
    public static void ApplyRoundedCorners(IntPtr hwnd, int width, int height, int radius)
    {
        if (hwnd == IntPtr.Zero || width <= 0 || height <= 0 || radius <= 0)
        {
            return;
        }

        if (TryUseDwmRoundedCorners(hwnd))
        {
            return;
        }

        var diameter = radius * 2;
        var region = NativeMethods.CreateRoundRectRgn(0, 0, width + 1, height + 1, diameter, diameter);
        if (region == IntPtr.Zero)
        {
            return;
        }

        // SetWindowRgn owns the region after a successful call.
        if (NativeMethods.SetWindowRgn(hwnd, region, true) == 0)
        {
            NativeMethods.DeleteObject(region);
        }
    }

    private static bool TryUseDwmRoundedCorners(IntPtr hwnd)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            return false;
        }

        try
        {
            var preference = DwmwcpRound;
            return NativeMethods.DwmSetWindowAttribute(
                hwnd,
                DwmwaWindowCornerPreference,
                ref preference,
                Marshal.SizeOf<int>()) == 0;
        }
        catch
        {
            return false;
        }
    }
}
