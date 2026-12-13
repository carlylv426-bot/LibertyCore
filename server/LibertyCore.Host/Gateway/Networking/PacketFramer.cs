using System.Buffers;
using LibertyCore.Shared.Packets;

namespace LibertyCore.Gateway.Networking;

/// <summary>
/// Gateway wrapper over <see cref="GateFrameCodec"/> for [uint32 totalLength ^ frameLengthXorMask][uint32 wireOpcode][payload].
/// </summary>
public static class PacketFramer
{
    public const int HeaderSize = GateFrameCodec.HeaderSize;

    public static bool TryDetectFrameLengthXorMask(
        ReadOnlySequence<byte> buffer,
        int maxPayloadBytes,
        out uint detectedMask) =>
        GateFrameCodec.TryDetectFrameLengthXorMask(buffer, maxPayloadBytes, out detectedMask);

    public static bool TryReadFrame(
        ref ReadOnlySequence<byte> buffer,
        int maxPayloadBytes,
        uint frameLengthXorMask,
        out RawPacketFrame frame,
        out string? error) =>
        GateFrameCodec.TryReadFrame(ref buffer, maxPayloadBytes, frameLengthXorMask, out frame, out error);

    public static int WriteFrame(Span<byte> destination, uint wireOpcode, ReadOnlySpan<byte> payload, uint frameLengthXorMask) =>
        GateFrameCodec.WriteFrame(destination, wireOpcode, payload, frameLengthXorMask);
}
