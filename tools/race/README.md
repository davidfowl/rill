# Race and deadlock detector for .NET

This runs a .NET program and reports its data races, much as `go run -race` does. It also reports [deadlocks](#deadlocks), which Go's doesn't. A data race is two threads touching the same memory, at least one of them writing, with nothing that orders one before the other.

It works on programs as they are. There is nothing to reference, no source change and no rewritten DLL on disk. A CLR profiler adds the checks while the program loads. Nothing in it knows about Rill, which is only [what it was tested on](#what-it-found).

```bash
tools/race/build.sh                                  # once; needs clang, git and the .NET 11 SDK
dotnet tools/race/bin/race.dll path/to/app.dll args  # instead of: dotnet path/to/app.dll args
```

```text
WARNING: DATA RACE
Read of Box.Value by thread 29127 (dotnet):
  Racy.Field (lambda)
      tests/Cases/Program.cs:87
  System.Threading.Thread.StartCallback

Previous write of Box.Value by thread 29126 (dotnet):
  Racy.Field (lambda)
      tests/Cases/Program.cs:87
  System.Threading.Thread.StartCallback
==================
Found 1 data race.
```

Each race is printed once. The exit code is 66 if anything was reported and the program itself succeeded, so a test run fails in CI.

**It only sees code that runs, and memory that two threads really touch.** A quiet run does not prove that there are no races. The threads don't have to collide, though: it reports two accesses that nothing orders even if they were milliseconds apart. That is why it finds what a stress test misses.

## Deadlocks

If one thread takes lock A and then B, and another takes B and then A, they can end up waiting for each other forever. That usually takes bad timing, so tests pass. The tool reports the two orders even if the threads never met:

```text
WARNING: POSSIBLE DEADLOCK: threads take the same locks in different orders
Thread 28066 (dotnet) took lock A:
  Bank.Transfer
      Bank.cs:12
and then lock B:
  Bank.Transfer
      Bank.cs:13

Thread 28065 (dotnet) took lock B:
  ...
```

If threads really are waiting for each other, it says `DEADLOCK` within about a second. The program stays stuck, as it would without the tool. `--stop-on-deadlock` ends it, which is useful in CI.

It follows `lock`, `Monitor`, `Lock` and synchronized methods, and cycles of up to five threads. It says nothing when a lock that both threads hold keeps them apart, when one side only tries with `TryEnter`, or when a single thread uses both orders.

**It doesn't see waits for anything but these locks.** Blocking on a task with `.Result` or `.Wait()`, joining a thread that needs your lock, a semaphore, an event and `ReaderWriterLockSlim` can all deadlock without a report.

**A report may be impossible in practice.** Two orders that something else keeps apart, such as a startup phase that has ended, are still reported. Hide one with `--suppress`.

## Options

| Option | |
|---|---|
| `--delay[=N]` | Wait a little at about one check in N, near the end of locks and hand-overs. Finds races in windows a few instructions wide. Try `--delay=100` in a second run |
| `--suppress <file>` | Hide reports with a method that matches a line of the file. `*` matches anything and `#` starts a comment |
| `--include`, `--exclude <names>` | Assemblies to check or not, separated by commas. By default everything except `System.*`, `Microsoft.*` and the installed shared frameworks |
| `--no-socket-order` | See [sockets](#what-counts-as-order) |
| `--no-deadlocks` | Only look for races |
| `--stop-on-deadlock` | End the program when threads wait for each other forever |
| `--framework` | Also report races and lock orders inside the framework, most of which are deliberate |
| `--json <file>` | Also write the raw reports |
| `--exit-code <n>` | Instead of 66 |
| `--verbose` | Say what was instrumented and how many stacks and words were dropped |

The program can be any command that starts .NET, such as `dotnet test`. Child processes are checked too. An app published with native AOT can't be.

## How it works

1. **Every method is rewritten as its module loads.** The profiler adds a call before each read and write of a field, array element, static or pointer in your code. Framework code gets one only at its `Interlocked`, `Volatile` and `volatile` operations, because that is where order comes from. The ordinary collections and `StringBuilder` also get memory checks, so two threads using one `Dictionary` is a race in your code. ReadyToRun images are turned off, since precompiled code has no checks.
2. **Each thread keeps a vector clock.** Releasing a lock stores the thread's clock with the lock. Taking the lock merges it into the next thread's. An access is ordered before another if the second thread's clock has caught up with the first.
3. **Shadow memory remembers the last three accesses** to each 8 bytes, with the thread, its time, the bytes and the stack. A new access that overlaps an unordered one is a race, and both stacks are at hand. Go and C++'s ThreadSanitizer work the same way.

**For deadlocks** it keeps a graph of which lock was taken while holding which, with the thread and both stacks. A cycle is a possible deadlock. Twice a second it also looks for threads that haven't moved since the last look and wait for each other's locks. Unlike the memory history, the graph survives a garbage collection: the tool asks the runtime where each lock went.

### What counts as order

`lock`, `Monitor.Wait` and `Lock`; every `Interlocked` and `Volatile` operation and `volatile` field; starting and joining a thread; queueing work to the pool; every wait handle; and static constructors. The C library's `epoll`, `kqueue`, `eventfd` and socket functions count too when a program calls them itself. Tasks, `await`, channels, semaphores, timers and concurrent collections need no special case, because they are built from these.

**Sockets and files** are ordered as in Go: anything sent is before anything received later, on any socket. That is stronger than the truth and hides some races. `--no-socket-order` removes it, and may then report a hand-over that really went through a socket.

**`Volatile` on one side only** is not reported. The .NET memory model gives an atomic plain access more meaning than C++ does, and code relies on it.

## Tradeoffs

**Profiler instead of a rewritten DLL or a changed runtime.** It sees framework code and code loaded later, and it needs no build step. In return it is native code for each platform, and it turns off precompiled code and inlining across checks, so everything is slower. Go's detector is faster because its compiler can leave out checks it can prove useless.

**Missed races over false ones.** Where the exact order isn't known, it assumes there is one.

| It can miss | Why |
|---|---|
| Accesses on both sides of a garbage collection | A GC moves objects, so it clears the shadow memory. The runner makes collections rare, at 256 MB of allocation. Set `DOTNET_GCgen0size` (hex) for longer |
| Work items that happened to run on the same pool thread | They are ordered in that run. More runs or `--delay` help |
| A word touched after its entry was reused | The shadow table has a fixed size of 128 MB. `RACE_SHADOW_MB` changes it |
| Parts of a copy over 4 KB | Only some of its words are checked |
| Races inside the framework, or on native memory it allocated by other means than `NativeMemory` | It isn't instrumented, or the allocator isn't known |
| Code from `DynamicMethod` and compiled expressions | It belongs to no module |

**What it reports may be harmless.** A lazily set field that every thread would set to the same value is a data race and will be reported. Use `Volatile` to say that it is meant, or `--suppress`. It does not understand a bare `Interlocked.MemoryBarrier`, so code ordered only by one is reported.

**It is slow.** These are tight loops on one 4-CPU x64 cloud machine, so they are close to the worst case. A program that waits for I/O slows down much less.

| | Normally | Under the detector | |
|---|---:|---:|---:|
| Walk a 4 MB array | 2.5 ms | 510 ms | 206x |
| `Dictionary` writes | 0.5 ms | 28 ms | 54x |
| Allocate and walk a list | 4.2 ms | 143 ms | 34x |
| `await Task.Yield()` | 4.3 ms | 31 ms | 7x |
| Copy 64 KB blocks | 2.8 ms | 8.3 ms | 3x |
| `lock` | 20 ms | 44 ms | 2x |

A small ASP.NET Core program took 2.3 s instead of 1.3 s, including startup. The simplest program starts in about 0.7 s instead of 0.1 s. Expect at least 200 MB more memory.

## Platforms

Tested with .NET 11.0.1 on Linux x64, Linux Arm64 and macOS Arm64. CI runs the test cases and Rill's suite on all three. Windows would need work: the detector uses pthreads and `mmap`.

The interfaces it uses are declared in headers that no package ships. The build script fetches them from `dotnet/runtime` at a fixed tag. Set `RACE_RUNTIME_SOURCE` to use your own copy.

## Tests

`tests/run.sh` runs 54 small programs, each three times. The 14 racy ones and the 9 that deadlock or could must be reported and the 31 correct ones must not, with and without delays. The correct ones cover each way to synchronize that is listed above. To add a case, add a method to [Cases](tests/Cases/Program.cs).

### What it found

[Rill](../../README.md) is a hard case, with its own scheduler, `epoll` calls and lock-free hand-overs. Its whole test suite passes under the detector in about two and a half minutes. The first runs reported five races:

- Two were bugs in a test, which read counters while another thread changed them.
- Two were in checks that ask "is this my thread's turn?" by comparing a thread id that another thread may be changing. The answer is right either way, so the reads are now `Volatile` to say that it is meant.
- One was a false alarm. The detector knew `epoll_wait` but not the `epoll_ctl` before it. That is fixed and has a test case.

To see what it catches, five bugs were put back into `ConnectionOutput`, Rill's class for sending from any thread. The numbers are runs of the same test that noticed.

| Bug put back | Test alone | Detector | Detector, `--delay=100` |
|---|---:|---:|---:|
| A sender decides who writes after leaving the lock | 0 of 3 | 2 of 3 | 6 of 6 |
| The worker decides whether to close after leaving the lock | 1 of 3 | 3 of 3 | 6 of 6 |
| Closing doesn't wait for a send on another thread | 0 of 3 | 2 of 3 | 4 of 6 |
| The last bytes are forgotten | 3 of 3 | No race | No race |
| A send can pass the greeting | 3 of 3 | No race | No race |
| None | Passes | Silent | Silent, 6 of 6 |

The last two bugs hold the lock as they should and do the wrong thing under it. **A race detector doesn't replace tests that check results.** Nor is one run enough for a narrow window, as the third row shows.

The code is in [native](native): [detector.cpp](native/detector.cpp) has the clocks and shadow memory, [locks.cpp](native/locks.cpp) has the lock graph, [instrument.cpp](native/instrument.cpp) decides what is checked and what counts as order, [il.cpp](native/il.cpp) reads and writes IL, and [profiler.cpp](native/profiler.cpp) talks to the runtime. [cli](cli) starts the program and prints the reports.
