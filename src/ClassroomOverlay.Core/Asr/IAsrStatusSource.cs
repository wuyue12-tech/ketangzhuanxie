namespace ClassroomOverlay.Core.Asr;

public enum AsrConnectionState
{
    Stopped,
    Connecting,
    Listening,
    Error,
}

public sealed class AsrStatusEventArgs : EventArgs
{
    public AsrStatusEventArgs(AsrConnectionState state, string message)
    {
        State = state;
        Message = message;
    }

    public AsrConnectionState State { get; }

    public string Message { get; }
}

/// <summary>
/// Optional diagnostics channel for adapters whose connection can change after Start returns.
/// </summary>
public interface IAsrStatusSource
{
    event EventHandler<AsrStatusEventArgs>? StatusChanged;
}
