#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
: "${TLA_JAR:?Set TLA_JAR to the absolute path of tla2tools.jar}"
out=${MODEL_RESULTS:-artifacts/tlc}
mkdir -p "$out"
for config in Steal Level; do
  java -XX:+UseParallelGC -Xmx1g -cp "$TLA_JAR" tlc2.TLC -workers 2 -cleanup \
    -metadir "$out/$config" -config "model/$config.cfg" model/Rill.tla | tee "$out/$config.log"
done

# A negative control. Dropping a wake during a stolen turn must strand a
# ready timer. Operate on an isolated copy so the checked spec stays intact.
mkdir -p "$out/negative"
sed 's/phase\x27 = \[phase EXCEPT !\[1\] = "repeat"\]/phase\x27 = phase/' model/Rill.tla > "$out/negative/Rill.tla"
cp model/Steal.cfg "$out/negative/"
(
  cd "$out/negative"
  if java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 1 \
    -metadir states -cleanup -config Steal.cfg Rill.tla >counterexample.log 2>&1; then
    echo "The deliberately broken timer handoff passed unexpectedly" >&2
    exit 1
  fi
  grep -F 'Invariant TimerSafety is violated' counterexample.log
  echo "Negative control detected a lost wake"
)

# Ignore the pending timer when retaining a persistent watch. The shortcut
# must no longer be equivalent to publishing a wait.
mkdir -p "$out/read-negative"
sed '/^KeepRead(w) ==/,/^$/ { /~hint/d; }' model/Rill.tla > "$out/read-negative/Rill.tla"
cp model/Level.cfg "$out/read-negative/"
(
  cd "$out/read-negative"
  if java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 1 \
    -metadir states -cleanup -config Level.cfg Rill.tla >counterexample.log 2>&1; then
    echo "The deliberately lost read wake passed unexpectedly" >&2
    exit 1
  fi
  grep -E '(Invariant TimerSafety|Action property ReadRefinement) is violated' counterexample.log
  echo "Negative control detected a retained watch with pending timer"
)

# Proposed TX lifetime. Returning a block at final acceptance (or abort)
# while a kernel hold survives must fail the same safety invariant.
java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 2 -cleanup \
  -metadir "$out/TxLease" -config model/TxLease.cfg model/TxLease.tla | tee "$out/TxLease.log"
sed 's/UnsafeReuse = FALSE/UnsafeReuse = TRUE/' model/TxLease.cfg > "$out/negative/TxLease.cfg"
if java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
    -metadir "$out/negative/tx" -config "$out/negative/TxLease.cfg" model/TxLease.tla \
    > "$out/negative/recycle.log" 2>&1; then
  echo "The deliberately broken TX release passed unexpectedly" >&2
  exit 1
fi
grep -F 'Invariant LeaseSafety is violated' "$out/negative/recycle.log"
echo "Negative control detected reuse with a live kernel reference"

# A partial input must move to its connection before the worker picks up
# another stream. Leaving the same array in both locations must fail.
java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 2 -cleanup \
  -metadir "$out/InputLease" -config model/InputLease.cfg model/InputLease.tla | tee "$out/InputLease.log"
sed 's/UnsafeRetain = FALSE/UnsafeRetain = TRUE/' model/InputLease.cfg > "$out/negative/InputLease.cfg"
if java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
    -metadir "$out/negative/input" -config "$out/negative/InputLease.cfg" model/InputLease.tla \
    > "$out/negative/retain.log" 2>&1; then
  echo "The deliberately broken receive handoff passed unexpectedly" >&2
  exit 1
fi
grep -F 'Invariant InputSafety is violated' "$out/negative/retain.log"
echo "Negative control detected a worker retaining a published array"

# The client must release credit only after checking the peer's state,
# and publish even a short final group. Test both broken versions.
java -XX:+UseParallelGC -Xmx512m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/SplitSender" -config model/SplitSender.cfg model/SplitSender.tla | tee "$out/SplitSender.log"
for bug in EarlyRelease LoseTail; do
  sed "s/$bug = FALSE/$bug = TRUE/" model/SplitSender.cfg > "$out/negative/$bug.cfg"
  if java -XX:+UseParallelGC -Xmx512m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/SplitSender.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "Split sender passed unexpectedly with $bug" >&2
    exit 1
  fi
done
grep -F 'Invariant LiveSlots is violated' "$out/negative/EarlyRelease.log"
grep -F 'Deadlock reached' "$out/negative/LoseTail.log"
echo "Negative controls detected early credit release and an unpublished tail"

# A sleeping sender's view of the next arrival may go stale.
java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/DueArrival" -config model/DueArrival.cfg model/DueArrival.tla | tee "$out/DueArrival.log"
for bug in IgnoreRace ReleaseFirst; do
  sed "s/$bug = FALSE/$bug = TRUE/" model/DueArrival.cfg > "$out/negative/$bug.cfg"
  if java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/DueArrival.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "Arrival claims passed unexpectedly with $bug" >&2
    exit 1
  fi
  grep -F 'Invariant DueOnce is violated' "$out/negative/$bug.log"
done

java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/IdleWake" -config model/IdleWake.cfg model/IdleWake.tla | tee "$out/IdleWake.log"
sed 's/ClearLate = FALSE/ClearLate = TRUE/' model/IdleWake.cfg > "$out/negative/IdleWake.cfg"
if java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
    -metadir "$out/negative/idle" -config "$out/negative/IdleWake.cfg" model/IdleWake.tla \
    > "$out/negative/idle.log" 2>&1; then
  echo "Late wake reset passed unexpectedly" >&2
  exit 1
fi
grep -F 'Invariant NoLostWake is violated' "$out/negative/idle.log"
echo "Negative control detected a producer coalescing into a consumed wake"

# One epoll driver, one possible monitor waiter. Exercise both sides of
# the timer wake race and publication of a foreign event after the syscall.
java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/PairedPoll" -config model/PairedPoll.cfg model/PairedPoll.tla | tee "$out/PairedPoll.log"
for bug in LosePulse LoseLatch LoseBatch; do
  sed "s/$bug = FALSE/$bug = TRUE/" model/PairedPoll.cfg > "$out/negative/$bug.cfg"
  if java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/PairedPoll.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "Paired poller passed unexpectedly with $bug" >&2
    exit 1
  fi
  grep -E 'Invariant (NoStrandedPeer|NoLostWake) is violated' "$out/negative/$bug.log"
done

# A later admission or yield cannot run ahead of a ready prefix.
java -XX:+UseParallelGC -Xmx512m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/ReadyPrefix" -config model/ReadyPrefix.cfg model/ReadyPrefix.tla | tee "$out/ReadyPrefix.log"
for bug in TailFirst LoseTerminal; do
  sed "s/$bug = FALSE/$bug = TRUE/" model/ReadyPrefix.cfg > "$out/negative/$bug.cfg"
  if java -XX:+UseParallelGC -Xmx512m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/ReadyPrefix.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "Ready prefix passed unexpectedly with $bug" >&2
    exit 1
  fi
  grep -F 'Invariant Equivalent is violated' "$out/negative/$bug.log"
done

# Only the target completion can relinquish an outstanding kernel reference.
java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/Completion" -config model/Completion.cfg model/Completion.tla | tee "$out/Completion.log"
for bug in AckReleases IgnoreToken; do
  sed "s/$bug = FALSE/$bug = TRUE/" model/Completion.cfg > "$out/negative/$bug.cfg"
  if java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/Completion.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "Completion ownership passed unexpectedly with $bug" >&2
    exit 1
  fi
  grep -F 'Invariant CellSafety is violated' "$out/negative/$bug.log"
done

# Retrying a partial batch must retain accepted reads and their descriptors.
java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
  -metadir "$out/ReceiveBatch" -config model/ReceiveBatch.cfg model/ReceiveBatch.tla | tee "$out/ReceiveBatch.log"
for bug in Replay DropPrefix EarlyClose; do
  sed "s/$bug = FALSE/$bug = TRUE/" model/ReceiveBatch.cfg > "$out/negative/$bug.cfg"
  if java -Xmx256m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/ReceiveBatch.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "ReceiveBatch ownership passed unexpectedly with $bug" >&2
    exit 1
  fi
  grep -F 'Invariant Ownership is violated' "$out/negative/$bug.log"
done

# Senders on any thread share a socket with the worker. Two of the broken versions read the
# owner after leaving the lock.
java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 2 -cleanup \
  -metadir "$out/ConnectionOutput" -config model/ConnectionOutput.cfg model/ConnectionOutput.tla | tee "$out/ConnectionOutput.log"
for control in StaleSend:OneWriter StaleClose:CompleteClose NoCloseWait:SocketAlive LostTail:NotStranded EarlyOwner:OneWriter; do
  bug=${control%:*}
  sed "s/$bug = FALSE/$bug = TRUE/" model/ConnectionOutput.cfg > "$out/negative/$bug.cfg"
  if java -XX:+UseParallelGC -Xmx768m -cp "$TLA_JAR" tlc2.TLC -workers 1 -cleanup \
      -metadir "$out/negative/$bug" -config "$out/negative/$bug.cfg" model/ConnectionOutput.tla \
      > "$out/negative/$bug.log" 2>&1; then
    echo "Connection output passed unexpectedly with $bug" >&2
    exit 1
  fi
  grep -F "Invariant ${control#*:} is violated" "$out/negative/$bug.log"
done
