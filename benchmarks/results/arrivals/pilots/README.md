# Linux x64 pacing pilots

These are exploratory runs on the same EPYC VM as the [three-round client study](../x64/manifest.txt). Use the controlled study for comparisons. The VM reported five logical CPUs, overlapping cache IDs and a four-CPU cgroup quota. All pilots used actual loopback TCP with the common Nettle build, Server GC for Rill, a timing wheel, FinishReadyBatch and reply reuse. Both workers shared CPUs 2 and 3. Each client thread was pinned to one CPU.

- `ws-pilot.csv` used the published [original generator](https://github.com/davidfowl/rill/commit/d76969d1f5c498394a592a9c1898e1000cf935ae), two senders on 0 and 1, and one process per setting. The first saturation trial overlapped separate correctness tests and accumulated 474 ms of cgroup throttling. That result is unsuitable for ranking.
- `window-pilot.csv` used the intermediate generator with partial refills enabled, before adding pooled batches. The third sender, when present, ran on CPU 4. These ten trials changed sender count, window size, refill size, rate or waiting strategy. Each setting was tested once.

In both files the client shuffles 4,096 sessions, verifies every update and lets four idle sessions expire. The `pacing`, `window`, `refill`, `senders` and `rate` columns record the settings. Timed trials ran for four seconds after two seconds of warm-up, then drained outstanding work.
