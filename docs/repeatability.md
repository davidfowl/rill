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

Run the control from a fresh checkout with the source history, four available logical CPUs on Linux x64 or Arm64, .NET 11, Node 24, Python 3, GCC, pkg-config and Nettle development headers.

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
