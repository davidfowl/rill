# How the race and deadlock detector works

This is for someone who wants to change the detector, or to know how far to trust it. The [README](README.md) covers how to use it, what it can miss and what it costs.

- [The parts](#the-parts)
- [From start to report](#from-start-to-report)
- [Rewriting code](#rewriting-code)
- [What orders threads](#what-orders-threads)
- [Finding a race](#finding-a-race)
- [Reading stacks](#reading-stacks)
- [Finding a deadlock](#finding-a-deadlock)
- [Garbage collections](#garbage-collections)
- [Reporting](#reporting)
- [Rules for code in a hook](#rules-for-code-in-a-hook)
- [Where to make a change](#where-to-make-a-change)
- [Related work](#related-work)

## The parts

There are two programs. The **runner** is a small C# program that starts yours and prints reports. The **detector** is a C++ library that the .NET runtime loads into your process as a profiler. They share only environment variables and a log file.

```mermaid
flowchart LR
    subgraph runner["Runner (C#, native AOT in the package)"]
        cli["Program.cs<br>options, exit code"]
        reports["Reports.cs, Symbols.cs<br>text, source lines, suppressions"]
    end
    subgraph process["Your process"]
        runtime[".NET runtime"]
        code["Your code and the framework,<br>rewritten to call hooks"]
        subgraph library["Detector (C++)"]
            profiler["profiler.cpp<br>callbacks"]
            instrument["instrument.cpp, rewriter.cpp<br>rewrite methods"]
            detector["detector.cpp<br>clocks, shadow memory"]
            locks["locks.cpp and others<br>locks, tasks, waits"]
            reporter["reports.cpp, symbols.cpp<br>reporter thread"]
        end
    end
    cli -- "environment variables" --> runtime
    runtime -- "module loaded, GC" --> profiler
    profiler --> instrument
    instrument -- "new IL" --> code
    code -- "hooks" --> detector
    code -- "hooks" --> locks
    detector -- "race" --> reporter
    locks -- "cycle" --> reporter
    reporter -- "log file" --> reports
```

The detector has four parts, and each only knows about the ones above it:

| Part | File | What it does |
|---|---|---|
| **Races**, nothing about .NET | [detector.cpp](native/detector.cpp) | Threads, clocks and memory |
| | [stacks.cpp](native/stacks.cpp) | Reads and keeps stacks |
| **Deadlocks**, nothing about .NET | [locks.cpp](native/locks.cpp) | Which thread holds and wants which lock |
| | [lock_order.cpp](native/lock_order.cpp) | The orders in which locks were taken |
| | [semaphores.cpp](native/semaphores.cpp) | Semaphores, mutexes and who holds them |
| | [stuck.cpp](native/stuck.cpp) | Looks for threads that wait for each other |
| **Rewriting** | [instrument.cpp](native/instrument.cpp) | Which modules and methods to change |
| | [edges.cpp](native/edges.cpp) | What orders threads in the framework. Most .NET knowledge is here |
| | [rewriter.cpp](native/rewriter.cpp), [edge_code.cpp](native/edge_code.cpp) | Adds the calls to one method: for what its code does, and for what the method means |
| | [evaluation.cpp](native/evaluation.cpp) | What is on the stack at each instruction |
| | [members.cpp](native/members.cpp), [metadata.cpp](native/metadata.cpp) | Looks up fields, methods and types |
| | [emit.h](native/emit.h) | Writes calls to hooks |
| | [il.cpp](native/il.cpp), [signatures.cpp](native/signatures.cpp), [bytes.h](native/bytes.h) | Reads and writes method bodies and signatures |
| **The process** | [profiler.cpp](native/profiler.cpp) | The runtime's callbacks |
| | [reports.cpp](native/reports.cpp) | The queue and the thread that writes reports |
| | [symbols.cpp](native/symbols.cpp) | Turns addresses into methods and places in them |

[platform.h](native/platform.h) has what differs between operating systems.

**Why C++ in a process that is already .NET?** The hooks run inside your threads, millions of times a second, at points where a garbage collection must not start. They can't allocate managed memory, take a managed lock or be rewritten themselves.

**How the C++ is kept safe.** A mistake here breaks somebody's program, so as much as possible is checked by a compiler or a library and not by care:

- **Bytes from a file are read with a `Reader`**, which can't go past the end. Types inside types are only followed 64 deep.
- **A hook can only be called with the arguments it has.** `Call<Arg::Object, Arg::Int>(to, HookLockTryFor)` makes the signature for the IL and compares it with the C++ function. If they differ, it doesn't compile. The letters in `edges` are checked in the build as well.
- **The compiler knows which lock guards what** (`GUARDED_BY` in [mutex.h](native/mutex.h)). Touching it without the lock is an error in the build.
- **The standard library checks indexes**, and ends the program if one is wrong. That is better than going on with the wrong memory. `Quick`, the path that most memory accesses take, is the exception: the checks made a loop that adds to a field over 40% slower. Its two indexes can't be wrong, as one is cut to the size of the table and the other is the thread's own number.
- **Nothing is destroyed when the program ends.** Its background threads still run then, and still call the hooks.

What is left is where C++ meets the runtime: hooks get plain addresses, stacks are read from memory, and the runtime's interfaces take pointers and sizes. `ComPtr` and `Metadata` wrap the last of these.

## From start to report

1. The runner sets `CORECLR_PROFILER_PATH` and the options (`RACE_*`), makes a temporary folder for logs, and starts the program. It also sets `DOTNET_gcConcurrent=0` and a 256 MB `DOTNET_GCgen0size`, unless you set the size. [Garbage collections](#garbage-collections) says why.
2. The runtime loads the detector. `Profiler::Initialize` asks for module loads and garbage collections, and turns off precompiled code. Every method is then compiled from IL that the detector has seen.
3. When a module loads, `Instrumenter` rewrites its methods before any of them runs.
4. The program runs and calls the hooks. A hook that finds a race copies it into a queue and returns.
5. A reporter thread names the methods and writes a line of JSON. The runner reads the file ten times a second, finds the source lines and prints the report.

Child processes inherit the environment, so each loads the detector too and writes its own log. The runner follows them all.

## Rewriting code

A read of a field such as `box.Value` is one instruction, `ldfld`. The detector puts this before it:

```text
dup                      // the object, once more
ldflda  Box::Value       // the address of the field in it
ldc.i8  <site>, conv.i   // where this is: module, method, IL offset, field, size
ldc.i8  <HookRead>, conv.i
calli   void (uint8&, native int)
ldfld   Box::Value       // the original
```

The hook's address is a constant in the code and is called directly, not through P/Invoke. A P/Invoke would let the garbage collector run during the call, and cost more.

**What gets which hooks:**

| Code | Memory | Atomics |
|---|---|---|
| Yours | Yes | Yes |
| The framework | Only collections and `StringBuilder` | Yes, except the types in `opaque` |

Copies, clears and fills are the exception: the framework methods behind them are always checked. Framework code that isn't checked can still touch your memory, and those accesses are missed.

The rewriter follows the type of each value on the IL stack (`Evaluation`). It needs that to keep a value in a temporary local while it calls a hook, and to tell a field of an object from a field of a struct that is only a copy.

**Most of the framework needs no change.** `HasAtomics` looks for that with one quick pass over a method's bytes, before anything is taken apart. It has to know everything that the rewriter reacts to in the framework, or a new kind of hook there never runs.

**Three rules keep the new code valid:**

- What runs on entry goes in `Method::entry`, not in front of the first instruction. A loop can go back to that one, and would run it again.
- A `tail.` call must be the last thing before `ret`, so it becomes an ordinary call if a hook comes after it (`NoTailCalls`). Very deep recursion that needs the tail call can then run out of stack.
- Code that is added goes in front of an instruction's prefixes (`Start`), never between them.

**What is left out on purpose** (`IsIgnored`): `readonly` fields, thread statics, the fields that the compiler makes up for async methods and cached delegates, and a few fields that collections create on demand.

**If a method can't be understood, it is left alone** and counted as failed. One access whose type isn't known is counted as skipped. `--verbose` prints both, so a gap shows. The same goes for a whole assembly that is damaged so that the runtime can't add signatures to it.

## What orders threads

A race is two accesses that nothing orders, so the detector has to know everything that does. Each case becomes one of two operations on a **key**, usually the address of an object:

- **Release:** what this thread did so far can be seen by whoever acquires the key later.
- **Acquire:** this thread sees what came before the releases of the key.

Three kinds of code do this:

1. **Atomics**, wherever they are: `Interlocked`, `Volatile` and `volatile` fields. The key is the address they use. Most of the framework is built on these, so tasks, channels, semaphores and concurrent collections need nothing more.
2. **Framework methods** where the order comes from the runtime or the system. They are in the `edges` table with a few letters for what to do on entry and exit. `Monitor.Enter`, for example, is `"L", "a0K"`: note that the thread wants the lock, then acquire argument 0 and note that it has it.
   Older versions of .NET keep some of these in native code, such as `Monitor.Exit` before .NET 10. There is nothing to rewrite in the method then, so the same letters go **around each call** to it (`AroundCall`), in the framework too. Code made at run time can't be rewritten at all, and its `Exit` goes unseen. So `Monitor` also notes who took each lock, and the next thread to take it is ordered after that one.
3. **System calls** in `systemCalls`. All sockets and files share one key, so anything sent is before anything received later. Functions that signal a Windows handle use the handle as the key.

**Too much order hides races, too little reports false ones.** The thread pool shows the balance. Its counters are atomics that all threads touch, so following them would order almost everything. Its types are therefore in `opaque`, and two entries in `edges` say what really matters: queueing an item is before running it.

Static constructors are special. The runtime makes other threads wait for one, but no code shows it. The end of a static constructor releases one shared clock, and a use of a static acquires it.

**An ordinary store of a reference counts too, but only when it matters.** .NET promises that whoever reads the reference sees the object as it was then. A release at every such store would cost far too much. The store is in shadow memory anyway, so when an atomic operation gets a reference (`HookAcquireReference`), or an ordinary read of one turns out to be a race, `Learn` takes the time of the thread that stored it. It takes that thread's clock as it is now, which is a little more than it should.

**The keys' clocks** are in a table of a million lists. Acquire is by far the most common operation, so it takes no lock. That works because nothing is ever removed from a list. A garbage collection empties them all at once, by changing the number that a list has to have to count, and the memory is used again from the start.

## Finding a race

This is the method of Go and ThreadSanitizer, with **vector clocks**. Each thread counts its own releases. Its clock is an array with the latest count it has seen from each thread. A release merges the thread's clock into the key's. An acquire merges the key's clock into the thread's.

```text
Thread 1                      Thread 2                 Thread 2's clock [T1, T2]
write x        (T1 is at 5)                            [0, 3]
release lock   (T1 goes to 6)
                              acquire lock             [5, 3]
                              write x                  5 <= 5: ordered, no race
```

Without the lock, thread 2 would still have 0 for thread 1. The earlier write was at 5, so nothing ordered the two. It is a race even if a second passed between them.

**Shadow memory** remembers who touched what. It is a hash table with an entry for each 8 bytes of memory in use:

| An entry, 64 bytes | |
|---|---|
| Tag | Which 8 bytes, and how many collections there had been |
| Lock | A spin lock |
| 3 cells | Thread and its count, which of the 8 bytes, read or write, and the stack |

For each access, `Touch`:

1. Returns at once if a cell shows that this thread already made such an access since it last released something. This is the common case, and it takes no lock and reads no stack.
2. Otherwise saves the stack and locks the entry.
3. Compares with each cell. It is a race if the bytes overlap, one of the two is a write, and this thread's clock hasn't reached the other's count.
4. Stores the access, over one that no longer adds anything if there is one, or else over the three in turn.

The table has 2 million entries and no overflow. Each 64 KB of memory has its entries next to each other, in the same order. Memory that is used together then has entries that are used together, which the CPU's caches need: with each word somewhere else, reading a large array was five times slower. Two words that map to the same entry replace each other, which can only lose a race and never make one up. A thread's own stack isn't checked.

**`--delay`** makes threads wait at random just before a release and at the first access after one. Those are the two moments when a hand-over that is slightly wrong shows.

## Reading stacks

A race is only useful with both stacks, and the earlier one has to be saved before anyone knows that it matters. So the stack is read on every access that gets past step 1 above. It has to be fast. The detector keeps up to 12 return addresses and stores each different stack once, in a table that refers to it by number.

**On Linux, macOS and Windows Arm64**, compiled .NET code keeps a chain of frame pointers. Reading a stack is a few loads.

**On Windows x64** there is no such chain. Windows has tables that say how to undo each method's frame, but reading them takes far longer than the rest of a hook. `FindUnwind` does it once for each return address and boils it down to three facts: where the caller's stack pointer is, whether that is counted from the stack or the frame pointer, and where the caller's frame pointer was saved. Each thread remembers up to 1,024 of these.

It reads the tables itself. `RtlVirtualUnwind` would do that too, but it also reads the stack without checking where, and not every return address is one. .NET replaces some for a while to stop a thread, and above the place where Windows interrupted a thread there is none at all. That happens each time a program uses a null reference. The stack ends there, so a race in a `catch` or a filter after that doesn't show the method that used the null.

Method names and lines are looked up only for stacks that are reported.

## Finding a deadlock

Two separate checks share the list of locks that each thread holds.

**A possible deadlock** comes from a graph. Its nodes are locks. There is an edge from A to B when a thread asked for B while holding A, with the thread, both stacks and all the locks it held. A cycle is reported if:

- each step is by a different thread, since one thread can't wait for itself, and
- no lock was held at two of the steps, since that one would keep the threads apart.

A thread that asks with a time limit gives up, so it adds no edge. `TryEnter` with a limit of -1 is not one of those. `Monitor.Wait` on A adds an edge from every other lock that the thread holds to A, because it has to take A again. Each thread remembers the orders that it has already added, so a repeated one doesn't take the graph's lock.

**A real deadlock** comes from looking at what threads wait for. The reporter thread does it about twice a second. It can't stop the threads, so what it sees may be a mix of different moments. That is why each thread has a number, `turn`, that changes whenever it starts or stops waiting. A cycle is reported only if every thread in it has the same `turn` at two looks in a row. None of them has moved in between, so none ever will.

This matters. With a pause added in the middle of each look, `clean-order-contention` was reported as stuck in 7 of 8 runs when one look was enough, and in none of 8 with two.

**Tasks and threads** are part of the second search only. A thread holds up each task that it runs, and the thread that it is, just as it holds up whoever wants its locks. An async method is run by a different thread after each `await`, and by none in between. So the detector also notes which task needs which other one (`Need`), and follows those from the task that is waited for until it finds one that a thread runs. Two things make this safe:
- **All of a task's needs have to end first**, so one that never does is enough. For `WhenAny` that isn't true, so it isn't noted.
- **Old notes do no harm.** They are only ever overwritten, but a task that has ended isn't run by any thread, so nothing comes of them. `FinishContinuations` is where a task stops being run. The thread can go on to other work inside the same call, and that no longer holds anyone up.

Tasks aren't in the graph of orders, because each one is a new object. That graph would grow with every task that takes a lock.

A thread in `Monitor.Wait` counts as waiting for the lock from the start, before anyone wakes it. That is right for a cycle: only a thread that has the lock can wake it, and that one is stuck.

**Semaphores** are the one kind of lock here that has no owner. `semaphores` holds those that start with a count of 1, and two facts about each: whether the thread that took it has released it (`returned`), and whether anyone else has (`shared`). A shared one is never a lock again. An order of locks needs `returned` as well, so a cycle that closes before that is looked at again on the first release. The list also has every `Mutex`, which does have an owner and so needs neither. That is how a wait on any other handle, such as an event, is told apart and ignored.

`SemaphoreSlim.Wait` takes a lock of its own and waits on it. That is nested in the wait for the semaphore, so it isn't followed.

**`WaitAsync`** needs someone else to hold the semaphore than a thread. That is the async method, and its task stands for it. It goes like this:

1. When `WaitAsync` gets the semaphore at once, the method may not have a task yet, since it gets one only when it first suspends. So the thread has it meanwhile (`claim`), with the method's place on the stack.
2. When a method suspends, its task takes over the claims from its own place on the stack and below (`HookSuspended`). Those below are from methods that it called and that have returned. Those above belong to its callers.
3. When `WaitAsync` has to wait, it returns a task (`Waiter`). The method that awaits it is noted, and has the semaphore once `Release` picks that waiter.
4. When a task ends and still has a semaphore, the task that awaits it has it from then on (`PassOn`). If nobody does yet, it's whoever reads the result (`HookTaskRead`).

If one of these can't be told, the semaphore's holder is `unknown`, and there is no report until someone takes it again.

The search for stuck threads then also starts from each suspended method that has a semaphore. Such a method is a step of its own, without a thread. That is how a cycle with no blocked thread is found.

The limit is the lock that guards all this. Programs where many threads await different semaphores all the time wait for it.

A lock call can also end with an exception, for example after `Thread.Interrupt`. The hook at its end doesn't run then, so the profiler's callback for a caught exception (`LockCallFailed`) says that the thread stopped asking.

The runtime's lock methods call each other. Only the outermost call counts, which is recognized by its place on the stack (`Nested`).

The limits are 32 locks held by a thread, five threads in a cycle of the graph, and 262,144 edges. Reaching the first or the last is reported (`Hit`). A cycle of more threads isn't noticed.

**Most new edges need no search.** The locks are kept in a line in which each one comes before those that were taken while it was held (`PutInLine`). A new edge that goes forward in the line can't close a cycle. One that goes backward moves only the locks between its two ends, and only if that isn't possible is there a cycle to look for. Without the line, 400 locks that were always taken in the same order kept the detector busy for minutes. The search itself stops after 20,000 steps, and says so, as other threads may be waiting for the graph's lock.

**Names.** Before a call that takes a lock, the rewriter adds one that says where the lock came from (`NameLock`): a field, a parameter, an element, and so on. It knows because `Evaluation` follows where each value on the IL stack came from, as well as its type. Where branches meet it forgets, since a wrong name is worse than none. The first lock method that is called picks the name up. The lock's type is read from the object itself, and names of local variables come from the PDB.

**A lock that is never let go of is a bug in `edges`.** The framework has more than one way to release a lock, and one that is missing there makes the thread hold it for good. That fills its 32 places and leads to orders that never happened. `--verbose` lists what is still held when the program ends.

`ConcurrentDictionary` is a special case. When it grows, it takes all of its locks in a row, always in the same order. Only the first is followed.

## Garbage collections

Objects move, and everything here is known by address. The two halves deal with that differently, at the callbacks around a collection, while all threads are stopped.

**Races: forget everything.** The number of collections is part of an entry's tag, so adding one empties the whole table at once. The keys' clocks go too. That is safe, because an order from before the collection only matters for accesses from before it. Races across a collection are lost, which is why the runner makes collections rare. It also turns off concurrent collection, which would reuse memory while threads run.

**Deadlocks: follow the locks.** The two orders of a deadlock can be minutes apart, so forgetting would miss most of them. Before a collection the detector asks the runtime for a weak handle to each lock in the graph. Afterwards it asks where each went, and drops the ones that are gone.

## Reporting

A hook can't ask the runtime for a method's name, so races and cycles go through a queue to the reporter thread. It turns each return address into a method and an IL offset. It then maps that offset back to the original one, since the rewritten method has more code in it.

**The framework is hidden unless your code is at fault.** Copying a span touches memory inside the framework on your behalf. The report skips such methods (`ForCaller`) until it reaches one of yours. If either side never does, the race is counted and only shown with `--framework`. A deadlock is shown if at least one of its stacks starts in your code.

**Code can go away.** A program can unload an assembly, and asking the runtime about its code after that can crash. So when an unload starts, the reporter writes what is queued and then looks up the names for every stack that has a frame in the assembly, as an order of locks may be reported much later (`Symbols::Retire`). The runtime waits for that. Those stacks also get new numbers from then on, since other code can come to the same place.

The same pair of places is reported once in a process, and the runner removes the ones that several processes report.

## Rules for code in a hook

A hook runs in the middle of someone's method. The thread counts as running managed code, so a collection has to wait for it.

- **Never call back into the runtime.** It could start a collection and wait for this very thread.
- **Don't block for long.** Any thread that wants a collection waits for you. The delays of `--delay` are at most 5 ms.
- **Take addresses as managed references.** `Arg::Address` in a call to the hook does that, so nothing that a hook is given moves during the call.
- **Mark a hook that reads the stack with `WALKED`,** and give it `FRAME`. Without that, the compiler can turn the last call into a jump and remove the frame that the walk starts from. That bug lost races on Arm64, and nothing else noticed.
- **Hold no detector lock while taking another**, except as the code already does. The detector doesn't check itself.

## Where to make a change

| To | Change |
|---|---|
| Fix a false report about framework code that synchronizes in its own way | `edges` in `edges.cpp` |
| Teach it a system call | `systemCalls` in `edges.cpp` |
| Stop following atomics that order too much | `opaque` in `edges.cpp` |
| Support another system | `platform.h` and a file like `platform_unix.cpp`, `build.sh`, and the list in `cli/race.csproj` |
| Support another .NET version | `tests/versions.sh`, then `edges`: an entry can be for some versions only. `LookAtRuntime` reports names that no longer exist. A method that is still there but no longer called shows up as false or missing reports |

**For a change to deadlocks, run `tests/fuzz.sh` with a few hundred programs.** It compares the detector with a separate and simpler answer, and finds what nobody thought of.

**For a change to the rewriter, run `tests/rewrite.sh` and `tests/damage.sh` with a few hundred programs.** A failure of the first prints the methods whose results differ.

**For any change to the C++, run `tests/native.sh`.** Its tests are the place for a mistake that depends on timing, since they can put a collection or another thread exactly where it does harm.

**For a change to a hook, run `tests/Speed` before and after.** `HookRead` and `HookWrite` first look for a repeated access without any call (`Quick`). Everything else is in functions of its own, to keep that path short.

**Add a case for each change** in [tests/Cases](tests/Cases/Program.cs), and check that it fails without the change. For a new kind of order that is a `clean-` case, which must stay silent. The `SetEvent` entry is an example of why: every existing case passed without it, because an event's reference count happened to order the same threads. `clean-registered-wait` is the case that needs it.

## Related work

**[SharpDetect](https://github.com/acizmarik/sharpdetect)** by Andrej Čižmárik is an open source race and deadlock detector for .NET, and also a CLR profiler. Its test programs helped here: running them led to fixes for older versions of .NET, `WaitAny`, abandoned mutexes and read locks. No code was taken from it.

The two make different choices. SharpDetect knows each synchronization type and orders threads by what that type means. This detector mostly follows the atomics inside those types. So SharpDetect finds races that an unrelated `Interlocked` hides here, and this one needs no entry for a type it has never heard of. SharpDetect watches fields, and this one watches memory, including arrays and spans.
