# What async handlers cost

[`Rill.Async`](async.md) against the same servers written as callbacks. Everything here ran on GitHub's 4-CPU Linux runners with two workers. Runners get different CPUs, so compare numbers within a row and not between tables.

## Current results

Revisions `2cb9e85` and `d39f462`. Each cell gives the median change in server CPU per request for the two runs. Async handlers restart an idle timeout for every request. An identical callback build moved by up to 3%, so treat smaller differences as noise.

| Workload | x64 | Arm64 |
|---|---:|---:|
| 16-byte echo | +4%, +4% | +8%, +6% |
| Redis, 16 commands per batch | +5%, +4% | +6%, +8% |
| HTTP, 128 KB bodies | +2%, -2% | +1%, +1% |
| Echo after reusable thread pool work | +6%, +15% | 0%, 0% |

The last row is noisy. Single rounds on x64 ranged from -13% to +26%.

| Without the kernel, one read and one write | x64 | Arm64 |
|---|---:|---:|
| Callbacks | 3-4 ns | 3-4 ns |
| `Rill.Async` | 89-139 ns | 161-229 ns |
| With a token that never fires | 127-184 ns | 218-288 ns |
| With an idle timeout restarted each time | 157-207 ns | 268-336 ns |

Reads and writes allocate nothing in either model.

### Idle memory

Managed heap for each of 2,000 idle connections. It leaves out the kernel's socket memory.

| | Bytes |
|---|---:|
| Callbacks with an idle timer | about 155 |
| `Rill.Async` | about 655 |
| `Rill.Async` with an idle timeout | about 945 |

An idle async connection holds:

| Part | Bytes |
|---|---:|
| `AsyncConnection` | 168 |
| The suspended handler, which grows with its locals | 160 |
| Two reusable completions, for reads and writes | 144 |
| The scheduler that brings outside work back | 72 |
| The timeout: token source, registration and timer | 288 |
| The connection slot, its timer entry and the handler's own data | about 115 |

Neither model keeps an input buffer for an idle connection. With io_uring, IOCP or RIO, a receive is posted before data arrives, so each connection also has a small receive cell.

## Earlier measurements

These led to the current design. Each names its revision.

### The first version

Revisions `7ba3791` and `9bc5ac7`, before the layer lost several objects and before the cheaper pause.

| Workload | x64 | Arm64 |
|---|---:|---:|
| 16-byte echo | +9%, +3% | +8%, +7% |
| Redis, 16 commands per batch | +4%, +4% | +8%, +9% |
| HTTP, 128 KB bodies | +3%, -3% | +3%, +1% |
| Echo after reusable thread pool work | +9%, +14% | +17%, +23% |
| Echo after `Task.Run` | +9%, +3% | +17%, +18% |

### What `await` itself costs

A minimal adapter with none of the layer's safety shows what `await` itself costs. Without the kernel, one read and one write take:

| | x64 | Arm64 | Heap per idle connection |
|---|---:|---:|---:|
| Callbacks | 3-4 ns | 4 ns | 159 B |
| Minimal adapter | 73-102 ns | 141-148 ns | 432 B |
| `Rill.Async` | 105-140 ns | 197-203 ns | 895 B |

- Suspending and resuming a handler takes 37-47 ns on x64 and 64-70 ns on Arm64. An echo does it twice.
- Reads and writes allocate nothing. The echo ran no collections in either model.
- `await` on outside work allocates. The runtime creates a 64-byte delegate to post a reusable completion, or a 48-byte continuation for a `Task`. At 100,000 waits a second that was about two to four gen 0 collections a second and 0.5-1.5 ms of pause.
- Outside work crosses threads twice in either model. The echo made two system calls per request. With thread pool work it made about eight, mostly `futex` and `epoll_ctl`.

Building with .NET 11 runtime-async was slower here. The echo handler took 127-208 ns on x64 and 269-271 ns on Arm64, because every await really suspends.

### Fewer objects

Revision `dc174ac` removed objects from the layer. It detects a finished handler at the end of each turn instead of wrapping it in another async method, completes reads and writes without synchronization, and creates a queue only when a second continuation is waiting. On the same machines:

| | x64 before | x64 after | Arm64 before | Arm64 after |
|---|---:|---:|---:|---:|
| Heap per idle connection | 897 B | 617 B | 895 B | 615 B |
| One read and one write, no kernel | 150 ns | 145 ns | 200 ns | 172 ns |
| Server CPU, 16-byte echo | | -0.1% | | -1.6% |
| Server CPU, Redis | | +0.4% | | -1.8% |

The memory saving is clear. The CPU changes are within noise on x64 and close to it on Arm64. The cost is more code here, and awaiting a pending operation from another thread throws.

### Cancellation

At `2cb9e85`, against the same layer at `28dc7cb` with its old `SetDeadline`, a connection timer. "Token" passes one that never fires. "Timeout" also calls `CancelAfter` for every request. CPU is the change against `SetDeadline`. The same build varied by up to 3%.

| | `SetDeadline` | No token | Token | Timeout |
|---|---:|---:|---:|---:|
| Server CPU, 16-byte echo, x64 | | -6% | -4% | 0% |
| Server CPU, 16-byte echo, Arm64 | | -5% | -4% | 0% |
| Server CPU, Redis, x64 | | -1% | -1% | +2% |
| Server CPU, Redis, Arm64 | | -5% | -6% | 0% |
| Heap per idle connection | 617 B | 655 B | 850 B | 945 B |

A standard idle timeout costs the same CPU as the connection timer it replaced. The price is about 330 B for each connection that uses one, mostly the `CancellationTokenSource`, its registration and its timer.

### A handle instead of a pointer

The layer used to keep a raw pointer to the callback's `ConnectionContext`. It now stores a [`ConnectionHandle`](protocol.md#use-a-connection-from-a-class), which looks the connection up again on each use. No code in the layer is `unsafe`. Against the pointer at `03c0547`:

| | x64 | Arm64 |
|---|---:|---:|
| One read and one write, no kernel | 122 to 136 ns | 188 to 225 ns |
| Server CPU, 16-byte echo | +0.4% | +0.5% |
| Server CPU, Redis | +0.8% | -2% |
| Heap per idle connection | +31 B | +32 B |

The CPU changes over TCP are within noise.

### What the core gained

- **`OnWake`** is the one feature the pattern needed. Existing callback protocols did not get measurably slower.
- **`GetHandle` and `InputMemory`** let the layer drop unsafe code. Callbacks that do not call them run no new code, and the connection slot did not grow.
- **Pausing reads** used to cost two `epoll_ctl` calls per outside wait in either model. Now Rill leaves level-triggered interest in place and removes it only if input arrives during the pause. The other pollers did not change.

Change in callback CPU per request from the cheaper pause, at `2e1265e`. The async handlers changed by similar amounts.

| Client | x64 | Arm64 | `epoll_ctl` per request |
|---|---:|---:|---:|
| One request at a time, thread pool work | -13% | -15% | |
| One request at a time, 1 ms delay | -14% | -13% | 2 to 0 |
| Two outstanding, thread pool work | -8% | -6% | 1 to 0.13 |
| Two outstanding, 1 ms delay | +1% | +1% | 1 to 1 |

In the last row input arrives during every pause. That is the worst case, and the change is within noise. The third row varied widely between rounds on x64.

### Does `IValueTaskSource` help?

It removes allocation. It does not measurably change server CPU for socket reads and writes. These are minimal echo adapters that differ only in what the handler awaits:

| Awaited | x64 | Arm64 | Allocated per echo | Server CPU against `Task` |
|---|---:|---:|---:|---:|
| A new `Task` for each operation | 123 ns | 240 ns | 192 B | |
| Reused `ManualResetValueTaskSourceCore` | 94 ns | 158 ns | 0 | 0%, -1% |
| Reused source written for turns | 82 ns | 109 ns | 0 | -1%, -5% |

`Rill.Async` uses the third form. It needs no synchronization because one thread at a time awaits and completes. By itself it did not measurably change server CPU. It also lets the layer see that a handler is waiting on its own operation, which is what makes the wrapper method unnecessary.

It matters more for outside work. This changes only what completes the wait:

| Awaited | Allocated per request | CPU against `Task.Run`, x64 | Arm64 |
|---|---:|---:|---:|
| `Task.Run` | 109 B | | |
| `ManualResetValueTaskSourceCore` | 52 B | -5%, -7% | -7%, -3% |
| Source that posts one cached delegate | under 1 B | -8% | -4% |

A library that completes work for these handlers can avoid the allocation the way [`PoolSource`](../benchmarks/Rill.Benchmarks/AsyncFloor.cs) does. No core or layer change is needed.

## Run it yourself

The benchmark server hosts the same HTTP, Redis and WebSocket parsers under either model. `RILL_API=async` and `async-timed` pair with `inline` and `inline-timed`.

```sh
RILL_API=async-timed node tests/interop.mjs
RILL_API=async-timed dotnet benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll bench 1 2 3 2 all Balanced
```

`scripts/async-cost.sh <part>` runs the comparison. The **Async handler cost** workflow runs every part and prints its records in the job logs.
