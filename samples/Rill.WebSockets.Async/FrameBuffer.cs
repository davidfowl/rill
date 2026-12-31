using System.Buffers;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Rill.Samples;

internal static class WebSocketWire
{
    internal const int MaxMessage = 1024 * 1024; // A single frame also has to fit in MaxInputBytes.
    internal const int Window = 64 * 1024; // Queued or batched bytes in one direction.

    // Returns 0 while the request is incomplete. Sets reply once it is not.
    internal static int Upgrade(ReadOnlySpan<byte> input, out byte[]? reply, out bool open)
    {
        reply = null;
        open = false;
        var prefix = input[..Math.Min(input.Length, WebSocketHandshake.Limit)];
        int end = prefix.IndexOf("\r\n\r\n"u8);
        if (end < 0 && prefix.Length < WebSocketHandshake.Limit) return 0;
        if (WebSocketHandshake.Parse(end < 0 ? default : prefix[..(end + 2)], out var key, out _, out bool badVersion) == Endpoint.Handshake)
        {
            reply = (badVersion ? WebSocketHandshake.BadVersion : WebSocketHandshake.BadRequest).ToArray();
            return input.Length;
        }
        Span<byte> accepted = stackalloc byte[129];
        reply = accepted[..WebSocketHandshake.Write(accepted, key, default)].ToArray();
        open = true;
        return end + 4;
    }

    internal static int HeaderLength(int payload) => payload <= 125 ? 2 : payload <= ushort.MaxValue ? 4 : 10;

    // Write a server frame's header, and return the part of the frame that it takes.
    internal static ReadOnlySpan<byte> Header(Span<byte> frame, Opcode type, int payload, bool final)
    {
        int header = HeaderLength(payload);
        frame[0] = (byte)((final ? 0x80 : 0) | (byte)type);
        frame[1] = (byte)(header == 2 ? payload : header == 4 ? 126 : 127);
        if (header == 4) WriteUInt16BigEndian(frame[2..], (ushort)payload);
        if (header == 10) WriteInt64BigEndian(frame[2..], payload);
        return frame[..header];
    }
}

/// <summary>A complete message. Data is borrowed until the next receive.</summary>
internal readonly record struct WebSocketMessage(Opcode Type, ReadOnlyMemory<byte> Data)
{
    internal bool Closed => Type == default;
}

internal sealed class WebSocketClosedException() : IOException("The WebSocket is closed.");

// A rented array that grows. Release it when it is empty and there may be a wait.
internal struct FrameBuffer
{
    internal byte[]? Array;
    internal int Start, End;
    internal readonly int Length => End - Start;
    internal readonly ReadOnlySpan<byte> Data => Array.AsSpan(Start, End - Start);
    internal readonly ReadOnlyMemory<byte> Memory => Array.AsMemory(Start, End - Start);

    internal Span<byte> Append(int count)
    {
        if (Array == null || Array.Length - End < count) Grow(count);
        End += count;
        return Array.AsSpan(End - count, count);
    }

    void Grow(int count)
    {
        var bigger = ArrayPool<byte>.Shared.Rent(Math.Max(256, Math.Max(2 * Length, Length + count)));
        if (Array != null)
        {
            Data.CopyTo(bigger);
            ArrayPool<byte>.Shared.Return(Array);
        }
        Array = bigger;
        End -= Start;
        Start = 0;
    }

    // Write a server frame. The payload is unmasked on the way when it is still masked.
    internal void AppendFrame(Opcode type, ReadOnlySpan<byte> payload, uint mask = 0, bool final = true)
    {
        int header = WebSocketWire.HeaderLength(payload.Length);
        var frame = Append(header + payload.Length);
        WebSocketWire.Header(frame, type, payload.Length, final);
        if (mask == 0) payload.CopyTo(frame[header..]);
        else WebSocketFrame.Decode(payload, frame[header..], mask);
    }

    internal void AppendClose(int status)
    {
        Span<byte> payload = stackalloc byte[2];
        WriteUInt16BigEndian(payload, (ushort)status);
        AppendFrame(Opcode.Close, payload);
    }

    internal void Release()
    {
        if (Array == null) return;
        ArrayPool<byte>.Shared.Return(Array);
        this = default;
    }
}
