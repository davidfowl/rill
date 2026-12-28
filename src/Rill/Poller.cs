using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using static Rill.Native;
namespace Rill;

// Lab controls. Keep the production choice tied to connection ownership.
internal enum EpollMode { Level, OneShot, Edge }

// The 64-bit cookie holds a generation and slot index. Zero is the listener,
// negative one is reserved for cross-thread wakeups.
internal abstract unsafe class Poller : IDisposable
{
    internal abstract void Arm(nint fd, bool write, bool first = false, long key = 0);
    internal abstract int Wait(Span<long> output, int timeoutUs);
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

    sealed class Epoll : Poller
    {
        [DllImport("libc", SetLastError = true)] static extern int epoll_create1(int flags);
        [DllImport("libc", SetLastError = true)] static extern int epoll_ctl(int ep, int op, int fd, byte* value);
        [DllImport("libc", SetLastError = true)] static extern int epoll_wait(int ep, byte* batch, int size, int timeout);
        [DllImport("libc", SetLastError = true)] static extern int epoll_pwait2(int ep, byte* batch, int size, long* timeout, nint sigmask);
        bool highResolution;
        int pendingWake;
        // Linux sys/epoll.h control operations and readiness bits.
        const int CloseOnExec = 0x80000, Add = 1, Delete = 2, Modify = 3;
        const uint Readable = 1, Writable = 4;
        readonly int ep = Check(epoll_create1(CloseOnExec));
        // Linux packs epoll_event on x64. Other supported layouts pad before
        // the 64-bit cookie. Reserve the larger size, decode at native stride.
        const int PackedEventBytes = 12, PaddedEventBytes = 16;
        readonly int stride = RuntimeInformation.ProcessArchitecture == Architecture.X64 ? PackedEventBytes : PaddedEventBytes;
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
            byte* e = stackalloc byte[PaddedEventBytes];
            new Span<byte>(e, PaddedEventBytes).Clear();
            const uint oneShot = 1u << 30, edge = 1u << 31;
            // eventfd is always level-triggered. EPOLLOUT is requested only after backpressure.
            uint flags = key == -1 ? 0 : Edge ? edge : Persistent ? 0 : oneShot;
#if RILL_POLL_PAIR
            if (ShortReads && key != -1 && !write) flags |= ReadHangup | Priority;
#endif
            *(uint*)e = (write ? Writable : Readable) | flags;
            Unsafe.WriteUnaligned(e + stride - sizeof(long), key);
            if (epoll_ctl(ep, first ? Add : Modify, (int)fd, e) < 0) Check(-1);
        }
        internal override void Disarm(nint fd, bool write) => Check(epoll_ctl(ep, Delete, (int)fd, null));
        int WaitNative(byte* batch, int length, int us)
        {
            if (us % UsPerMs != 0 && highResolution)
            {
                long* ts = stackalloc long[2] { 0, (long)us * NsPerUs };
                try
                {
                    int rc = epoll_pwait2(ep, batch, length, ts, 0);
                    // Fall back to epoll_wait on ENOSYS or EPERM.
                    if (rc >= 0 || Error is not (38 or 1)) return Count(rc);
                }
                catch (EntryPointNotFoundException) { }
                highResolution = false;
            }
            return Count(epoll_wait(ep, batch, length, Ms(us)));
        }

        // Both Linux waits initialize the first n event records. Only read
        // their data fields, never ABI padding or the unused tail of the batch.
        [SkipLocalsInit]
        internal override int Wait(Span<long> output, int timeoutUs)
        {
            byte* batch = stackalloc byte[PaddedEventBytes * output.Length];
#if RILL_TIMING
            var stamp = CallTiming.Begin();
#endif
            int n = WaitNative(batch, output.Length, timeoutUs), ready = 0;
#if RILL_TIMING
            CallTiming.End(stamp, timeoutUs == 0 ? CallTiming.Kind.PollNow : CallTiming.Kind.PollWait);
#endif
            for (int i = 0; i < n; i++)
            {
                long id = Unsafe.ReadUnaligned<long>(batch + (i + 1) * stride - sizeof(long));
#if RILL_POLL_PAIR
                if (ShortReads && id != -1 &&
                    (Unsafe.ReadUnaligned<uint>(batch + i * stride) & (ReadHangup | Priority | ErrorOrHangup)) != 0)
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
        [DllImport("libc", SetLastError = true)] static extern int kevent(int kq, Event* change, int n, Event* events, int max, long* timespec);
        readonly int kq = Check(kqueue());
        internal Kqueue()
        {
            var ev = new Event { Filter = UserFilter, Flags = Add | Clear };
            try { Check(kevent(kq, &ev, 1, null, 0, null)); }
            catch { Close(kq); throw; }
        }
        internal override void Wake()
        {
            var ev = new Event { Filter = UserFilter, Fflags = NoteTrigger };
            Check(kevent(kq, &ev, 1, null, 0, null));
        }
        internal override void Arm(nint fd, bool write, bool first, long key)
        {
            var ev = new Event { Ident = fd, Filter = write ? WriteFilter : ReadFilter, Flags = Add | OneShot, User = (nint)key };
            Check(kevent(kq, &ev, 1, null, 0, null));
        }
        internal override int Wait(Span<long> output, int timeoutUs)
        {
            long* ts = stackalloc long[2] { 0, (long)timeoutUs * NsPerUs };
            Event* batch = stackalloc Event[output.Length];
            int n = Count(kevent(kq, null, 0, batch, output.Length, ts)), ready = 0;
            for (int i = 0; i < n; i++)
                if (batch[i].Filter != UserFilter) output[ready++] = (long)batch[i].User;
            return ready;
        }
        internal override void Disarm(nint fd, bool write)
        {
            var ev = new Event { Ident = fd, Filter = write ? WriteFilter : ReadFilter, Flags = Delete };
            // ENOENT means the one-shot event was already removed.
            if (kevent(kq, &ev, 1, null, 0, null) < 0 && Error != 2) Check(-1);
        }
        public override void Dispose() => Close(kq);
    }

    sealed class WindowsPoll : Poller
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Slot { public nint Fd; public short Events, Result; }
        [DllImport("ws2_32", SetLastError = true)] static extern int WSAPoll(Slot* slots, uint count, int timeout);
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
        internal override int Wait(Span<long> output, int timeoutUs)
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
            fixed (Slot* p = snapshot)
                if (Check(WSAPoll(p, (uint)count, Math.Min(MaxSnapshotWaitMs, Ms(timeoutUs)))) == 0) return 0;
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
