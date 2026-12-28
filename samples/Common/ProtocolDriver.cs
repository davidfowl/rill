using System.Runtime.InteropServices;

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
        if (!frame.Output.IsEmpty)
        {
            // The sample parsers borrow arrays, including HTTP slices with
            // nonzero offsets. Skip the generic MemoryManager type test on
            // every reply. The general Write overload still retains managers.
            if (MemoryMarshal.TryGetArray(frame.Output, out var range))
                c.Write(range.Array!, range.Offset, range.Count);
            else c.Write(frame.Output);
        }
        if (frame.Close) c.Close();
        else if (Timed) Reset(ref c);
    }
}
