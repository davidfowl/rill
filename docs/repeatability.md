# How repeatable is the scheduled WebSocket test?

**Two runs verified 314,992 updates/s by cutoff, yet scheduled p99 differed by 3.82×.** Both used the same .NET 11 Native AOT binary on one Neoverse V3 runner. The [archived CSV](https://github.com/davidfowl/rill/blob/0fe4241308a4e3c3e688fc2076cf651d52e62f49/benchmarks/results/net11/arm64/pressure.csv) and the [checked-in CSV](../benchmarks/results/net11/arm64/pressure.csv) have the same Git blob. The [manifest](../benchmarks/results/net11/arm64/manifest.txt) identifies the measured source as `e57dc0e`.

## What changed between runs?

Each run offered 1,260,000 updates over four seconds. Run 1 verified 1,239,652 before cutoff and drained another 20,348. Runs 2 and 3 each had 32 left to drain. [All three runs and pairwise spreads](../benchmarks/results/net11/arm64/repeatability.md) include the entire drain for CPU and latency.

| Run | Scheduled p99 | Already ≥500 µs late at dispatch | Crossed 500 µs after dispatch | Total misses |
|---|---:|---:|---:|---:|
| 2 | 39,305 µs | 941,867 | 2,240 | 944,107 |
| 3 | 10,301 µs | 513,603 | 6,265 | 519,868 |

The difference in total misses was **424,239**. Run 2 had 428,264 more arrivals already late at dispatch and 4,025 fewer that crossed the threshold afterward. Dispatch delay p99 fell from 39,259 to 10,255 µs. Dispatch-to-verification p99 fell from 84 to 77 µs. The miss counts can be subtracted because each late dispatch guarantees a late verification. Percentiles may describe different updates.

The [sender](https://github.com/davidfowl/rill/blob/e57dc0eccb7b4e1129d8a9f3bea563e2973faf65/benchmarks/Rill.Benchmarks/RefreshLab.cs#L337-L424) timestamps dispatch before encoding. Each sender must verify the previous group of 16 before refilling its window. An earlier slow reply can delay the next dispatch, as can client work or scheduling. These numbers locate the delay without assigning a cause.

## How to check a comparison

The [blinded A/A control](../scripts/blind-baseline.sh) builds the historical source once. It runs eight consecutive pairs with four AB and four BA orders assigned at random. A and B use identical binaries. The runner records a commitment to the assignments before timing, then reveals them after recording the measurements. The historical results above come from three rounds of a six-server rotation. Their three overlapping pairs are descriptive.

For each pair, divide the absolute difference by the pair mean. Our working limits are 1% for verified throughput, 3% for server CPU per update and 10% for scheduled p99. For the fraction of arrivals taking at least 500 µs, use an absolute difference of one percentage point. These are measurement tolerances chosen after the historical trials and before the blinded control. They provide no confidence guarantee. If a metric exceeds its budget on identical builds, investigate the variation before attributing a change of that size to code.

Use Node 24 to regenerate the historical report. Add `--require-repeatable` for a nonzero exit when any pair exceeds a limit.

```sh
node scripts/repeatability.mjs benchmarks/results/net11/arm64
```

Run the control from a fresh checkout with the source history, four available logical CPUs on Linux x64 or Arm64, .NET 11, Node 24, GCC, pkg-config and Nettle development headers.

```sh
bash scripts/blind-baseline.sh
node scripts/blind-baseline-report.mjs artifacts/blind --require-repeatable
```

## Blinded rerun

The [first control](https://github.com/davidfowl/rill/actions/runs/52276487484) rebuilt the original source with the installed .NET 11 toolchain. Both labels ran the very same executable on a given host. The fresh executables differ from the historical binary. The Arm64 runner was a Neoverse N2. The original was a V3.

| Host | Pairs within all four budgets | Largest verified-rate difference | Largest CPU difference | Largest scheduled p99 difference | Largest late-share difference |
|---|---:|---:|---:|---:|---:|
| [Xeon 6975P-C](../benchmarks/results/blind/x64/summary.md) | 1/8 | 0.041% | 0.505% | 154.308% | 9.619 pp |
| [Neoverse N2](../benchmarks/results/blind/arm64/summary.md) | 4/8 | 5.810% | 3.733% | 17.844% | 0.002 pp |

Both calibrations failed. The N2 was overloaded. Almost every update missed the deadline, so the small spread in its late fraction says little about latency stability. On x64 the cutoff rate barely moved even when scheduled p99 varied widely.

The manual [control workflow](../.github/workflows/blind.yml) now fails on any out-of-budget pair by default and saves the complete measurements either way. For a candidate, first run this control at the same placement, load and build settings on the intended host. Check that the baseline sustains the offered rate. Fix an unstable test before ranking changes. Then interleave baseline and candidate in fresh randomized pairs, keep the labels hidden through scoring and confirm on a second rotation. A stable control alone cannot establish a win.

## Calibrate a new revision

Choose `current` in the workflow, or use these commands in a clean checkout. The driver archives committed HEAD and keeps the original 315K/s offer, CPU layout, four-second warm-up and four-second measurement. The strict check now also requires at least 99% of offered updates to be verified by cutoff in every trial. This delivery floor is a calibration rule. It prevents a consistently overloaded baseline from qualifying.

```sh
bash scripts/blind-baseline.sh --current
node scripts/blind-baseline-report.mjs artifacts/blind-current --require-repeatable
```

The [fresh control](https://github.com/davidfowl/rill/actions/runs/52283645188) tested [a4b140d](https://github.com/davidfowl/rill/commit/a4b140d612d70d8b5bdc16ace3488c2e99b115fe). Both runners failed. On the Neoverse V3, runs 3 and 4 each verified 314,992.25 updates/s and reported 4.516 µs of server CPU per update. Scheduled p99 was 2,096 versus 1,212 µs. The original screenshot and this run share a CPU model, not a build or a reserved machine.

| Host | Pairs within variation limits | Trials above delivery floor | Median verified/s | Server µs/update | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|
| [Neoverse V3](../benchmarks/results/refill/arm64/summary.md) | 1/8 | 16/16 | 314,992.25 | 4.54 | 1,780.5 |
| [EPYC 9V45](../benchmarks/results/refill/x64/summary.md) | 3/8 | 0/16 | 195,249.25 | 8.12 | 2,386,100 |

A [local control](../benchmarks/results/refill/local/summary.md) then tested [08c9534](https://github.com/davidfowl/rill/commit/08c9534ede2a79ca9d16bf0db183ea36f05a2b12) on an EPYC 9V74 guest with four CPUs of quota. No pair met every spread limit and no trial reached the delivery floor. Median throughput was 226,049.375 verified updates/s at 5.84 µs of server CPU and 1,633,900 µs scheduled p99. At 315K/s the [instrumented client](../benchmarks/results/refill/local/refills.md) spent over 99.7% of sender wall time inside groups, including waits. The host and build both changed, so this run cannot isolate the effect of the monitoring changes.

A [second local control](../benchmarks/results/refill/cloud-x64/summary.md) tested [fec8b97](https://github.com/davidfowl/rill/commit/fec8b97cca6382f04de0a845ab09d868fdb70381) on a four-CPU KVM guest reporting a 2.1 GHz Xeon. One of eight pairs met every spread limit and no trial reached the delivery floor. Median throughput was 186,819 verified updates/s at 7.76 µs of server CPU and 2,768,450 µs scheduled p99. The verified rate fell from 202,365 in run 1 to 141,402 in run 15, so the host itself drifted during the control. The client spent 8.71–10.95 µs per update against the 6.35 µs that two CPUs allow. In the [instrumented runs](../benchmarks/results/refill/cloud-x64/refills.md) the three 150K/s trials delivered the offer with scheduled p99s of 29,495, 55,869 and 69,055 µs. This guest has no spare CPUs for extra senders, so it cannot test client headroom at a fixed server placement.

The [hosted control](https://github.com/davidfowl/rill/actions/runs/52352358503) for the same revision failed on both runners. Neither delivered 99% of the offer in any trial.

| Host | Pairs within variation limits | Trials above delivery floor | Median verified/s | Server µs/update | Client µs/update | Scheduled p99 µs |
|---|---:|---:|---:|---:|---:|---:|
| [EPYC 9V74](../benchmarks/results/refill/fec8b97-x64/summary.md) | 1/8 | 0/16 | 167,904.125 | 9.59 | 10.35–10.93 | 3,455,300 |
| [Neoverse N2](../benchmarks/results/refill/fec8b97-arm64/summary.md) | 1/8 | 0/16 | 218,979.375 | 7.16 | 7.23–8.61 | 1,719,450 |

Server and client CPU together cost about 20 µs per update on the EPYC and 15 µs on the N2. At 315K/s that needs roughly 6.3 and 4.7 logical CPUs, above the four these runners expose. The three 150K/s diagnostics delivered the offer on both, with scheduled p99 of 21,816–55,030 µs on the [EPYC](../benchmarks/results/refill/fec8b97-x64/refills.md) and 2,141–8,577 µs on the [N2](../benchmarks/results/refill/fec8b97-arm64/refills.md). Giving senders more CPUs while the server keeps its two requires a host with more than four.

### Does a third or fourth sender CPU restore delivery?

The [headroom launcher](../scripts/Headroom.cs) keeps two pinned workers on the control's server CPUs and the control's two senders on theirs. It adds a third and a fourth sender on further CPUs. Every sender is pinned alone and its mask is checked during warm-up. Each sender count runs four rounds at 315K/s with and without 1 µs of extra sender CPU per update. The order alternates between rounds. Senders sleep until a group is due with 1 ns of timer slack, which the work accounting requires. The control spins. Compare sender counts within this study.

The report recomputes file hashes, reconciles lane counters with process totals and checks placement for every trial. It prints verified rate, CPU on both sides, dispatch and scheduled p99 and the late share, with the range across the four trials. A sender count qualifies only if all eight trials deliver 99% of the offer by cutoff.

This needs at least five allowed CPUs, six for both extra senders. It is **unmeasured**. On the four-CPU guest the two-sender smoke layout verified a median 180,988.5 updates/s plain and 163,563.875 with 1,033.3 ns of measured extra work. Run the [workflow](../.github/workflows/headroom.yml) on a larger runner, or build as that workflow does and then:

```sh
dotnet artifacts/tools/Headroom.dll run artifacts/headroom
dotnet artifacts/tools/Headroom.dll report artifacts/headroom --require-headroom
```

### Was the next update already late when the previous group finished?

After hashing the control results and revealing the key, the script builds a separate client with `RILL_REFILL_TRACE`. The server executable stays fixed. Each sender verifies in FIFO order and empties its window before claiming more work. For each missed deadline, the [probe](../benchmarks/Rill.Benchmarks/RefillTrace.cs) finds the first timestamp at least 500 µs past that update's intended arrival. It uses the start and finish of the previous group on that sender, the first active send of this group, the update's own dispatch and its verification. Each miss enters one category. A [second check](../scripts/refill-report.mjs) reconciles both lanes with the independent dispatch and scheduled histograms.

In three [V3 diagnostic runs](../benchmarks/results/refill/arm64/refills.md) at 315K/s, **199,546 of 215,112 misses (92.8%)** were late by the previous group's final verification. Of those, 183,413 were late by its first dispatch. At 150K/s, the three scheduled p99s were 187, 192 and 192 µs. On the [EPYC](../benchmarks/results/refill/x64/refills.md), group wall time occupied over 99.9% of both lanes at 315K/s, including waits. Even the 150K/s control missed 500 µs p99.

Waiting for an older response, a sender being descheduled and a slow send can all delay later groups. The timing boundaries identify accumulated backlog without determining which side caused it. Independent client headroom at 315K/s remains unproven.

## What if one reply is known to be slow?

The [independent reply experiment](independent-replies.md) holds selected updates for at least 2 ms and checks whether other sessions can make progress. This placement pairs four senders with four workers. Use `bash scripts/blind-baseline.sh --paired` for the full FIFO client and `--paired-ready` for the epoll client. Each control runs its own eight pairs, using the same variation limits and 99% delivery floor as the isolated test. An isolated calibration cannot qualify a shared-CPU run.
