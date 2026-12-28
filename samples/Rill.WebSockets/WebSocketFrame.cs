using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.Arm;
using System.Text.Unicode;
using MaskBlock = System.Runtime.CompilerServices.InlineArray4<System.Numerics.Vector<uint>>;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Rill.Samples;

internal enum Opcode : byte { Continue, Text, Binary, Close = 8, Ping, Pong }

internal readonly record struct WebSocketFrame(Opcode Code, bool Final, bool Compressed, int Length, uint Mask, int Header)
{
    // Echo policy. Cap both cumulative frame payload and decompressed bytes
    // per message, across fragments. Exceeding either closes with 1009.
    internal const int MaxMessage = 16 * 1024 * 1024;

    // RFC 6455 §§5.2 and 5.5. Lengths 126 and 127 introduce extended
    // lengths. Control frames must use the short form.
    internal const int MaxShortPayload = 125;
    // Positive results are close codes. Zero with Header == 0 needs more input.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Read(ReadOnlySpan<byte> input, bool deflate, out WebSocketFrame frame)
    {
        // A final uncompressed data frame, ping or pong with a short masked
        // length has a complete six-byte header. Fragment state is checked
        // independently by the message handler, including on this path.
        if (input.Length >= 6 && input[1] is >= 128 and <= (128 + MaxShortPayload) && input[0] is 0x81 or 0x82 or 0x89 or 0x8a)
        {
            frame = new((Opcode)(input[0] & 15), true, false, input[1] - 128, ReadUInt32LittleEndian(input[2..]), 6);
            return 0;
        }
        return ReadHeader(input, deflate, out frame);
    }

    static int ReadHeader(ReadOnlySpan<byte> input, bool deflate, out WebSocketFrame frame)
    {
        frame = default;
        if (input.Length < 2) return 0;
        bool final = (input[0] & 128) != 0;
        bool compressed = (input[0] & 64) != 0;
        var code = (Opcode)(input[0] & 15);
        int length = input[1] & 127;
        if ((input[0] & 0x30) != 0 || (input[1] & 128) == 0 ||
            (compressed && (!deflate || code is not (Opcode.Text or Opcode.Binary))) ||
            code is > Opcode.Binary and < Opcode.Close or > Opcode.Pong ||
            (code >= Opcode.Close && (!final || length > MaxShortPayload)) ||
            (code == Opcode.Close && length == 1)) return 1002;
        int maskAt = 2;
        if (length == 126)
        {
            if (input.Length < 4) return 0;
            length = ReadUInt16BigEndian(input[2..]);
            if (length < 126) return 1002;
            maskAt = 4;
        }
        else if (length == 127)
        {
            if (input.Length < 10) return 0;
            long wide = ReadInt64BigEndian(input[2..]);
            if (wide < 65536) return 1002;
            if (wide > MaxMessage) return 1009;
            length = (int)wide;
            maskAt = 10;
        }
        if (input.Length < maskAt + 4) return 0;
        frame = new(code, final, compressed, length, ReadUInt32LittleEndian(input[maskAt..]), maskAt + 4);
        return 0;
    }

    // Rill supports little-endian targets. Rotate by the consumed bytes
    // before decoding the next piece of the same masked frame.
    internal static void Decode(ReadOnlySpan<byte> source, Span<byte> target, uint mask)
    {
        target = target[..source.Length];
        int i = 0;
        if (Vector.IsHardwareAccelerated && source.Length >= Vector<byte>.Count)
        {
            var key = new Vector<uint>(mask);
            // Arm64 has 128-bit lanes. Give the CPU four independent loads
            // and XORs per branch. Each block ends on a mask boundary.
            if (AdvSimd.IsSupported && source.Length >= 4 * Vector<byte>.Count)
            {
                var blocks = MemoryMarshal.Cast<byte, MaskBlock>(source);
                var masked = MemoryMarshal.Cast<byte, MaskBlock>(target);
                for (int j = 0; j < blocks.Length; j++)
                {
                    ref readonly var input = ref blocks[j];
                    ref var result = ref masked[j];
                    result[0] = input[0] ^ key;
                    result[1] = input[1] ^ key;
                    result[2] = input[2] ^ key;
                    result[3] = input[3] ^ key;
                }
                int consumed = blocks.Length * (4 * Vector<byte>.Count);
                if (consumed == source.Length) return;
                source = source[consumed..];
                target = target[consumed..];
            }
            var src = MemoryMarshal.Cast<byte, Vector<uint>>(source);
            var dst = MemoryMarshal.Cast<byte, Vector<uint>>(target);
            for (int j = 0; j < src.Length; j++) dst[j] = src[j] ^ key;
            i = src.Length * Vector<byte>.Count;
        }
        if (i == source.Length) return;
        var words = MemoryMarshal.Cast<byte, uint>(source);
        var output = MemoryMarshal.Cast<byte, uint>(target);
        for (int j = i >>> 2; j < words.Length; j++) output[j] = words[j] ^ mask;
        i = words.Length * 4;
        for (; i < source.Length; i++) target[i] = (byte)(source[i] ^ (mask >> (8 * (i & 3))));
    }
}

// Allocated only for the echo route. Preserve the frame mask, message type
// and partial UTF-8 scalar across arbitrary receive and continuation cuts.
internal sealed class EchoStream(bool deflate) : IDisposable
{
    // Keep an unmasked output frame in a 16 KiB pool bucket, including
    // the two-byte header and the two-byte extended length.
    internal const int Chunk = 16 * 1024 - 4;
    internal int Remaining;
    internal uint Mask;
    internal bool Final;
    internal Opcode Outgoing;
    internal readonly bool Deflate = deflate;
    internal bool Compressed;
    DeflateStream? decoder;
    Opcode message;
    int total, decoded;
    byte needed, low, high;

    internal int Begin(in WebSocketFrame frame)
    {
        if ((frame.Code == Opcode.Continue) != (message != Opcode.Continue)) return 1002;
        if (frame.Length > WebSocketFrame.MaxMessage - total) return 1009;
        if (frame.Code != Opcode.Continue)
        {
            message = frame.Code;
            Compressed = frame.Compressed;
        }
        Outgoing = frame.Code;
        total += frame.Length;
        Final = frame.Final;
        Remaining = frame.Length;
        Mask = frame.Mask;
        return 0;
    }

    internal int CheckPayload(ReadOnlySpan<byte> data)
    {
        if (data.Length > WebSocketFrame.MaxMessage - decoded) return 1009;
        decoded += data.Length;
        return message == Opcode.Text && !Validate(data) ? 1007 : 0;
    }

    public void Dispose() => decoder?.Dispose();

    internal int Advance(ReadOnlySpan<byte> data, bool last)
    {
        int error = Compressed
            ? WebSocketDeflate.Check(decoder ??= WebSocketDeflate.Open(), data, this, last)
            : CheckPayload(data);
        if (error != 0) return error;
        if (last && needed != 0) return 1007;
        Remaining -= data.Length;
        Mask = BitOperations.RotateRight(Mask, (data.Length & 3) * 8);
        Outgoing = Opcode.Continue;
        if (last)
        {
            message = Opcode.Continue;
            total = decoded = 0;
        }
        return 0;
    }

    bool Continue(byte b)
    {
        if (b < low || b > high) return false;
        needed--;
        low = 0x80;
        high = 0xbf;
        return true;
    }

    // Only the first continuation byte has special bounds. Reject overlong
    // sequences, surrogate scalars and values above U+10FFFF immediately.
    bool Validate(ReadOnlySpan<byte> data)
    {
        // Finish a split scalar before validating a whole span. Keep the
        // last non-ASCII scalar (possibly partial) for the incremental path.
        if (data.Length >= 16)
        {
            while (needed != 0)
            {
                if (!Continue(data[0])) return false;
                data = data[1..];
            }
            if (data[^1] < 0x80) return Utf8.IsValid(data);
            int end = data.Length - 1;
            while (end > data.Length - 4 && (data[end] & 0xc0) == 0x80) end--;
            if (!Utf8.IsValid(data[..end])) return false;
            data = data[end..];
        }
        foreach (byte b in data)
        {
            if (needed != 0)
            {
                if (!Continue(b)) return false;
                continue;
            }
            if (b < 0x80) continue;
            if (b < 0xc2 || b > 0xf4) return false;
            needed = b < 0xe0 ? (byte)1 : b < 0xf0 ? (byte)2 : (byte)3;
            low = b == 0xe0 ? (byte)0xa0 : b == 0xf0 ? (byte)0x90 : (byte)0x80;
            high = b == 0xed ? (byte)0x9f : b == 0xf4 ? (byte)0x8f : (byte)0xbf;
        }
        return true;
    }
}
