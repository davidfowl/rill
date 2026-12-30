namespace Rill.Samples;

internal static partial class ProtocolDriver
{
    internal static readonly bool Timed = Environment.GetEnvironmentVariable("RILL_API") is "timed" or "inline-timed" or "async-timed" or "floor-timed" or "floor-task" or "floor-source";
    static readonly TimeSpan Idle = int.TryParse(Environment.GetEnvironmentVariable("RILL_IDLE_MS"), out int ms) && ms > 0
        ? TimeSpan.FromMilliseconds(ms) : TimeSpan.FromMinutes(5);
}
