using System.Runtime.InteropServices;
using Rill;

static partial class PollerStudy
{
    // Scheduler signal only. The port has no socket I/O in flight. A data
    // transport needs distinct completion keys and stable operation lifetimes.
    sealed class WakePort : Poller
    {
        [DllImport("kernel32", SetLastError = true)]
        static extern nint CreateIoCompletionPort(nint file, nint port, nuint key, uint concurrency);
        [DllImport("kernel32", SetLastError = true)]
        static extern int PostQueuedCompletionStatus(nint port, uint bytes, nuint key, nint overlapped);
        [DllImport("kernel32", SetLastError = true)]
        static extern int GetQueuedCompletionStatus(nint port, out uint bytes, out nuint key, out nint overlapped, uint timeout);
        [DllImport("kernel32", SetLastError = true)]
        static extern int CloseHandle(nint port);

        readonly nint port = CreateIoCompletionPort(-1, 0, 0, 1);
        internal int Received;

        internal WakePort() => Check(port != 0);
        internal override void Arm(nint fd, bool write, bool first, long key)
        {
            Check(first && !write && key > 0);
            Check(CreateIoCompletionPort(fd, port, (nuint)key, 1) == port);
        }

        internal override void Wake() => Check(PostQueuedCompletionStatus(port, 0, 0, 0) != 0);

        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch)
        {
            if (GetQueuedCompletionStatus(port, out uint bytes, out nuint key, out nint op, (uint)Ms(timeoutUs)) != 0)
            {
                Check(key == 0 && op == 0 && bytes == 0);
                Received++;
            }
            else Check(op == 0 && Marshal.GetLastPInvokeError() == 258); // WAIT_TIMEOUT
            return 0;
        }

        public override void Dispose() => Check(CloseHandle(port) != 0);
    }

    static void ComparePort(Pairs pairs, int run)
    {
        using var port = new WakePort();
        for (int i = 0; i < pairs.Servers.Count; i++) port.Arm(pairs.Servers[i], false, true, Key(i));
        Wake(port, pairs, run, false);
        Check(port.Received == Samples + Warm);
    }
}
