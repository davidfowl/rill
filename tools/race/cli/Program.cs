using System.Diagnostics;
using System.Runtime.InteropServices;
using RaceDetector;

const string Usage = """
    Runs a .NET program and reports its data races and deadlocks.

    usage: race [options] <app.dll | command> [arguments]

      --delay[=N]          wait a little at about one hook in N (default 1000), so
                           that threads meet in ways they rarely would
      --suppress <file>    hide races with a method that matches a line of the file
      --include <names>    also check these assemblies, which look like framework
      --exclude <names>    don't check these assemblies
      --no-socket-order    don't assume that what is sent on any file or socket is
                           ordered before what is received later
      --no-deadlocks       only look for races
      --stop-on-deadlock   end the program when threads wait for each other forever
      --framework          also report races inside the framework
      --exit-code <n>      when there is a report and the program itself succeeds
                           (default 66)
      --json <file>        also write the raw reports there
      --verbose            print what was instrumented

    Names are assembly names separated by commas, and may end with *.
    """;

var environment = new Dictionary<string, string>();
string? suppressions = null, json = null;
int exitCode = 66, next = 0;
bool verbose = false, stop = false;

try
{
    for (; next < args.Length && args[next].StartsWith('-'); next++)
    {
        string option = args[next];
        if (option == "--") { next++; break; }
        if (option == "--delay") environment["RACE_DELAY"] = "1000";
        else if (option.StartsWith("--delay=")) environment["RACE_DELAY"] = int.Parse(option[8..]).ToString();
        else if (option == "--suppress") suppressions = args[++next];
        else if (option == "--include") environment["RACE_INCLUDE"] = args[++next];
        else if (option == "--exclude") environment["RACE_EXCLUDE"] = args[++next];
        else if (option == "--no-socket-order") environment["RACE_IGNORE_SOCKETS"] = "1";
        else if (option == "--no-deadlocks") environment["RACE_NO_DEADLOCKS"] = "1";
        else if (option == "--stop-on-deadlock") stop = true;
        else if (option == "--framework") environment["RACE_FRAMEWORK"] = "1";
        else if (option == "--exit-code") exitCode = int.Parse(args[++next]);
        else if (option == "--json") json = args[++next];
        else if (option == "--verbose") { verbose = true; environment["RACE_VERBOSE"] = "1"; }
        else return Fail(option is "--help" or "-h" ? null : $"unknown option {option}");
    }
}
catch (Exception e) when (e is IndexOutOfRangeException or FormatException)
{
    return Fail($"{args[Math.Min(next, args.Length) - 1]} needs a value");
}
if (next >= args.Length) return Fail("nothing to run");

string library = Path.Combine(AppContext.BaseDirectory,
    OperatingSystem.IsMacOS() ? "librace.dylib" : OperatingSystem.IsWindows() ? "librace.dll" : "librace.so");
if (!File.Exists(library)) return Fail($"{library} is missing");

string folder = Directory.CreateTempSubdirectory("race-").FullName;
environment["RACE_LOG"] = Path.Combine(folder, "log");
environment["CORECLR_ENABLE_PROFILING"] = "1";
environment["CORECLR_PROFILER"] = "{6B1B3D6C-6B0F-4C39-9C8B-0C5B6D1C7A52}";
environment["CORECLR_PROFILER_PATH"] = library;
// A GC forgets the accesses before it, so there should be few: 256 MB apart.
// A concurrent one would reuse memory while the program runs.
environment["DOTNET_gcConcurrent"] = "0";
if (Environment.GetEnvironmentVariable("DOTNET_GCgen0size") is null) environment["DOTNET_GCgen0size"] = "10000000";

string command = args[next++];
var start = new ProcessStartInfo { UseShellExecute = false };
if (command.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
{
    // The one that runs this, if any does: the tool can be native code.
    start.FileName = Environment.ProcessPath is { } host && Path.GetFileNameWithoutExtension(host) == "dotnet" ? host
        : Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } sdk ? sdk : "dotnet";
    start.ArgumentList.Add(command);
}
else start.FileName = command;
foreach (string argument in args.AsSpan(next)) start.ArgumentList.Add(argument);
foreach (var (name, value) in environment) start.Environment[name] = value;

var reports = new Reports(folder, suppressions, json);
Console.CancelKeyPress += (_, e) => e.Cancel = true; // the program gets it too, and we report after it ends
using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => context.Cancel = true);

Process process;
try { process = Process.Start(start)!; }
catch (System.ComponentModel.Win32Exception e) { return Fail($"can't run {start.FileName}: {e.Message}"); }

bool stopped = false;
while (!process.WaitForExit(100))
{
    reports.Read();
    if (!stop || !reports.Stuck || stopped) continue;
    process.Kill(entireProcessTree: true);
    stopped = true;
}
reports.Read();
try { Directory.Delete(folder, recursive: true); }
catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // a process it started still runs

if (!reports.Started)
    Console.Error.WriteLine("race: the detector never started. Is this a .NET program, and not native AOT?");
if (reports.Count > 0)
    Console.Error.WriteLine($"Found {reports.Count} data race{(reports.Count == 1 ? "" : "s")}.");
if (reports.Deadlocks > 0)
    Console.Error.WriteLine($"Found {reports.Deadlocks} {(reports.Stuck ? "" : "possible ")}deadlock{(reports.Deadlocks == 1 ? "" : "s")}.");
int found = reports.Count + reports.Deadlocks;
if (reports.Suppressed > 0 && (verbose || found > 0))
    Console.Error.WriteLine($"{reports.Suppressed} more matched {suppressions}.");
return stopped || process.ExitCode == 0 && found > 0 ? exitCode : process.ExitCode;

static int Fail(string? why)
{
    if (why is not null) Console.Error.WriteLine($"race: {why}\n");
    Console.Error.WriteLine(Usage);
    return why is null ? 0 : 2;
}
