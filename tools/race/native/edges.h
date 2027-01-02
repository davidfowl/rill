// What the detector has to know about .NET's own methods.
#pragma once
#include "signatures.h"

namespace race
{
// What a method means to the detector beyond the code in it. The framework's
// own locks are mostly built on Interlocked and need nothing here. These are
// the places where it relies on the runtime or the OS, or where following its
// internals would order threads that aren't ordered.
//
// What to do on entry and exit is a string of letters. A digit says which argument
// of the method a letter is about, and "the result" is what the method returns.
//
// Order between threads:
//   r a   release/acquire the object in argument _
//   R A   the same for the handle or address in argument _
//   E     acquire the object that argument _ points to
//   i t   acquire argument 0 if the result is true/acquire the result
//   o s   a wait is over: for the handle in argument _/for one of the span of them in 0
//   e     this thread ends
//   h H   took the monitor in 0, if the bool that the last argument points to is true/is about to let go of it
//   j J   took the write lock/upgradeable read lock of the ReaderWriterLockSlim in 0, if the result is true
//   q Q   about to let go of its read lock/upgradeable read lock
//   f m   memory was freed/allocated
//   c     copies memory from 1 to 0
//   z Z   clears the memory in 0: as many bytes as 1/as many references
//   F B   fills the memory in 0: with as many T as 1/with as many bytes as 2
//   ( )   stop and resume following all this
//
// Locks, for deadlocks:
//   L T   about to wait for/try the lock in 0
//   N     one of the two: argument 1 is a number of milliseconds, or -1 for no limit
//   K k   got it/got it if the result is true
//   b     as i and k, but the result is in the bool that the last argument points to
//   U     let go of it
//   W w   before and after Monitor.Wait
//   x X   stop and resume following locks
//
// Semaphores and mutexes:
//   O v   made a semaphore with the count in 1/a mutex
//   S M   about to wait for the semaphore/wait handle in 0, for the milliseconds in 1, or for S until cancelled by 2
//   u !   about to release 1 of it/released it
//   l g   about to call WaitAsync/the task that it returns says if it got it
//   + -   the task that is the result/in 1 waits in line/no longer does
//
// Tasks and threads that wait for each other:
//   [ ]   starts and stops running the task in argument _
//   {     starts running the one that argument _ points to
//   D     the task in argument _ waits for the one in argument _
//   d     the async method in 1 awaits the task in 0
//   C     the task in 1 waits for the one in 0, unless cancelled by 3
//   P     about to join the thread in 0
//   Y V y about to wait for tasks, for the milliseconds in 1 or until cancelled by 2/argument 0 is one/no longer waits
//   G     as Y, but the promise in 0 waits for them
//   > <   the result is the task of a method that suspends/the task in 0 has ended
//   =     the caller gets the result of the task in 0
struct Edge
{
    std::string_view type, method;
    int parameters;
    std::string_view entry, exit;
    int from = 0, to = 99;  // major versions of .NET
    bool optional = false;  // not on every system
    bool callers = false;   // put it where the method is called, though it has IL

    bool Applies(int version) const { return version >= from && version <= to; }
    // Which of the methods with this name and number of parameters is meant.
    bool Describes(const MethodSig& method) const;
};
std::span<const Edge> Edges();

bool IsOpaque(std::string_view type); // its atomics aren't followed

// What a function of the operating system does.
constexpr int kSends = 1, kReceives = 2, kBoth = 3, // on a file or socket
    kSignals = 4;                                   // the handle in argument 0
int SystemCallDoes(std::string_view name);          // 0 if that says nothing

// What is known about the version of .NET that runs, once its core library has loaded.
struct Runtime
{
    int version = 11;
    std::unordered_set<const Edge*> native; // whose methods have no IL, or are followed where they're called
    std::string folder;                     // of the framework
};
}
