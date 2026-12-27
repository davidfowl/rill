using System.Diagnostics;
using System.Runtime;
namespace Lab;

// Select GC before starting the server CLR. This leaves the client GC unchanged.
internal static class ServerRuntime
{
    internal static void Configure(ProcessStartInfo start)
    {
        string mode = Environment.GetEnvironmentVariable("RILL_GC") ?? "server";
        start.Environment["DOTNET_gcServer"] = mode switch
        {
            "server" => "1",
            "workstation" => "0",
            _ => throw new ArgumentException("RILL_GC must be server or workstation")
        };
        start.Environment["RILL_EXPECT_GC"] = mode;
    }

    internal static void Verify(string server)
    {
        if (Environment.GetEnvironmentVariable("RILL_EXPECT_GC") is not { } expected) return;
        string mode = GCSettings.IsServerGC ? "server" : "workstation";
        if (mode != expected)
            throw new InvalidOperationException($"{server} requested {expected} GC and got {mode} GC. " +
                "Server GC needs at least two logical processors visible to the CLR.");
        if (Environment.GetEnvironmentVariable("RILL_GC_REPORT") == "1")
            Console.Error.WriteLine($"{server} GC={mode} processors={Environment.ProcessorCount}");
    }
}
