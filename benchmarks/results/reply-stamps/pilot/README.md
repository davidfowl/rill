# Pilot on a five-vCPU Linux guest

[Sender trials](control.csv) · [Receive timestamp trials](probe.csv) · [Counters](counters.txt) · [Binary hashes](binaries.sha256)

These exploratory trials preceded the [controlled rotation](../../../../docs/reply-stamps.md). The first six binary hashes match the [input study](../../input/local/manifest.txt), including the baseline Native AOT server. Each process started with 4,096 sessions, a three-second idle timer, a two-second warm-up and four seconds of scheduled arrivals. The client used buffered masks, one nanosecond of timer slack, pooled sleeping reservations, a paced primer, FIFO checks and 16 positions per refill.

## Does another sender help?

Two workers on CPUs 1 and 3 served shuffled connections under SCHED_OTHER. The client ran on CPUs 0 and 2, then 0, 2 and 4. The second round reversed the order. The guest had four CPU equivalents of quota. No trial reported cgroup throttling.

At 315K/s, two senders verified 207.35K/s and 203.89K/s by cutoff. Three verified 236.26K/s and 227.25K/s. At 150K/s all four trials verified approximately 149.99K/s. Even there, scheduled p99 ranged from 5.072 to 22.835 ms. A third sender changes both the number of runnable threads and the total number of positions in flight. The comparison cannot isolate either effect.

## Where was the reply?

The first three probe trials paired four senders and workers on CPUs 0 through 3 under SCHED_BATCH. Each sender drained all 16 slots. The last two paired two senders with two workers on the separate CPU sets above under SCHED_OTHER. Each sender used 24 slots and refilled 16. This was an instrumentation check. Placement and window changed together.

The preliminary client used the same Linux clock conversion and first-reply hold as the [measurement revision](https://github.com/davidfowl/rill/commit/8e8c4ec6d3a644acb0d45b71056ae78ea5ef9537). In these five logs the last three RX fields are p99 bracket width in whole microseconds, maximum bracket width in whole microseconds and common offset interval width in nanoseconds. The final client instead accumulates total and maximum bracket width in nanoseconds. File labels in the counters identify the corresponding placement, engine, round and offer.
