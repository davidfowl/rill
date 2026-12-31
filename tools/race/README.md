# Race and deadlock detector for .NET

This runs a .NET program and reports its data races, much as `go run -race` does. It also reports [deadlocks](#deadlocks), which Go's doesn't. A data race is two threads touching the same memory, at least one of them writing, with nothing that orders one before the other.

It works on programs as they are. There is nothing to reference, no source change and no rewritten DLL on disk. A CLR profiler adds the checks while the program loads. Nothing in it knows about Rill, which is only [what it was tested on](#what-it-found).

It is a .NET tool. The package isn't on nuget.org yet, so [build it](#building) and install it from there:

```bash
dotnet tool install -g dotnet-race --prerelease --add-source tools/race/bin/packages
dotnet race path/to/app.dll args   # instead of: dotnet path/to/app.dll args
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
  Lock A is Bank.audit
  Lock B is an object of type Account

Thread 30680 (dotnet) took lock A:
  Bank.Close
      Bank.cs:15
and then lock B (account):
  Bank.Close
      Bank.cs:16

Thread 30688 took lock B (from):
  Bank.Transfer
      Bank.cs:7
and then lock A:
  Bank.Transfer
      Bank.cs:10
```

**Locks have names where the code gives them one**: a field, a property or method that returns it, an element of an array, or a type. The words in brackets are what the lock is called at that place, such as a parameter or `this`. If the code could mean one of several locks, as in `lock (first ? a : b)`, the report gives no name rather than a wrong one.

If threads really are waiting for each other, it says `DEADLOCK` within about a second. The program stays stuck, as it would without the tool. `--stop-on-deadlock` ends it, which is useful in CI.

It follows `lock`, `Monitor`, `Lock` and synchronized methods, the write and upgradeable read locks of `ReaderWriterLockSlim`, and cycles of up to five threads. It says nothing when a lock that both threads hold keeps them apart, when one side gives up after a while, as `TryEnter` can, or when a single thread uses both orders.

`Monitor.Wait` is easy to overlook. It lets go of its own lock only, keeps the others, and needs its own back before it returns. The report says so when that is one of the two steps.

**Blocking on a task or a thread counts too, once it happens.** This one gets stuck if the task starts before the lock is free:

```csharp
lock (gate) Load().Wait();   // and Load has a lock (gate) after an await
```

The tool reports it as a `DEADLOCK`, with both stacks. It follows `.Result`, `.Wait()`, `GetAwaiter().GetResult()`, `Task.WaitAll` and `Thread.Join`. The task that needs the lock can be far from the one you wait for: it goes through `await`, `Task.WhenAll`, `ContinueWith` and the task that `Task.Run` returns for an async method. A task that waits for itself is found as well.

The tradeoffs:
- **It has to happen.** For locks, a dangerous order is enough for a warning. For tasks and threads there is no such warning yet, so a run where the timing is lucky says nothing.
- **A wait that can end is never reported.** That is one with a time limit or a `CancellationToken`, or for `Task.WhenAny`.
- **It remembers about 4,000 links between tasks.** In a program that awaits a great deal at once, it can forget the one that matters and miss the deadlock.

**These can deadlock without a report:** semaphores, events, the read locks of `ReaderWriterLockSlim`, a `TaskCompletionSource` that nobody completes, a thread pool with no free threads, and a UI thread that blocks on a task which needs that thread to go on.

**A report may be impossible in practice.** Two orders that something else keeps apart, such as a startup phase that has ended, are still reported. Hide one with `--suppress`.

## Options

| Option | |
|---|---|
| `--delay[=N]` | Wait a little at about one check in N, near the end of locks and hand-overs. Finds races in windows a few instructions wide. Try `--delay=100` in a second run |
| `--suppress <file>` | Hide reports with a method or a named lock that matches a line of the file. `*` matches anything and `#` starts a comment |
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

This is the short version. [ARCHITECTURE.md](ARCHITECTURE.md) has the details.

1. **Every method is rewritten as its module loads.** The profiler adds a call before each read and write of a field, array element, static or pointer in your code. Framework code gets one only at its `Interlocked`, `Volatile` and `volatile` operations, because that is where order comes from. The ordinary collections and `StringBuilder` also get memory checks, so two threads using one `Dictionary` is a race in your code. ReadyToRun images are turned off, since precompiled code has no checks.
2. **Each thread keeps a vector clock.** Releasing a lock stores the thread's clock with the lock. Taking the lock merges it into the next thread's. An access is ordered before another if the second thread's clock has caught up with the first.
3. **Shadow memory remembers the last three accesses** to each 8 bytes, with the thread, its time, the bytes and the stack. A new access that overlaps an unordered one is a race, and both stacks are at hand. Go and C++'s ThreadSanitizer work the same way.

**For deadlocks** it keeps a graph of which lock was taken while holding which, with the thread and both stacks. A cycle is a possible deadlock. Twice a second it also looks for threads that haven't moved since the last look and wait for each other's locks. Unlike the memory history, the graph survives a garbage collection: the tool asks the runtime where each lock went.

### What counts as order

`lock`, `Monitor.Wait` and `Lock`; every `Interlocked` and `Volatile` operation and `volatile` field; starting and joining a thread; queueing work to the pool; every wait handle; and static constructors. The C library's `epoll`, `kqueue`, `eventfd` and socket functions, and on Windows Winsock, overlapped I/O and completion ports, count too when a program calls them itself. Tasks, `await`, channels, semaphores, timers and concurrent collections need no special case, because they are built from these.

**Sockets and files** are ordered as in Go: anything sent is before anything received later, on any socket. That is stronger than the truth and hides some races. `--no-socket-order` removes it, and may then report a hand-over that really went through a socket.

**On Windows, a call through an unmanaged function pointer** counts as sending and receiving, because parts of Winsock can only be called that way. That can also hide a race.

**An `Interlocked` update next to an ordinary write** of the same number is reported, because one of them can get lost. It says `Interlocked update` in place of read or write. For references it says nothing, since pools of objects do that on purpose.

**A read lock doesn't order readers with each other.** So two threads that write under the read lock of a `ReaderWriterLockSlim` are a race.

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
| Code from `DynamicMethod` and compiled expressions | It belongs to no module. Before .NET 10, that includes the locks it takes: races under them are right, but it can miss a deadlock |
| Order that isn't meant, such as two tasks that both got an id from one counter | An `Interlocked` operation orders threads whatever it is for |

**It says when it runs out of room.** After one of these, a line that starts with `race: something may be missed` appears once, because no reports no longer means much:

- a thread holds more than 32 locks
- more than 262,144 different orders of locks
- more than about a million different stacks
- too many reports waiting to be written
- a method of your program that the detector can't read
- a version of .NET that isn't tested, or has other names inside than expected

The rows in the table above are normal in any longer run, so they give no such line. `--verbose` prints numbers for some of them at the end.

**What it reports may be harmless.** A lazily set field that every thread would set to the same value is a data race and will be reported. Use `Volatile` to say that it is meant, or `--suppress`. Newtonsoft.Json has several of these, for example: a file with the line `Newtonsoft.Json.*` hides them. It does not understand a bare `Interlocked.MemoryBarrier`, so code ordered only by one is reported.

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

| | x64 | Arm64 | |
|---|---|---|---|
| Windows | Yes | Yes | |
| macOS | Yes | Yes | |
| Linux with glibc | Yes | Yes | glibc 2.28 or later, such as RHEL 8, Debian 10 and Ubuntu 20.04 |
| Linux with musl | Yes | Yes | Alpine. CI runs the test cases there but not Rill's suite |

There is no 32-bit version. CI builds the package on each of the eight, installs it and tests that.

**It works with .NET 8, 9, 10 and 11.** CI runs all of the cases on each, on every platform but Alpine, which has .NET 11 only. The detector relies on about 70 names inside the framework, and some differ between versions. On a version it doesn't know, it says so instead of giving wrong reports in silence. A future .NET will probably need a small change here.

**Windows x64 reads stacks in another way.** Elsewhere, compiled .NET code links its stack frames together, and the detector follows the links. On Windows x64 it doesn't, so the detector uses the unwind tables that Windows keeps for exceptions. They are slow to read, so each thread remembers the answer for each place in the code until the next garbage collection.

## Building

```bash
tools/race/build.sh   # the detector and the runner, in tools/race/bin
tools/race/pack.sh    # those, and the packages for this machine in tools/race/bin/packages
```

This needs clang, git and the .NET 11 SDK, and on Windows also Visual Studio's C++ tools and Git Bash. After `build.sh`, `dotnet tools/race/bin/race.dll path/to/app.dll` runs it without installing anything.

The interfaces it uses are declared in headers that no package ships. The build script fetches them from `dotnet/runtime` at a fixed tag. Set `RACE_RUNTIME_SOURCE` to use your own copy.

### The package

`dotnet-race` itself is a few KB and only names the others. The .NET SDK then downloads the one for the machine, such as `dotnet-race.linux-x64`. That one has the runner, compiled with native AOT, and the detector, a C++ library. It is about 2 MB on Linux x64.

**Native code costs a build on every platform**, since AOT can't compile for another operating system. In return the runner doesn't depend on which .NET is installed. Speed is not the reason: on Linux x64 the smallest program took 0.25 s with it and 0.28 s without, and the checks themselves are in the C++ library either way.

**Linux packages have to be built on an old Linux**, or they won't start on one. CI uses AlmaLinux 8 for glibc and Alpine for musl. [container.sh](tests/container.sh) does that for you in Docker:

```bash
docker run --rm -v "$PWD:/rill" almalinux:8 sh /rill/tools/race/tests/container.sh
```

## Tests

`tests/run.sh` runs 98 small programs, each three times. The 20 racy ones and the 32 that deadlock or could must be reported and the 46 correct ones must not, with and without delays. The correct ones cover each way to synchronize that is listed above. `tests/package.sh` does the same with the installed package. `tests/versions.sh` runs them on .NET 8, 9 and 10. To add a case, add a method to [Cases](tests/Cases/Program.cs).

`tests/fuzz.sh` tests the deadlock half with [random programs](tests/Fuzz/Program.cs). They take and leave locks in every way there is, with collections and exceptions in between, and write down what each thread did. A slow and simple search then says whether that could deadlock, and the detector must say the same. CI runs 80 of them on each platform. The same number always makes the same program, though threads that run at the same time can still take turns differently.

When this was new, it disagreed with the detector about half of the programs that could deadlock. The detector took a `TryEnter` without a limit for one that gives up, and didn't know that `Monitor.Wait` takes its lock again. The cases written for those also showed that a thread whose `Enter` was ended by `Thread.Interrupt` still counted as waiting, which could report a deadlock that wasn't there. All three are fixed.

Making the detector admit its limits found two more. A `ConcurrentDictionary` takes all of its locks each time it grows, up to 1,024, and a dozen large ones used up the room for everyone else's. And each `Task.Wait` that really waited left behind a lock that the thread seemed to hold forever, which hid deadlocks and could make one up. `run.sh` now checks that no lock is left over at the end.

### Other people's programs

Tests by the same author as the code share its blind spots, so two kinds of programs came from elsewhere.

**[SharpDetect](https://github.com/acizmarik/sharpdetect)** is another race and deadlock detector for .NET, also a CLR profiler. Its tests are 240 small programs that say in their name whether there is a race. The first run here gave 7 false races, and they led to most of the entries for older versions, `WaitAny`, abandoned mutexes and read locks. There are none now. 15 of the programs still get no report on .NET 10 where SharpDetect's authors expect one:

| Programs | Why |
|---:|---|
| 8 | They order threads in a way that SharpDetect doesn't follow, such as `Volatile` on an array element. This detector does, so to it they are correct |
| 3 | They collect garbage between the two accesses |
| 2 | An ordinary write to a flag that is read with `Volatile` |
| 1 | A `CompareExchange` that fails counts as order here |
| 1 | It needs a preview feature of .NET 10 |

**A web program** sends 900 requests, 24 at a time, through ASP.NET Core, Entity Framework Core, Dapper, Serilog, Polly, MediatR, AutoMapper, FluentValidation and Newtonsoft.Json. On each version of .NET the only races reported are in Newtonsoft.Json, which fills fields on demand without a lock. The run also found that .NET's dependency injection takes locks in code made at run time, which used to look like locks that were never let go of on .NET 8 and 9.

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

The code is in [native](native) and [cli](cli). [ARCHITECTURE.md](ARCHITECTURE.md) explains how it fits together and where to make a change.
