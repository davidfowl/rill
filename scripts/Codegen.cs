#:property PublishAot=false
#:property UseSharedCompilation=false
// Inspect the actual benchmark binaries with GNU binutils. Prefer the Native AOT
// sidecar for symbols and always take instructions from the executable.
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

switch (args)
{
    case ["websocket", var binary, var output]:
        WebSocket(binary, output);
        break;
    case ["faults", var before, var after]:
        Faults("before", before);
        Faults("after", after);
        break;
    case ["receive", var stage]:
        foreach (var label in new[] { "control", "borrow" })
            Receive(label, Path.Combine(stage, label, "artifacts/peers/aot-speed/RillAot"));
        break;
    case ["context", var stage]:
        foreach (var label in new[] { "baseline", "candidate" })
            Calls(Path.Combine(stage, label, "artifacts/peers/aot-speed/RillAot"), label);
        break;
    case ["input", var target]:
        Calls(target, null);
        break;
    case ["tokio", var dir]:
        Directory.CreateDirectory(dir);
        Inspect("artifacts/peers/aot-speed/RillAot", Path.Combine(dir, "rill.asm"), [
            "Rill_Rill_Native__recv", "Rill_Rill_Native__send", "Rill_Rill_Native__Write",
            "Rill_Rill_PendingWrite__Send", "RillAot_MatchedProtocol__Step", "RillAot_MatchedProtocol__OnRead",
            "Rill_Rill_Poller_Epoll__WaitNative",
            "Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Loop",
            "Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Service"
        ]);
        Inspect("artifacts/peers/rust/release/tokio-matched", Path.Combine(dir, "tokio.asm"), [
            "tokio_matched::connection::{{closure}}",
            "tokio::net::tcp::stream::TcpStream::poll_read_priv",
            "tokio::net::tcp::stream::TcpStream::poll_write_priv",
            "tokio::runtime::io::driver::Driver::turn", "mio::poll::Poll::poll",
            "<&mio::net::tcp::stream::TcpStream as std::io::Read>::read",
            "<&mio::net::tcp::stream::TcpStream as std::io::Write>::write",
            "<&std::net::tcp::TcpStream as std::io::Read>::read",
            "<&std::net::tcp::TcpStream as std::io::Write>::write",
            "<core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll"
        ]);
        break;
    default:
        throw new ArgumentException("Expected websocket <binary> <output>, faults <before> <after>, receive <stage>, context <stage>, input <binary> or tokio <out>");
}

static string[] Run(string tool, params string[] argv)
{
    var start = new ProcessStartInfo(tool) { RedirectStandardOutput = true };
    foreach (string arg in argv) start.ArgumentList.Add(arg);
    using var process = Process.Start(start)!;
    var text = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0) throw new IOException($"{tool} failed with exit code {process.ExitCode}");
    return text.TrimEnd('\n').Split('\n');
}

static ulong Hex(string s) => ulong.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

static Dictionary<ulong, Symbol> Symbols(string binary)
{
    Dictionary<ulong, Symbol> symbols = [];
    var pattern = new Regex(@"^([0-9a-f]+) ([0-9a-f]+) [tT] (.*)$");
    foreach (string row in Run("nm", "-S", binary + ".dbg"))
    {
        var m = pattern.Match(row);
        if (!m.Success) continue;
        ulong address = Hex(m.Groups[1].Value);
        symbols[address] = new(address, Hex(m.Groups[2].Value), m.Groups[3].Value);
    }
    return symbols;
}

static string[] Assembly(string binary, Symbol method, bool intel = false)
{
    string[] style = intel ? ["-M", "intel"] : [];
    return Run("objdump", ["-d", .. style, "--no-show-raw-insn", $"--start-address={method.Address}",
        $"--stop-address={method.Address + method.Size}", binary]);
}

static IEnumerable<Call> Direct(string[] code, Symbol method)
{
    var pattern = new Regex(@"^\s*([a-f0-9]+):\s+(callq?|bl)\s+([a-f0-9]+)\b");
    foreach (string row in code)
    {
        var m = pattern.Match(row);
        if (m.Success) yield return new(Hex(m.Groups[1].Value) - method.Address, m.Groups[2].Value, m.Groups[3].Value);
    }
}

static void Calls(string binary, string? label)
{
    var symbols = Symbols(binary);
    foreach (var f in symbols.Values)
    {
        if (label != null)
        {
            if (f.Name != "RillAot_MatchedProtocol__OnRead") continue;
            Console.Write($"{label} ");
        }
        else if (!f.Name.EndsWith("RillAot_MatchedState>__Service") && !f.Name.EndsWith("_InputReplay__Visit")) continue;
        Console.WriteLine($"{f.Name} {f.Size} bytes");
        foreach (var call in Direct(Assembly(binary, f), f))
        {
            symbols.TryGetValue(Hex(call.Target), out var target);
            if (label != null) Console.WriteLine($"+{call.Offset} {call.Op} {target?.Name ?? call.Target}");
            else if (target != null && target.Name.StartsWith("Rill_Rill_Connection__"))
                Console.WriteLine($"+{call.Offset} {target.Name} {target.Size} bytes");
        }
        return;
    }
    if (label == null) throw new InvalidDataException("Missing input caller");
    Console.WriteLine($"{label} OnRead unavailable as a separate symbol");
}

// Count static direct calls, including both branches of each buffer path.
// An inlined helper has no separate entry. A call site is not a dynamic count.
static void Receive(string profile, string binary)
{
    using var file = File.OpenRead(binary);
    Console.WriteLine($"{profile} {Convert.ToHexStringLower(SHA256.HashData(file))}");
    var symbols = Symbols(binary);
    const string Worker = "Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__";
    const string Input = "Rill_Rill_Connection__";
    foreach (string name in new[] { Worker + "Loop", Worker + "Service", Input + "ReceiveSpace",
        Input + "FinishInput", Input + "Tail", Input + "Release" })
    {
        var method = symbols.Values.SingleOrDefault(f => f.Name == name);
        if (method == null)
        {
            if (name.StartsWith(Worker)) throw new InvalidDataException(name);
            continue;
        }
        var calls = Direct(Assembly(binary, method), method).ToArray();
        Console.WriteLine($"{name} {method.Size} bytes, {calls.Length} direct calls");
        foreach (var call in calls)
        {
            string target = symbols.GetValueOrDefault(Hex(call.Target))?.Name ?? "?";
            if (target.StartsWith(Input) || target.Contains("AssignRef") || target.StartsWith("RhpByRef"))
                Console.WriteLine($"  +{call.Offset} {target}");
        }
    }
}

static void Faults(string profile, string binary)
{
    using var file = File.OpenRead(binary);
    Console.WriteLine($"{profile} {Convert.ToHexStringLower(SHA256.HashData(file))}");
    var symbols = Symbols(binary);
    foreach (string suffix in new[] { "Service", "StartTurn", "Loop", "RunTimers", "AcceptLoop", "Drop", "RecordFault" })
    {
        if (suffix == "RecordFault" && profile == "before") continue;
        var method = symbols.Values.Single(f => f.Name.StartsWith("Rill_Rill_Server_2") &&
            f.Name.EndsWith("RillAot_MatchedState>__" + suffix));
        var calls = Direct(Assembly(binary, method), method).ToArray();
        Console.WriteLine($"{suffix} {method.Size} bytes, {calls.Length} direct calls");
        foreach (var call in calls)
        {
            string name = symbols.GetValueOrDefault(Hex(call.Target))?.Name ?? "?";
            if (suffix == "Service" || name.Contains("RecordFault") || name.Contains("ServerFault"))
                Console.WriteLine($"  +{call.Offset} {name}");
        }
    }
}

static void WebSocket(string binary, string output)
{
    var symbols = Symbols(binary);
    var pattern = new Regex(@"^RillAot_Rill_Samples_(WebSocketProtocol|WebSocketFrame|RealtimeState|EchoStream)__[A-Za-z]+$");
    var branch = new Regex(@"^\s*([0-9a-f]+):\s+(callq?|jmpq?|bl|b)\s+([0-9a-f]+)\b");
    var selected = symbols.Values.Where(f => pattern.IsMatch(f.Name)).OrderBy(f => f.Address).ToArray();
    if (selected.Length == 0) throw new InvalidDataException("No WebSocket symbols");
    using var dest = new StreamWriter(output);
    foreach (var f in selected)
    {
        var header = $"{f.Name} {f.Size} bytes";
        Console.WriteLine(header);
        dest.WriteLine(header);
        foreach (string row in Assembly(binary, f))
        {
            dest.Write(row);
            var call = branch.Match(row);
            if (call.Success && symbols.TryGetValue(Hex(call.Groups[3].Value), out var target))
            {
                dest.Write($"  # {target.Name}");
                Console.WriteLine($"  +{Hex(call.Groups[1].Value) - f.Address} {call.Groups[2].Value} {target.Name}");
            }
            dest.WriteLine();
        }
    }
}

static void Inspect(string binary, string output, HashSet<string> names)
{
    string debug = binary + ".dbg";
    var pattern = new Regex(@"^([0-9a-f]+) (?:([0-9a-f]+) )?[tTwW] (.*)$");
    Dictionary<ulong, string> symbols = [];
    List<Symbol> selection = [];
    foreach (string row in Run("nm", "-n", "-S", "-C", File.Exists(debug) ? debug : binary))
    {
        var match = pattern.Match(row);
        if (!match.Success) continue;
        ulong address = Hex(match.Groups[1].Value);
        string name = match.Groups[3].Value;
        symbols.TryAdd(address, name);
        // The Rust linker can fold identical TcpStream and UnixStream bodies.
        if (!names.Contains(name)) continue;
        symbols[address] = name;
        selection.Add(new(address, Hex(match.Groups[2].Value), name));
    }
    string[] missing = names.Except(selection.Select(s => s.Name)).ToArray();
    if (missing.Length != 0) throw new InvalidDataException("Missing symbols " + string.Join(", ", missing));

    // Rust release builds use both relative calls and the global offset table.
    Dictionary<ulong, string> got = [];
    foreach (string row in Run("objdump", "-R", "-C", binary))
    {
        var fields = row.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 3 || !ulong.TryParse(fields[0], NumberStyles.HexNumber, null, out ulong address)) continue;
        string name = fields[2];
        if (fields[1] == "R_X86_64_RELATIVE" && name.StartsWith("*ABS*+0x"))
            name = symbols.GetValueOrDefault(Hex(name[8..])) ?? name;
        got[address] = name;
    }
    var instruction = new Regex(@"^\s*([0-9a-f]+):\s+(\S+)\s*(.*)$");
    var reference = new Regex(@"#\s+([a-f0-9]+)");
    string[] complete = ["__recv", "__send", "__Step", "poll_read_priv", "poll_write_priv", ">::read", ">::write"];
    using var dest = new StreamWriter(output);
    foreach (var f in selection)
    {
        if (f != selection[0]) dest.WriteLine();
        dest.WriteLine($"{f.Name} 0x{f.Address:x} {f.Size} bytes");
        bool full = complete.Any(f.Name.EndsWith);
        foreach (string row in Assembly(binary, f, intel: true))
        {
            var m = instruction.Match(row);
            if (!m.Success) continue;
            string op = m.Groups[2].Value, operands = m.Groups[3].Value;
            bool branch = op is "call" or "jmp";
            if (!full && !branch) continue;
            var r = reference.Match(operands);
            string? target = r.Success ? got.GetValueOrDefault(Hex(r.Groups[1].Value)) : null;
            operands = operands.Split('#', '<')[0].TrimEnd();
            if (branch && ulong.TryParse(operands, NumberStyles.HexNumber, null, out ulong address))
            {
                if (!full && address >= f.Address && address < f.Address + f.Size) continue;
                target = symbols.GetValueOrDefault(address);
            }
            dest.Write($"  +{Hex(m.Groups[1].Value) - f.Address:x4}  {op,-8} {operands}".TrimEnd());
            if (target != null) dest.Write($"  # {target}");
            dest.WriteLine();
        }
    }
}

sealed record Symbol(ulong Address, ulong Size, string Name);
readonly record struct Call(ulong Offset, string Op, string Target);
