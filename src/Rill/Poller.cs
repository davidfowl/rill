using System.Runtime.InteropServices;
using static Rill.Native;
namespace Rill;

// Lab controls. Keep the production choice tied to connection ownership.
internal enum EpollMode { Level, OneShot, Edge }

// The 64-bit cookie holds a generation and slot index. Zero is the listener,
// negative one is reserved for cross-thread wakeups.
internal abstract class Poller : IDisposable
{
    // Native record sizes, independent of the configured number of events.
    // Linux packs epoll_event on x64 and pads before the cookie on arm64.
    // The largest supported record is Darwin's 64-bit struct kevent.
    internal const int PackedEventBytes = 12, PaddedEventBytes = 16, MaxEventBytes = 32;
    internal static bool PackedEpoll => RuntimeInformation.ProcessArchitecture == Architecture.X64;

    internal abstract void Arm(nint fd, bool write, bool first = false, long key = 0);
    // Each wait loop owns a native event buffer for its entire lifetime.
    // The decoded cookies stay separate so wake records and padding never
    // reach the scheduler. Backends with their own storage need no scratch.
    internal virtual int ScratchBytes(int capacity) => 0;
    internal abstract int Wait(Span<long> output, int timeoutUs, Span<byte> scratch);
    internal abstract void Wake();
    internal virtual void Disarm(nint fd, bool write) => throw new NotSupportedException();
    // Integer-millisecond pollers must round up. Truncating a short
    // positive wait to zero would busy-poll until the timer expires.
    const int UsPerMs = 1_000, NsPerUs = 1_000;
    protected static int Ms(int microseconds) => (microseconds + (UsPerMs - 1)) / UsPerMs;
    internal virtual bool Persistent => false;
    internal virtual bool Edge => false;
    public abstract void Dispose();
    internal static Poller Create(EpollMode mode = EpollMode.OneShot, bool preciseTimers = true) => OperatingSystem.IsWindows() ? new WindowsPoll() :
        OperatingSystem.IsMacOS() ? new Kqueue() : new Epoll(mode, preciseTimers);

    static int Count(int n) => n < 0 && Error == PosixInterrupted ? 0 : Check(n);

    [DllImport("libc", SetLastError = true)] static extern int eventfd(uint init, int flags);
    [DllImport("libc", SetLastError = true)] static extern int eventfd_write(int fd, ulong value);
    [DllImport("libc", SetLastError = true)] static extern int eventfd_read(int fd, out ulong value);
    protected static int NewWake() => Check(eventfd(0, 0x80800)); // NONBLOCK | CLOEXEC
    protected static void Signal(int fd, bool write)
    {
        int n;
        do { n = write ? eventfd_write(fd, 1) : eventfd_read(fd, out _); } while (n < 0 && Error == PosixInterrupted);
        if (n < 0 && !Again(Error)) Check(n);
    }

#if RILL_POLL_PAIR
    internal static Poller Trial(EpollMode mode, bool precise, bool shortReads) =>
        new Epoll(mode, precise) { ShortReads = shortReads };
#endif

    [StructLayout(LayoutKind.Sequential)]
    struct Timespec { public long Seconds, Nanoseconds; }

    sealed class Epoll : Poller
    {
        [DllImport("libc", SetLastError = true)] static extern int epoll_create1(int flags);
        [DllImport("libc", SetLastError = true)] static extern int epoll_ctl(int ep, int op, int fd, ref byte value);
        [DllImport("libc", EntryPoint = "epoll_ctl", SetLastError = true)]
        static extern int DeleteInterest(int ep, int op, int fd, nint unused);
        [DllImport("libc", SetLastError = true)] static extern int epoll_wait(int ep, ref byte batch, int size, int timeout);
        [DllImport("libc", SetLastError = true)] static extern int epoll_pwait2(int ep, ref byte batch, int size, in Timespec timeout, nint sigmask);
        bool highResolution;
        int pendingWake;
        // Linux sys/epoll.h control operations and readiness bits.
        const int CloseOnExec = 0x80000, Add = 1, Delete = 2, Modify = 3;
        const uint Readable = 1, Writable = 4;
        readonly int ep = Check(epoll_create1(CloseOnExec));
        readonly int stride = PackedEpoll ? PackedEventBytes : PaddedEventBytes;
        readonly int signal = -1;
        internal override bool Persistent { get; }

        internal override bool Edge { get; }
#if RILL_POLL_PAIR
        internal bool ShortReads { get; init; }
        const uint ReadHangup = 0x2000, Priority = 2, ErrorOrHangup = 8 | 16;
#endif
        internal Epoll(EpollMode mode, bool preciseTimers)
        {
            Persistent = mode != EpollMode.OneShot;
            Edge = mode == EpollMode.Edge;
            highResolution = preciseTimers;
            try
            {
                signal = NewWake();
                Arm(signal, false, true, -1);
            }
            catch { Dispose(); throw; }
        }
        internal override void Wake()
        {
            if (Interlocked.Exchange(ref pendingWake, 1) == 0)
            {
                try { Signal(signal, true); }
                catch { Volatile.Write(ref pendingWake, 0); throw; }
            }
        }
        internal override void Arm(nint fd, bool write, bool first, long key)
        {
            Span<byte> e = stackalloc byte[PaddedEventBytes];
            e.Clear();
            const uint oneShot = 1u << 30, edge = 1u << 31;
            // eventfd is always level-triggered. EPOLLOUT is requested only after backpressure.
            uint flags = key == -1 ? 0 : Edge ? edge : Persistent ? 0 : oneShot;
#if RILL_POLL_PAIR
            if (ShortReads && key != -1 && !write) flags |= ReadHangup | Priority;
#endif
            flags |= write ? Writable : Readable;
            MemoryMarshal.Write(e, in flags);
            MemoryMarshal.Write(e[(stride - sizeof(long))..], in key);
            if (epoll_ctl(ep, first ? Add : Modify, (int)fd, ref e[0]) < 0) Check(-1);
        }
        // Removal needs no kernel memory. It fails only if the interest is
        // already gone or the descriptor is closing, and close removes the
        // interest anyway. Like libuv, treat every result as done.
        internal override void Disarm(nint fd, bool write) => DeleteInterest(ep, Delete, (int)fd, 0);
        int WaitNative(Span<byte> batch, int length, int us)
        {
            if (us % UsPerMs != 0 && highResolution)
            {
                var ts = new Timespec { Nanoseconds = (long)us * NsPerUs };
                try
                {
                    int rc = epoll_pwait2(ep, ref MemoryMarshal.GetReference(batch), length, in ts, 0);
                    // Fall back to epoll_wait on ENOSYS or EPERM.
                    if (rc >= 0 || Error is not (38 or 1)) return Count(rc);
                }
                catch (EntryPointNotFoundException) { }
                highResolution = false;
            }
            return Count(epoll_wait(ep, ref MemoryMarshal.GetReference(batch), length, Ms(us)));
        }

        internal override int ScratchBytes(int capacity) => checked(stride * capacity);

        // The kernel initializes only the first n records. Never read
        // padding or stale records left by a previous, larger return.
        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch)
        {
            var batch = scratch[..ScratchBytes(output.Length)];
#if RILL_TIMING
            var stamp = CallTiming.Begin();
#endif
            int n = WaitNative(batch, output.Length, timeoutUs), ready = 0;
#if RILL_TIMING
            CallTiming.End(stamp, timeoutUs == 0 ? CallTiming.Kind.PollNow : CallTiming.Kind.PollWait);
#endif
            for (int i = 0; i < n; i++)
            {
                long id = MemoryMarshal.Read<long>(batch[((i + 1) * stride - sizeof(long))..]);
#if RILL_POLL_PAIR
                if (ShortReads && id != -1 &&
                    (MemoryMarshal.Read<uint>(batch[(i * stride)..]) & (ReadHangup | Priority | ErrorOrHangup)) != 0)
                    id |= PairedPoll.Terminal;
#endif
                if (id == -1) { Signal(signal, false); Volatile.Write(ref pendingWake, 0); }
                else output[ready++] = id;
            }
            return ready;
        }
        public override void Dispose()
        {
            if (signal >= 0) Close(signal);
            Close(ep);
        }
    }

    sealed class Kqueue : Poller
    {
        // Darwin sys/event.h. Socket readiness is one-shot. The user
        // event stays installed and clears on delivery to wake the worker.
        const short ReadFilter = -1, WriteFilter = -2, UserFilter = -10;
        const ushort Add = 1, Delete = 2, OneShot = 0x10, Clear = 0x20;
        const uint NoteTrigger = 0x01000000;
        [StructLayout(LayoutKind.Sequential)]
        struct Event { public nint Ident; public short Filter; public ushort Flags; public uint Fflags; public nint Data, User; }
        [DllImport("libc", SetLastError = true)] static extern int kqueue();
        [DllImport("libc", EntryPoint = "kevent", SetLastError = true)]
        static extern int Change(int kq, in Event change, int n, nint events, int max, nint timespec);
        [DllImport("libc", EntryPoint = "kevent", SetLastError = true)]
        static extern int Receive(int kq, nint change, int n, ref Event events, int max, in Timespec timespec);
        readonly int kq = Check(kqueue());
        internal Kqueue()
        {
            var ev = new Event { Filter = UserFilter, Flags = Add | Clear };
            try { Check(Change(kq, in ev, 1, 0, 0, 0)); }
            catch { Close(kq); throw; }
        }
        // kevent applies the changelist before it can be interrupted, so
        // EINTR here means the change took effect. Never repeat or fail it.
        static void Applied(int result)
        {
            if (result < 0 && Error != PosixInterrupted) Check(result);
        }
        internal override void Wake()
        {
            var ev = new Event { Filter = UserFilter, Fflags = NoteTrigger };
            Applied(Change(kq, in ev, 1, 0, 0, 0));
        }
        internal override void Arm(nint fd, bool write, bool first, long key)
        {
            var ev = new Event { Ident = fd, Filter = write ? WriteFilter : ReadFilter, Flags = Add | OneShot, User = (nint)key };
            Applied(Change(kq, in ev, 1, 0, 0, 0));
        }
        internal override int ScratchBytes(int capacity) =>
            checked(System.Runtime.CompilerServices.Unsafe.SizeOf<Event>() * capacity);

        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch)
        {
            var ts = new Timespec { Nanoseconds = (long)timeoutUs * NsPerUs };
            var batch = MemoryMarshal.Cast<byte, Event>(scratch)[..output.Length];
            int n = Count(Receive(kq, 0, 0, ref MemoryMarshal.GetReference(batch), batch.Length, in ts)), ready = 0;
            for (int i = 0; i < n; i++)
                if (batch[i].Filter != UserFilter) output[ready++] = (long)batch[i].User;
            return ready;
        }
        internal override void Disarm(nint fd, bool write)
        {
            var ev = new Event { Ident = fd, Filter = write ? WriteFilter : ReadFilter, Flags = Delete };
            // The one-shot event may already be gone (ENOENT) or the socket
            // closing (EBADF). Removal has no other way to fail that matters.
            Change(kq, in ev, 1, 0, 0, 0);
        }
        public override void Dispose() => Close(kq);
    }

    sealed class WindowsPoll : Poller
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Slot { public nint Fd; public short Events, Result; }
        [DllImport("ws2_32", SetLastError = true)] static extern int WSAPoll(ref Slot slots, uint count, int timeout);
        readonly Dictionary<nint, (short Events, long Id)> armed = new();
        // Initial storage only. WSAPoll needs a snapshot of every armed socket.
        const int InitialSnapshotSlots = 64;
        const short ReadNormal = 0x100, WriteNormal = 0x10; // Winsock POLLRDNORM, POLLWRNORM
        // Monitor.Pulse wakes an empty poller but cannot interrupt an active
        // WSAPoll. Recheck for newly armed sockets and wakeups at this cadence.
        const int MaxSnapshotWaitMs = 2;
        Slot[] snapshot = new Slot[InitialSnapshotSlots];
        bool signalled;
        int cursor;
        internal override void Wake()
        {
            lock (armed) { signalled = true; Monitor.Pulse(armed); }
        }
        internal override void Arm(nint fd, bool write, bool first, long key)
        {
            lock (armed)
            {
                armed.Add(fd, (write ? WriteNormal : ReadNormal, key));
                Monitor.Pulse(armed);
            }
        }
        internal override int Wait(Span<long> output, int timeoutUs, Span<byte> scratch)
        {
            int count = 0;
            lock (armed)
            {
                if (!signalled && armed.Count == 0 && timeoutUs > 0) Monitor.Wait(armed, Ms(timeoutUs));
                if (signalled) { timeoutUs = 0; signalled = false; }
                if (armed.Count == 0) return 0;
                if (armed.Count > snapshot.Length) Array.Resize(ref snapshot, armed.Count * 2);
                foreach (var pair in armed)
                    snapshot[count++] = new Slot { Fd = pair.Key, Events = pair.Value.Events };
            }
            if (Check(WSAPoll(ref snapshot[0], (uint)count, Math.Min(MaxSnapshotWaitMs, Ms(timeoutUs)))) == 0) return 0;
            int found = 0;
            lock (armed)
            {
                for (int i = 0; i < count && found < output.Length; i++)
                {
                    if (cursor >= count) cursor = 0;
                    var slot = snapshot[cursor++];
                    if (slot.Result != 0 && armed.Remove(slot.Fd, out var item)) output[found++] = item.Id;
                }
            }
            return found;
        }
        internal override void Disarm(nint fd, bool write)
        {
            lock (armed) armed.Remove(fd);
        }
        public override void Dispose() => armed.Clear();
    }
}
