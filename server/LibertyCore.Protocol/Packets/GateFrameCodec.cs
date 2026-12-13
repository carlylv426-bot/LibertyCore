using System.Buffers;
using System.Buffers.Binary;

namespace LibertyCore.Shared.Packets;

/// <summary>
/// Shared zero-allocation TCP packet framer for both Gate (port 10000) and World (port 11000/11003).
/// Verified layout: [uint32 totalLength ^ frameLengthXorMask][uint32 wireOpcode][payload] (little-endian).
/// Supports build 1.494.12.11121 (<c>0xB06C4DC2</c>) and 1.493.12.11086 (<c>0xB06C4A01</c>) via per-session auto-detection.
/// </summary>
public static class GateFrameCodec
{
    public const int HeaderSize = sizeof(uint) * 2;

    /// <summary>
    /// Auto-detects the active client build's frame-length XOR mask from the first 8 header bytes.
    /// </summary>
    public static bool TryDetectFrameLengthXorMask(
        ReadOnlySequence<byte> buffer,
        int maxPayloadBytes,
        out uint detectedMask)
    {
        detectedMask = GateOpcodes.FrameLengthXorMask;
        if (buffer.Length < HeaderSize)
        {
            return false;
        }

        uint maskedTotalLength;
        uint opcode;
        if (buffer.FirstSpan.Length >= HeaderSize)
        {
            ReadHeader(buffer.FirstSpan, out maskedTotalLength, out opcode);
        }
        else
        {
            Span<byte> headerBuffer = stackalloc byte[HeaderSize];
            buffer.Slice(0, HeaderSize).CopyTo(headerBuffer);
            ReadHeader(headerBuffer, out maskedTotalLength, out opcode);
        }

        foreach (uint candidate in GateOpcodes.KnownFrameLengthXorMasks)
        {
            uint len = maskedTotalLength ^ candidate;
            if (len >= HeaderSize && len - HeaderSize <= (uint)maxPayloadBytes && len <= buffer.Length)
            {
                detectedMask = candidate;
                return true;
            }
        }

        // Fallback for future client patch mask rotations when the first Gate frame is an 8-byte WorldListRequest (0x1234F65D)
        if (opcode == GateOpcodes.WorldListRequestC2S && buffer.Length >= HeaderSize)
        {
            uint inferred = maskedTotalLength ^ (uint)HeaderSize;
            if ((inferred & 0xFFFF0000u) == 0xB06C0000u)
            {
                detectedMask = inferred;
                return true;
            }
        }

        return false;
    }

    public static bool TryReadFrame(
        ref ReadOnlySequence<byte> buffer,
        int maxPayloadBytes,
        out RawPacketFrame frame,
        out string? error) =>
        TryReadFrame(ref buffer, maxPayloadBytes, GateOpcodes.FrameLengthXorMask, out frame, out error);

    public static bool TryReadFrame(
        ref ReadOnlySequence<byte> buffer,
        int maxPayloadBytes,
        uint frameLengthXorMask,
        out RawPacketFrame frame,
        out string? error)
    {
        frame = default;
        error = null;

        if (buffer.Length < HeaderSize)
        {
            return false;
        }

        uint maskedTotalLength;
        uint opcode;

        if (buffer.FirstSpan.Length >= HeaderSize)
        {
            ReadHeader(buffer.FirstSpan, out maskedTotalLength, out opcode);
        }
        else
        {
            Span<byte> headerBuffer = stackalloc byte[HeaderSize];
            buffer.Slice(0, HeaderSize).CopyTo(headerBuffer);
            ReadHeader(headerBuffer, out maskedTotalLength, out opcode);
        }

        uint totalFrameLength = maskedTotalLength ^ frameLengthXorMask;
        if (totalFrameLength < HeaderSize)
        {
            error = $"Decoded frame length {totalFrameLength} (raw 0x{maskedTotalLength:X8}, mask 0x{frameLengthXorMask:X8}) is smaller than header size {HeaderSize}.";
            return false;
        }

        uint payloadLength = totalFrameLength - HeaderSize;
        if (payloadLength > (uint)maxPayloadBytes)
        {
            error = $"Payload length {payloadLength} (raw 0x{maskedTotalLength:X8}, mask 0x{frameLengthXorMask:X8}) exceeds maximum allowed {maxPayloadBytes} bytes.";
            return false;
        }

        if (buffer.Length < totalFrameLength)
        {
            return false;
        }

        byte[] payload = payloadLength == 0 ? Array.Empty<byte>() : new byte[payloadLength];
        if (payloadLength > 0)
        {
            buffer.Slice(HeaderSize, payloadLength).CopyTo(payload);
        }

        buffer = buffer.Slice(totalFrameLength);
        frame = new RawPacketFrame(opcode, payload);
        return true;
    }

    public static int WriteFrame(Span<byte> destination, uint wireOpcode, ReadOnlySpan<byte> payload) =>
        WriteFrame(destination, wireOpcode, payload, GateOpcodes.FrameLengthXorMask);

    public static int WriteFrame(Span<byte> destination, uint wireOpcode, ReadOnlySpan<byte> payload, uint frameLengthXorMask)
    {
        int totalFrameLength = HeaderSize + payload.Length;
        uint maskedTotalLength = (uint)totalFrameLength ^ frameLengthXorMask;

        BinaryPrimitives.WriteUInt32LittleEndian(destination, maskedTotalLength);
        BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(sizeof(uint)), wireOpcode);
        if (!payload.IsEmpty)
        {
            payload.CopyTo(destination.Slice(HeaderSize));
        }

        return totalFrameLength;
    }

    private static void ReadHeader(ReadOnlySpan<byte> headerSpan, out uint maskedTotalLength, out uint opcode)
    {
        maskedTotalLength = BinaryPrimitives.ReadUInt32LittleEndian(headerSpan);
        opcode = BinaryPrimitives.ReadUInt32LittleEndian(headerSpan.Slice(sizeof(uint)));
    }
}
