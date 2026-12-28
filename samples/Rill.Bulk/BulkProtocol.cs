using System.Buffers.Text;

namespace Rill.Samples;

internal enum Phase : byte { Header, Payload, Trailer }

internal struct BulkState
{
    public Phase Phase;
    public int Remaining;
    public int LineFeeds;
    public byte[]? Reply;
}

// One RESP bulk string per request. Reply with the number of LF bytes in its payload.
internal readonly struct BulkProtocol : IProtocol<BulkState>
{
    // Sample policy. Stream up to 1 MiB and allow 30 seconds to complete
    // each request, including fragments. Only the header must fit at once.
    const int MaxPayload = 1 << 20;
    // Both $1048576\r\n and the largest possible LF count :1048576\r\n
    // need a prefix, seven digits and CRLF.
    const int MaxLineBytes = 1 + 7 + 2;
    static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    public static void OnOpen(ref ConnectionContext c, ref BulkState state) =>
        c.ScheduleAfter(Deadline, timerId: 1);

    public static void OnRead(ref ConnectionContext c, ref BulkState state, ReadOnlySpan<byte> input)
    {
        // Take one step. After Consume, Rill calls us again with any buffered suffix.
        switch (state.Phase)
        {
            case Phase.Header:
                if (input[0] != '$') { c.Abort(); return; }
                int end = input[..Math.Min(input.Length, MaxLineBytes)].IndexOf("\r\n"u8);
                if (end < 0)
                {
                    // Leave the whole short prefix buffered, including a possible trailing CR.
                    if (input.Length >= MaxLineBytes) c.Abort();
                    return;
                }
                var digits = input[1..end];
                if (digits.IsEmpty || !char.IsAsciiDigit((char)digits[0]) ||
                    !Utf8Parser.TryParse(digits, out int length, out int parsed) ||
                    parsed != digits.Length || length > MaxPayload)
                {
                    c.Abort();
                    return;
                }
                c.Consume(end + 2);
                state.Remaining = length;
                state.LineFeeds = 0;
                state.Phase = length == 0 ? Phase.Trailer : Phase.Payload;
                return;

            case Phase.Payload:
                // The payload can span thousands of callbacks and contain arbitrary CRLFs.
                int n = Math.Min(input.Length, state.Remaining);
                state.LineFeeds += input[..n].Count((byte)'\n');
                c.Consume(n);
                state.Remaining -= n;
                if (state.Remaining == 0) state.Phase = Phase.Trailer;
                return;

            case Phase.Trailer:
                if (input[0] != '\r') { c.Abort(); return; }
                if (input.Length < 2) return; // Keep the CR until we can check the LF.
                if (input[1] != '\n') { c.Abort(); return; }
                c.Consume(2);
                state.Phase = Phase.Header;
                WriteCount(ref c, ref state);
                c.ScheduleAfter(Deadline, timerId: 1);
                return;
        }
    }

    static void WriteCount(ref ConnectionContext c, ref BulkState state)
    {
        // No more OnRead calls until this write drains. Reuse the array on the next frame.
        var reply = state.Reply ??= new byte[MaxLineBytes];
        reply[0] = (byte)':';
        if (!Utf8Formatter.TryFormat(state.LineFeeds, reply.AsSpan(1), out int written))
            throw new InvalidOperationException();
        "\r\n"u8.CopyTo(reply.AsSpan(1 + written));
        c.Write(reply, 0, written + 3);
    }

    public static void OnTimer(ref ConnectionContext c, ref BulkState state, int timerId) => c.Abort();
}
