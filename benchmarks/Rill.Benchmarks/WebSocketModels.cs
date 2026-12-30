using System.Buffers;
using System.Diagnostics;
using Rill;
using Rill.Async;
using Rill.Samples;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Lab;

// The same WebSocket echo with the layers stacked in different orders. Each stack has its
// own read loop, buffers and scheduling, tuned for that order. They share only the leaf
// functions below and in the sample: read a header, unmask, write a frame, upgrade.
// See docs/websocket-models.md.
internal static class WebSocketModels
{
    internal const int MaxMessage = 1024 * 1024; // A single frame also has to fit in MaxInputBytes.
    internal const int Window = 64 * 1024; // Queued or batched bytes in one direction.

    internal static readonly string[] Names =
        ["ws-callback", "ws-over-async", "ws-over-async-helper", "ws-over-async-pool", "async-over-ws", "async-over-ws-pool", "async-over-ws-direct"];

    internal static IServerControl Start(string model, Options options) => model switch
    {
        "ws-callback" => new Server<CallbackEcho, CallbackEchoState>(options),
        "ws-over-async" => OverAsync(options, StreamWebSocket.Echo),
        "ws-over-async-helper" => OverAsync(options, StreamWebSocket.HelperEcho),
        "ws-over-async-pool" => OverAsync(options, StreamWebSocket.PoolEcho),
        "async-over-ws" => AsyncOver(options, Dispatch.Worker),
        "async-over-ws-pool" => AsyncOver(options, Dispatch.Pool),
        "async-over-ws-direct" => AsyncOver(options, Dispatch.PoolDirect),
        _ => throw new ArgumentException("Unknown WebSocket model")
    };

    static Server<AsyncProtocol, AsyncState> OverAsync(Options options, Func<AsyncConnection, Task> handler) =>
        new(options, () => AsyncState.Create(handler, options.MaxResponseBytes));
    static Server<MessageProtocol, MessageState> AsyncOver(Options options, Dispatch dispatch) =>
        new(options, () => new(new(MessageWebSocket.Echo, dispatch)));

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
}

// Work the application does for each message. RILL_WS_SPIN burns that many microseconds.
// RILL_WS_STALL blocks the thread for 5 ms on every Nth message, like a slow lock or file.
internal static class AppWork
{
    static readonly long spin = Setting("RILL_WS_SPIN") * Stopwatch.Frequency / 1_000_000;
    static readonly int stall = Setting("RILL_WS_STALL");
    static int messages;
    static int Setting(string name) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : 0;

    internal static void Run()
    {
        if (spin != 0)
        {
            long end = Stopwatch.GetTimestamp() + spin;
            while (Stopwatch.GetTimestamp() < end) { }
        }
        if (stall != 0 && Interlocked.Increment(ref messages) % stall == 0) Thread.Sleep(5);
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
    internal void AppendFrame(Opcode type, ReadOnlySpan<byte> payload, uint mask = 0)
    {
        int header = payload.Length <= 125 ? 2 : payload.Length <= ushort.MaxValue ? 4 : 10;
        var frame = Append(header + payload.Length);
        frame[0] = (byte)(0x80 | (byte)type);
        frame[1] = (byte)(header == 2 ? payload.Length : header == 4 ? 126 : 127);
        if (header == 4) WriteUInt16BigEndian(frame[2..], (ushort)payload.Length);
        if (header == 10) WriteInt64BigEndian(frame[2..], payload.Length);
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
