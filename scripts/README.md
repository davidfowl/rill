# Benchmark tools

Use C# file-based apps for new scripts. Run them from the repository root with the .NET 11 SDK. Keep the SDK build outside the measured interval. The existing Bash launchers coordinate processes and the Node reports validate archived measurements.

| App | Purpose | Example |
| --- | --- | --- |
| [Placement.cs](Placement.cs) | Read the Linux CPU mask and verify live worker and sender placement | `dotnet run --file scripts/Placement.cs -- cpus 4` |
| [BlindOrder.cs](BlindOrder.cs) | Draw a random salt and a balanced order for eight blind pairs | `dotnet run --file scripts/BlindOrder.cs` |
| [WakeTrace.cs](WakeTrace.cs) | Join client timestamps with Linux scheduler events and check time accounting | `dotnet run --file scripts/WakeTrace.cs -- check` |
| [ReceiveStudy.cs](ReceiveStudy.cs) | Compare worker-owned and connection-owned receive buffers with two CPUs per endpoint | [Build and run](../docs/receive-storage.md#reproduce) |
| [ReceiveReport.cs](ReceiveReport.cs) | Verify the blind controls, workload records and input replay | `dotnet run --file scripts/ReceiveReport.cs -- benchmarks/results/split-receive/local` |
| [Codegen.cs](Codegen.cs) | Inspect Native AOT and Rust binaries using GNU binutils | `dotnet run --file scripts/Codegen.cs -- tokio artifacts/tokio-cpu` |

For a live sample, build once before launching either process. Run the DLL during warm-up. For example, the scheduling comparison uses the following commands with the client PID, four pinned CPUs, scheduling policy and workload set by the launcher.

```sh
dotnet build scripts/Placement.cs -c Release -o artifacts/tools
dotnet artifacts/tools/Placement.dll check "$pid" "$cpus" "$profile" "$mode"
```

The Linux sampler reads `/proc` and uses `pgrep` to find the benchmark child. The `disjoint` and `slices` modes also check individual thread masks. The [blind baseline](blind-baseline.sh) records a commitment before each series and reveals the order only after timing. Preserve the recorded tool names and hashes when reproducing older results.
