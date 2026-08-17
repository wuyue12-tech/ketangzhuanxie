using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace ClassroomOverlay.Core.Asr;

public sealed record VolcengineServerFrame(
    int MessageType,
    int Flags,
    int? Sequence,
    bool IsLastPackage,
    int? ErrorCode,
    string? PayloadJson);

/// <summary>
/// Encoder/decoder for the binary WebSocket framing used by Volcengine speech APIs.
/// All integer fields are big-endian.
/// </summary>
public static class VolcengineAsrProtocol
{
    private const byte VersionAndHeaderSize = 0x11;
    private const int FullClientRequest = 0x1;
    private const int AudioOnlyRequest = 0x2;
    private const int FullServerResponse = 0x9;
    private const int ServerAck = 0xB;
    private const int ServerError = 0xF;
    private const int PositiveSequence = 0x1;
    private const int NegativeWithSequence = 0x3;
    private const int Json = 0x1;
    private const int Gzip = 0x1;

    public static byte[] CreateFullClientRequest(string json, int sequence = 1)
    {
        ArgumentNullException.ThrowIfNull(json);
        var payload = Compress(Encoding.UTF8.GetBytes(json));
        return CreateFrame(FullClientRequest, PositiveSequence, Json, Gzip, sequence, payload);
    }

    public static byte[] CreateAudioRequest(ReadOnlySpan<byte> pcm, int sequence, bool isLast)
    {
        if (sequence <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence));
        }

        var payload = Compress(pcm);
        var wireSequence = isLast ? -sequence : sequence;
        var flags = isLast ? NegativeWithSequence : PositiveSequence;
        return CreateFrame(AudioOnlyRequest, flags, 0, Gzip, wireSequence, payload);
    }

    public static VolcengineServerFrame ParseServerFrame(ReadOnlySpan<byte> frame)
    {
        if (frame.Length < 4)
        {
            throw new InvalidDataException("火山引擎响应帧不足 4 字节。");
        }

        var headerSize = (frame[0] & 0x0F) * 4;
        if (headerSize < 4 || frame.Length < headerSize)
        {
            throw new InvalidDataException("火山引擎响应帧头长度无效。");
        }

        var messageType = frame[1] >> 4;
        var flags = frame[1] & 0x0F;
        var serialization = frame[2] >> 4;
        var compression = frame[2] & 0x0F;
        var offset = headerSize;
        int? sequence = null;

        if ((flags & 0x01) != 0)
        {
            sequence = ReadInt32(frame, ref offset, signed: true);
        }

        var isLast = (flags & 0x02) != 0;
        int? errorCode = null;
        int payloadSize;

        if (messageType == FullServerResponse)
        {
            payloadSize = ReadInt32(frame, ref offset, signed: false);
        }
        else if (messageType == ServerAck)
        {
            _ = ReadInt32(frame, ref offset, signed: true);
            if (frame.Length - offset < 4)
            {
                return new VolcengineServerFrame(messageType, flags, sequence, isLast, null, null);
            }

            payloadSize = ReadInt32(frame, ref offset, signed: false);
        }
        else if (messageType == ServerError)
        {
            errorCode = ReadInt32(frame, ref offset, signed: false);
            payloadSize = ReadInt32(frame, ref offset, signed: false);
        }
        else
        {
            return new VolcengineServerFrame(messageType, flags, sequence, isLast, null, null);
        }

        if (payloadSize < 0 || frame.Length - offset < payloadSize)
        {
            throw new InvalidDataException("火山引擎响应负载长度无效。");
        }

        var payload = frame.Slice(offset, payloadSize).ToArray();
        if (compression == Gzip && payload.Length > 0)
        {
            payload = Decompress(payload);
        }

        var json = serialization == Json || messageType == ServerError
            ? Encoding.UTF8.GetString(payload)
            : null;
        return new VolcengineServerFrame(messageType, flags, sequence, isLast, errorCode, json);
    }

    private static byte[] CreateFrame(
        int messageType,
        int flags,
        int serialization,
        int compression,
        int sequence,
        byte[] payload)
    {
        var frame = new byte[12 + payload.Length];
        frame[0] = VersionAndHeaderSize;
        frame[1] = (byte)((messageType << 4) | flags);
        frame[2] = (byte)((serialization << 4) | compression);
        frame[3] = 0;
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(4, 4), sequence);
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(8, 4), (uint)payload.Length);
        payload.CopyTo(frame, 12);
        return frame;
    }

    private static int ReadInt32(ReadOnlySpan<byte> data, ref int offset, bool signed)
    {
        if (data.Length - offset < 4)
        {
            throw new InvalidDataException("火山引擎响应帧字段不完整。");
        }

        var value = signed
            ? BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset, 4))
            : unchecked((int)BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4)));
        offset += 4;
        return value;
    }

    private static byte[] Compress(ReadOnlySpan<byte> data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(data);
        }

        return output.ToArray();
    }

    private static byte[] Decompress(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }
}
