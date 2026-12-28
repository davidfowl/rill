// Only for a sender that drains a whole FIFO before the next claim.
// Reuse the normal dispatch and verification timestamps. Do not sample
// a second clock, infer causes, or subtract unrelated percentiles.
internal struct RefillTrace
{
    long first, last, previousFirst, previousLast;

    internal long Replies, Groups, BusyTicks;
    internal long BeforePrevious, DuringPrevious, Between, Sending, Verifying;

    internal void EndGroup()
    {
        if (first == 0) return; // no active slots
        BusyTicks += last - first;
        previousFirst = first;
        previousLast = last;
        first = 0;
        Groups++;
    }

    internal void Observe(long target, long dispatch, long verified, long budget)
    {
        if (first == 0) first = dispatch;
        last = verified;
        Replies++;
        if (verified - target < budget) return;
        // The first FIFO reply belongs to the first actual dispatch,
        // including groups that start with a silent connection.
        if (previousFirst - target >= budget) BeforePrevious++;
        else if (previousLast - target >= budget) DuringPrevious++;
        else if (first - target >= budget) Between++;
        else if (dispatch - target >= budget) Sending++;
        else Verifying++;
    }

    internal void Report(int lane, long count, long dispatchMiss, long late)
    {
        if (first != 0 || Replies != count || BeforePrevious + DuringPrevious + Between + Sending != dispatchMiss ||
            dispatchMiss + Verifying != late) throw new IOException("Incomplete refill accounting");
        Console.Error.WriteLine(string.Join(",", "REFILL", lane, Replies, Groups, BusyTicks,
            BeforePrevious, DuringPrevious, Between, Sending, Verifying));
    }
}
