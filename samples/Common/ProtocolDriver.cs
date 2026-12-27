namespace Rill.Samples;

internal static partial class ProtocolDriver
{
    internal static void Reset(ref ConnectionContext c) => c.ScheduleAfter(Idle, 1);

    internal static void Apply(ref ConnectionContext c, Reply frame)
    {
        if (frame.Consumed == 0)
        {
            if (frame.Close) c.Abort();
            return;
        }
        c.Consume(frame.Consumed);
        if (!frame.Output.IsEmpty) c.Write(frame.Output);
        if (frame.Close) c.Close();
        else if (Timed) Reset(ref c);
    }
}
