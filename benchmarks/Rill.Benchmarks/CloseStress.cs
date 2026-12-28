using System.Diagnostics;
using Rill;
namespace Lab;

// How does the server end a WebSocket after the close handshake? Each socket
// sends an update, checks the reply, sends a close frame, reads the two-byte
// close reply and then reads once more. A clean shutdown gives end of stream.
// A reset at any point is recorded with the stage it interrupted. On Windows
// a reset discards reply bytes the client has not read yet.
internal static class CloseStress
{
    internal static void Run(int seconds)
    {
        const int Batch = 128;
        using var remote = new Remote("ws", "Balanced", "2");
        long closes = 0, clean = 0, resetAfterReply = 0, resetBeforeReply = 0, resetPartial = 0, earlier = 0, other = 0;
        var first = new List<string>();
        int index = 0;
        long batchStart = 0;
        void Note(string what)
        {
            if (first.Count < 24)
                first.Add($"{clock.Elapsed.TotalMilliseconds:F1} ms, socket {index} of batch, {Stopwatch.GetElapsedTime(batchStart).TotalMilliseconds:F1} ms into its closes: {what}");
        }
        var clock = Stopwatch.StartNew();
        Span<byte> reply = stackalloc byte[2];
        Span<byte> close = [0x88, 0x80, 1, 2, 3, 4];
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            var peers = new List<Peer>(Batch);
            try
            {
                for (int i = 0; i < Batch; i++)
                {
                    var peer = new Peer(remote.Port);
                    peers.Add(peer);
                    peer.Upgrade();
                    peer.Update(i);
                    peer.Verify();
                }
                batchStart = Stopwatch.GetTimestamp();
                for (int i = 0; i < Batch; i++)
                {
                    var peer = peers[i];
                    index = i;
                    closes++;
                    try
                    {
                        peer.Update(1);
                        peer.Verify();
                        peer.Send(close);
                    }
                    catch (Exception ex)
                    {
                        earlier++;
                        Note($"before close frame: {ex.Message}");
                        continue;
                    }
                    int got = 0, error = 0;
                    while (got < 2)
                    {
                        int n = Native.Read(peer.Fd, reply[got..]);
                        if (n > 0) { got += n; continue; }
                        error = n == 0 ? -1 : Native.Error;
                        break;
                    }
                    if (got < 2)
                    {
                        if (error == -1) { other++; Note($"end of stream after {got} reply bytes"); }
                        else if (got == 0) { resetBeforeReply++; Note($"error {error} before any reply byte"); }
                        else { resetPartial++; Note($"error {error} after {got} reply byte"); }
                        continue;
                    }
                    if (reply[0] != 0x88 || reply[1] != 0) { other++; Note("wrong close reply"); continue; }
                    int tail = Native.Read(peer.Fd, reply);
                    if (tail == 0) clean++;
                    else if (tail < 0) { resetAfterReply++; Note($"error {Native.Error} after the full reply"); }
                    else { other++; Note("data after close reply"); }
                }
            }
            finally { foreach (var peer in peers) peer.Dispose(); }
        }
        var stats = remote.Sample().Stats;
        Console.WriteLine("seconds,closes,clean_eof,reset_after_reply,reset_before_reply,reset_mid_reply,failed_before_close,other,server_faults,server_active");
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:F1},{closes},{clean},{resetAfterReply},{resetBeforeReply},{resetPartial},{earlier},{other},{stats.Faults},{stats.Active}");
        foreach (string line in first) Console.Error.WriteLine("CLOSE," + line);
    }
}
