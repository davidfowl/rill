# Does a worker need to hand over its receive buffer on every turn?

[Measured source](https://github.com/davidfowl/rill/commit/dba4485f8f39ccb71c0c78a575c6f6d73018d253) · [Hosted tests and measurements](https://github.com/davidfowl/rill/actions/runs/52342814000) · [Local](../benchmarks/results/split-receive/local/summary.md) · [x64](../benchmarks/results/split-receive/x64/summary.md) · [Arm64](../benchmarks/results/split-receive/arm64/summary.md)

Keep the current transfer. Borrowing saves a few nanoseconds when every read is consumed in one visit. On real TCP the prototype used less server CPU in 29 of 60 paired WebSocket trials. The blind repeatability test also failed on every host. The patch stays in the benchmark tree.

## Ownership during a turn

Rill already reuses a small array between sockets. In the control, [Tail](../src/Rill/Connections.cs) stores the worker’s spare in the connection slot and clears the worker reference. If the protocol consumes all input, the [worker](../src/Rill/Scheduler.cs) gets the array back at the end of the turn. A short WebSocket exchange usually makes both transfers.

The [experiment](../benchmarks/peers/BorrowInput.patch) keeps the array on the executing worker while the callback runs. The callback sees the same bounded span. If a second read needs to append to existing bytes, the ordinary compaction and growth code takes ownership first. If the turn ends with unread input, ownership transfers before the slot can be published. A callback that pauses reads, yields or leaves a blocked send needs this guarantee even if it has finished parsing one message.

```mermaid
flowchart TD
    A[First read on empty slot] --> B{Worker has spare?}
    B -->|No| C[Rent into slot]
    B -->|Yes| D[Read into worker spare]
    D --> E{Bytes left?}
    E -->|No| F[Keep spare on worker]
    E -->|Append needed| G[Move to slot before extending]
    E -->|Return from turn| H[Move to slot before publishing]
    C --> I[Ordinary slot handling]
    G --> I
    H --> J[Next owner can resume]
```

The staged tests check consumption, a second read, compaction, transfer to another worker with its own spare and the configured input limit. The experiment changes no public API.

## Can the sender keep up?

At 315,000 updates/s, two fully available client CPUs allow 6.35 µs of CPU per update, including all driver work. The controls spent 7.151, 8.827 and 7.102 µs on the local, hosted x64 and hosted Arm64 clients respectively. The client alone would exceed that budget. Adding one microsecond of deliberate work to each send dropped the control’s verified rate from 241.740 to 228.647, 225.283 to 198.652 and 262.392 to 231.446 thousand/s respectively.

Only 1/8, 2/8 and 3/8 blind pairs met all variation limits. None of the 16 blind runs on any host delivered 99% of the offer by cutoff. Even at 150K/s, where the control delivered approximately the offered rate, scheduled p99 exceeded one millisecond. The saturated runs quantify the whole system under pressure. They cannot establish server headroom.

## The three TCP workloads

These are medians over four runs per cell. Values show control → borrowed input. WebSocket rates are thousands of verified updates/s.

| Host | Rolling WebSocket | 315K/s WebSocket | HTTP Gbit/s | Redis M GET/s | Idle WebSocket MiB |
|---|---:|---:|---:|---:|---:|
| Local x64 | 254.156 → 293.955 | 241.740 → 238.871 | 75.242 → 80.103 | 3.081 → 3.079 | 4.582 → 4.588 |
| Hosted x64 | 215.856 → 224.605 | 225.283 → 218.770 | 101.442 → 102.617 | 3.411 → 3.445 | 5.957 → 6.068 |
| Hosted Arm64 | 231.842 → 231.367 | 262.392 → 268.513 | 102.867 → 104.780 | 3.429 → 3.424 | 5.426 → 5.426 |

Across the five WebSocket load shapes and three hosts, borrowing improved verified rate in 29/60 pairs, total CPU per update in 31/60 and p99 in 37/60. HTTP throughput rose in 9/12 pairs and Redis in 5/12. The per-host reports include C++ and Tokio running the shared protocol. With this spread, selecting the fastest median would reward noise.

## How much does the buffer transfer cost?

The [local x64 replay](../benchmarks/results/split-receive/replay/summary.md) found a consistent saving only for a whole read. The median cost fell from 10.99 to 6.42 ns under the JIT and from 11.57 to 7.98 ns with Native AOT. Borrowing won all 12 pairs for each runtime in this case. Native AOT split reads took 14.87 → 14.94 ns and compaction took 17.27 → 18.14 ns. All 144 measured intervals reported zero executing-thread allocations.

The [native code](../benchmarks/results/split-receive/replay/code.txt) moved work between methods. Service grew from 2,193 to 2,263 bytes, Loop shrank from 2,338 to 2,159 bytes and the new FinishInput helper took 155 bytes. Avoiding two reference stores in the best case has a small payoff against several microseconds of TCP processing.

## Measurement boundaries

* The [file-based runner](../scripts/ReceiveStudy.cs) first runs 16 identical, blinded control trials at 315K/s. It commits to a balanced assignment before launch and reveals it after hashing those rows. The [validator](../scripts/ReceiveReport.cs) recomputes both hashes and checks the [variation limits](repeatability.md), delivery floor, rotation order, live masks, per-lane counters and TCP byte totals.
* Each of four rounds rotates workload and server order. Within a workload every server occupies each position once and follows each other server once. Rill uses .NET 11 Native AOT optimized for speed, Server GC, the hierarchical wheel, reusable output and ready-batch completion. All four use the same native [application logic](matched.md) and fixtures. There are three distinct transports. The two Rill builds differ only in receive storage. This experiment does not rank libuv, Netty or Kestrel.
* Each fresh Linux process gets two logical CPUs. The [placement check](../scripts/Placement.cs) samples process masks during warm-up for the timed runs. Each WebSocket worker and sender has a distinct pin within its own mask. Sender *i* uses worker *i*’s shuffled sockets. HTTP and Redis use process confinement. The kernel can migrate their threads within each mask. Inspect the recorded CPU topology before comparing hosts. Disjoint guest masks can share physical resources.
* The [previous experiment](wake-policy.md) co-located four workers with four senders. Here both endpoints use normal Linux scheduling. The worker count and sharing both changed. Compare servers within the same experiment.
* Two seconds of warm-up precede four seconds of arrivals. A WebSocket trial upgrades 4,096 sessions, requires four idle expirations and checks every reply through the drain. Each sender has 16 outstanding credits and at most one update per active session. Rolling saturation replaces one verified reply at a time. Paced FIFO refills a group at a time and sleeps until due. The additional work trial spends at least one microsecond of sender thread CPU per update before dispatch.
* The verified rate at a fixed offer counts replies by the four-second cutoff. Scheduled p99 starts at intended arrival and includes the drain. Server CPU includes every server thread. Kernel time is process CPU minus user time. The two p99s for dispatch and the remainder of a request need not describe the same reply. A client can miss dispatch because earlier replies still occupy its window.
* Eight HTTP clients verify 1 MiB bodies over ordinary writes. Twenty-four Redis clients verify pipelines of 16 GETs. Separate memory trials measure the server at 1, 1,024 and 4,096 idle WebSockets with five-minute deadlines. Process RSS excludes kernel socket memory.

## Reproduce

Run the [workflow](../.github/workflows/receive-storage.yml) or follow its Linux build steps on a clean host with four logical CPUs and the [native dependencies](native.md). The staged candidate stays separate from the ordinary library. For an offline check, run the following from the repository root with the .NET 11 SDK.

```sh
dotnet build scripts/ReceiveReport.cs -c Release -o artifacts/receive-report
for host in local x64 arm64; do
  dotnet artifacts/receive-report/ReceiveReport.dll "benchmarks/results/split-receive/$host"
done
dotnet artifacts/receive-report/ReceiveReport.dll --replay benchmarks/results/split-receive/replay
```

To repeat the local x64 replay, use the workflow’s two source trees after the TCP trials. The [probe](../benchmarks/peers/InputReplay.cs) builds into each private Rill assembly. Pick an allowed CPU for the trials.

```sh
stage=$PWD/artifacts/receive-study
out=$PWD/artifacts/receive-replay
mkdir "$out"
dotnet run --file scripts/Codegen.cs -- receive "$stage" > "$out/code.txt"
for profile in control borrow; do
  dir=$stage/replay-$profile
  mkdir -p "$dir"
  cp Directory.Build.props global.json "$stage/$profile"/src/Rill/*.{cs,csproj} benchmarks/peers/InputReplay.cs "$dir/"
  ( cd "$dir"
    flags=(-c Release -m:1 -p:OutputType=Exe -p:ServerGarbageCollection=true -p:UseSharedCompilation=false)
    if [[ $profile == borrow ]]; then flags+=(-p:DefineConstants=REPLAY_BORROW); fi
    dotnet build Rill.csproj "${flags[@]}" -o jit -v:q
    dotnet publish Rill.csproj "${flags[@]}" -r linux-x64 -p:PublishAot=true -p:OptimizationPreference=Speed \
      -p:CppCompilerAndLinker=gcc --artifacts-path "$dir/build" -o aot -v:q
  )
done
export DOTNET_gcServer=1 DOTNET_PROCESSOR_COUNT=2 DOTNET_TieredCompilation=0
{
  echo 'measured-source=dba4485f8f39ccb71c0c78a575c6f6d73018d253 cpu=0 slots=4096 passes=256 rounds=12 tiered=0 server_gc=1'
  uname -srmo
  dotnet --version
  sha256sum benchmarks/peers/{InputReplay.cs,BorrowInput.patch}
  (cd "$stage" && sha256sum replay-{control,borrow}/{jit/Rill.dll,aot/Rill})
} > "$out/manifest.txt"
echo 'runtime,profile,run,mode,turns,ns,allocated_B,checksum' > "$out/input.csv"
for runtime in jit aot;do
  for run in {1..12};do
    profiles=(control borrow)
    if ((run % 2 == 0));then profiles=(borrow control); fi
    for profile in "${profiles[@]}";do
      taskset -c 0 "$stage/replay-$profile/$runtime/Rill" | sed "s/^/$runtime,$profile,$run,/" >>"$out/input.csv"
    done
  done
done
(cd "$out";sha256sum input.csv code.txt >>manifest.txt)
dotnet run --file scripts/ReceiveReport.cs -- --replay "$out"
```
