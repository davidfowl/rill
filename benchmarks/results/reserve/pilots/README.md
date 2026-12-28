# Choosing a group size

These 23 exploratory Rill trials ran on the same [local EPYC](../epyc/manifest.txt) before the three-round rotation. They are excluded from the reported comparisons. Each pilot used 4,096 paired connections with a three-second timeout, buffered masks and a paced primer, two seconds of warm-up, four timed seconds and Linux SCHED_BATCH. The two CPU lists use `+` as the separator.

The first eleven rows of [pressure.csv](pressure.csv) used the [original generator](https://github.com/davidfowl/rill/commit/93c0933aae96893e2305ba1f8b4b061305707ceb). They varied the window, refill count, arrival assignment and CPU layout. One pooled 16-position group with full refills reached 424 µs scheduled p99 at 315K/s. Both smaller and larger groups missed that target in their first trials.

The remaining twelve rows have [sender counters](lanes.csv) from the updated client. Full 16-position groups with pooled spinning recorded both 385 µs and 4,581 µs at 315K/s. The [formal trials](../epyc/summary.md) kept the 16-position window, changed one scheduling choice at a time in the paired layouts and rotated three servers. The separate layouts used six servers.
