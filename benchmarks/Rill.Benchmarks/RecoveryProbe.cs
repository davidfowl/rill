// Only the RILL_RECOVERY client calls this code. Work in nanoseconds
// relative to the original arrival clock, never relative to observed lag.
internal struct RecoveryProbe
{
    const long Period = 250_000_000, Start = Period / 2;
    const long Pause = 2_000_000, Sample = 20_000_000;
    long inside, prior, priorLate, following, followingLate, followingDispatch;

    // A whole group already waits for its last member. If the group
    // straddles the end of a pause its release needs no adjustment.
    internal static long Release(long due)
    {
        long offset = due % Period - Start;
        return offset is >= 0 and < Pause ? due + (Pause - offset) : due;
    }

    internal void Observe(long target, long dispatch, long verified, long budget, bool gated)
    {
        long offset = target % Period - Start;
        if (offset is >= 0 and < Pause)
        {
            if (gated && dispatch < Release(target)) throw new IOException("Early dispatch inside a pause");
            inside++;
        }
        else if (offset is >= -Sample and < 0)
        {
            prior++;
            if (verified - target >= budget) priorLate++;
        }
        else if (offset is >= Pause and < Pause + Sample)
        {
            following++;
            if (verified - target >= budget) followingLate++;
            if (dispatch - target >= budget) followingDispatch++;
        }
    }

    internal readonly void Report(int lane) =>
        Console.Error.WriteLine($"RECOVERY,{lane},{inside},{prior},{priorLate},{following},{followingLate},{followingDispatch}");
}
