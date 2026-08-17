using System.Runtime.InteropServices;

namespace ClassroomOverlay.App.Interop;

internal sealed class HotkeyManager : IDisposable
{
    private readonly IntPtr _handle;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 1;
    private bool _disposed;

    public HotkeyManager(IntPtr handle)
    {
        _handle = handle;
    }

    public void Register(Action action, uint modifiers, uint virtualKey)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var id = _nextId++;
        if (!NativeMethods.RegisterHotKey(_handle, id, modifiers | NativeMethods.MOD_NOREPEAT, virtualKey))
        {
            throw new InvalidOperationException(
                $"Failed to register hotkey id={id}; Win32 error={Marshal.GetLastWin32Error()}.");
        }

        _actions[id] = action;
    }

    public bool TryHandle(int message, IntPtr wParam)
    {
        if (message != NativeMethods.WM_HOTKEY)
        {
            return false;
        }

        if (_actions.TryGetValue(wParam.ToInt32(), out var action))
        {
            action();
            return true;
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var id in _actions.Keys)
        {
            NativeMethods.UnregisterHotKey(_handle, id);
        }

        _actions.Clear();
    }
}
