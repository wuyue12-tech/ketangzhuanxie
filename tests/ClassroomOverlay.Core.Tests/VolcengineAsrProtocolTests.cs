using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using ClassroomOverlay.Core.Asr;

namespace ClassroomOverlay.Core.Tests;

public sealed class VolcengineAsrProtocolTests
{
    [Fact]
    public void Full_client_request_uses_sequence_json_and_gzip()
    {
        var frame = VolcengineAsrProtocol.CreateFullClientRequest("{\"request\":{}}", sequence: 1);

        Assert.Equal(0x11, frame[0]);
        Assert.Equal(0x11, frame[1]);
        Assert.Equal(0x11, frame[2]);
        Assert.Equal(1, BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(4, 4)));
        Assert.Equal(frame.Length - 12, BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(8, 4)));
        Assert.Equal("{\"request\":{}}", Decompress(frame.AsSpan(12).ToArray()));
    }

    [Fact]
    public void Last_audio_request_uses_negative_sequence()
    {
        var frame = VolcengineAsrProtocol.CreateAudioRequest([1, 2, 3, 4], sequence: 7, isLast: true);

        Assert.Equal(0x23, frame[1]);
        Assert.Equal(0x01, frame[2]);
        Assert.Equal(-7, BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(4, 4)));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, DecompressBytes(frame.AsSpan(12).ToArray()));
    }

    [Fact]
    public void Parses_gzipped_full_server_response()
    {
        const string json = "{\"result\":{\"text\":\"地球自转\"}}";
        var payload = Compress(Encoding.UTF8.GetBytes(json));
        var frame = new byte[12 + payload.Length];
        frame[0] = 0x11;
        frame[1] = 0x91;
        frame[2] = 0x11;
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(4, 4), 42);
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(8, 4), payload.Length);
        payload.CopyTo(frame, 12);

        var parsed = VolcengineAsrProtocol.ParseServerFrame(frame);

        Assert.Equal(0x9, parsed.MessageType);
        Assert.Equal(42, parsed.Sequence);
        Assert.Equal(json, parsed.PayloadJson);
    }

    private static string Decompress(byte[] data) => Encoding.UTF8.GetString(DecompressBytes(data));

    private static byte[] DecompressBytes(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static byte[] Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(data);
        }

        return output.ToArray();
    }
}
