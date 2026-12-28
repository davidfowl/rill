#!/usr/bin/env bash
# Run allocation snapshots on two workers with zero connections. Attribute
# the cost of acquiring the callback queue lock in an isolated source tree.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p artifacts
dir=$(mktemp -d "$PWD/artifacts/timer-probe.XXXXXXXX")
echo "Data in $dir"
gatePatch=$PWD/benchmarks/peers/WorkerAllocations/explicit.patch
git archive HEAD Directory.Build.props global.json src samples benchmarks/peers/AllocationProbe.cs benchmarks/Rill.Benchmarks | tar -x -C "$dir"
cd "$dir"
file=src/Rill/Timers.cs
case ${1:-monitor} in
  monitor)
    git apply --no-index --reverse "$gatePatch"
    grep -q 'readonly object gate' "$file" ;;
  lock|try-lock)
    grep -q 'readonly System.Threading.Lock gate' "$file" ;;
  *) echo 'Expected monitor, lock or try-lock' >&2; exit 2 ;;
esac
# The probe is absent from normal builds, including the allocation trials.
sed -i '/^    internal Action? TakeDue(long now, out long tag, ref int promotions)/i\    [ThreadStatic] internal static long EnterBytes;
  /^    internal Action? TakeDue(long now, out long tag, ref int promotions)/,/^    }/ {
    /^        lock (gate)/i\        long start = GC.GetAllocatedBytesForCurrentThread();
    /^            if (earliest == long.MaxValue/i\            EnterBytes += GC.GetAllocatedBytesForCurrentThread() - start;
  }' "$file"
[[ $(grep -c 'EnterBytes +=' "$file") == 1 ]]
if [[ ${1:-monitor} == try-lock ]]; then
  # Only for this no-traffic diagnostic. A failed attempt returns to the
  # event loop with the deadline still due, so it may poll immediately.
  sed -i '/^    internal Action? TakeDue(long now, out long tag, ref int promotions)/,/^    }/ {
    s/^        lock (gate)$/        if (!gate.TryEnter()) return null;\n        try/
    /^    }$/i\        finally { gate.Exit(); }
  }' "$file"
  grep -q 'if (!gate.TryEnter()) return null;' "$file"
fi
cat > benchmarks/peers/AllocationProbe.cs <<'CS'
using Rill;
using System.Runtime;
if (!GCSettings.IsServerGC) throw new InvalidOperationException("Expected Server GC");
Console.WriteLine("run,worker,snapshots,nonzero,bytes,lock_intervals,lock_bytes,only_lock_64,other_bytes");
for (int run = 1; run <= 24; run++)
{
    using var server = new Server<MatchedProtocol, MatchedState>(new Options {
        Workers = 2, MaxConnections = 24, ConnectionTimers = TimerIndex.HierarchicalWheel, FinishReadyBatch = true });
    for (int worker = 0; worker < 2; worker++)
    {
        (long total, long gate) Read()
        {
            long bytes = -1, entering = -1;
            server.ScheduleAt(0, () => {
                entering = Timers.EnterBytes;
                Volatile.Write(ref bytes, GC.GetAllocatedBytesForCurrentThread());
            }, worker);
            if (!SpinWait.SpinUntil(() => Volatile.Read(ref bytes) >= 0, TimeSpan.FromSeconds(10)))
                throw new TimeoutException();
            return (bytes, entering);
        }
        const int N = 128;
        var last = Read();
        int nonzero = 0, gates = 0, exact = 0;
        long total = 0, locks = 0;
        for (int i = 0; i < N; i++)
        {
            var next = Read();
            long delta = next.total - last.total, gate = next.gate - last.gate;
            if (gate < 0 || delta < gate) throw new InvalidOperationException();
            if (delta > 0) nonzero++;
            if (gate > 0) gates++;
            if (delta == 64 && gate == 64) exact++;
            locks += gate;
            total += delta;
            last = next;
        }
        Console.WriteLine(string.Join(",", run, worker, N, nonzero, total, gates, locks, exact, total - locks));
    }
    if (server.Stats.Accepted != 0 || server.Failure != null || server.Stats.Faults != 0)
        throw new InvalidOperationException();
}
CS
rid=linux-x64
if [[ $(uname -m) == aarch64 ]]; then rid=linux-arm64; fi
dotnet publish benchmarks/Rill.Benchmarks -c Release -r "$rid" -m:1 -p:PublishAot=true -p:AllocationProbe=true \
  -p:CppCompilerAndLinker=gcc -p:UseSharedCompilation=false -p:OptimizationPreference=Speed \
  --artifacts-path "$dir/build" -o "$dir/aot"
{
  echo "gate=${1:-monitor} revision=$(git rev-parse HEAD)"
  dotnet --version
  sha256sum "$file" aot/Rill.Benchmarks
} | tee manifest.txt
aot/Rill.Benchmarks | tee snapshots.csv
