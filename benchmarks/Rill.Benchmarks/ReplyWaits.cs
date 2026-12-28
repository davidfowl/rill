#if RILL_REPLY_WAITS
using Lab;

// Diagnostic build only. Count voluntary switches inside a verified
// 18-byte read. A short read can span several sleeps. A switch elsewhere
// in the sender (pacing, sending) does not enter these counters.
internal struct ReplyWaits
{
    long replies, groups, switchedGroups, firstSwitched, switched, voluntary, involuntary;
    bool seenSwitch;

    internal void Verify(Peer peer, bool first)
    {
        if (first)
        {
            groups++;
            seenSwitch = false;
        }
        var before = ThreadSwitches.Read();
        peer.Verify();
        var after = ThreadSwitches.Read();
        replies++;
        involuntary += after.Involuntary - before.Involuntary;
        if (after.Voluntary == before.Voluntary) return;
        voluntary += after.Voluntary - before.Voluntary;
        switched++;
        if (first) firstSwitched++;
        if (!seenSwitch) switchedGroups++;
        seenSwitch = true;
    }

    internal readonly void Report(int lane, long verified)
    {
        if (replies != verified || voluntary < switched || involuntary < 0)
            throw new IOException("Invalid per-reply switch accounting");
        Console.Error.WriteLine(string.Join(",", "REPLIES", lane, replies, groups, switchedGroups,
            firstSwitched, switched, voluntary, involuntary));
    }
}
#endif
