#if RILL_SENDER_WAITS || RILL_REPLY_WAITS
using System.Runtime.InteropServices;

// Linux LP64 struct rusage has two timevals and twelve long counters
// before the voluntary and involuntary switch counts.
[StructLayout(LayoutKind.Explicit)]
internal struct ThreadSwitches
{
    [FieldOffset(16 * sizeof(long))] internal long Voluntary;
    [FieldOffset(17 * sizeof(long))] internal long Involuntary;

    [DllImport("libc", SetLastError = true)]
    static extern int getrusage(int who, out ThreadSwitches usage);

    internal static ThreadSwitches Read()
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture is not (Architecture.X64 or Architecture.Arm64))
            throw new PlatformNotSupportedException("Reply switch counters require x64 or Arm64 Linux");
        const int RusageThread = 1;
        if (getrusage(RusageThread, out var value) != 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        return value;
    }
}
#endif
