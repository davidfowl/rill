"""Linux x86-64. Resolve call sites from the two actual benchmark binaries."""
from pathlib import Path
import re
import subprocess
import sys

root = Path("artifacts/peers")
out = Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)


def read(*args):
    return subprocess.check_output(args, text=True).splitlines()


def inspect(label, binary, names):
    debug = Path(str(binary) + ".dbg")
    table = debug if debug.exists() else binary
    symbols = {}
    selection = []
    for row in read("nm", "-n", "-S", "-C", table):
        match = re.fullmatch(r"([0-9a-f]+) (?:([0-9a-f]+) )?[tTwW] (.*)", row)
        if not match:
            continue
        address, size, name = match.groups()
        address = int(address, 16)
        # The Rust linker can fold identical TcpStream and UnixStream bodies.
        # Prefer the symbol for the TCP path selected below.
        symbols.setdefault(address, name)
        if name in names:
            symbols[address] = name
            selection.append((address, int(size, 16), name))
    missing = names.difference(name for _, _, name in selection)
    if missing:
        raise ValueError("Missing symbols: " + repr(missing))
    # Rust release uses direct relative calls and calls through the GOT.
    got = {}
    for row in read("objdump", "-R", "-C", binary):
        fields = row.split(maxsplit=2)
        if len(fields) != 3 or not re.fullmatch("[a-f0-9]+", fields[0]):
            continue
        offset, reloc, dst = fields
        if reloc == "R_X86_64_RELATIVE" and dst.startswith("*ABS*+0x"):
            dst = symbols.get(int(dst.split("+")[1], 16), dst)
        got[int(offset, 16)] = dst
    with (out / (label + ".asm")).open("w") as dst:
        for index, (start, size, name) in enumerate(selection):
            if index:
                print(file=dst)
            print(f"{name} 0x{start:x} {size} bytes", file=dst)
            code = read("objdump", "-d", "-M", "intel", "--no-show-raw-insn",
                        "--start-address=" + str(start), "--stop-address=" + str(start + size), binary)
            # Preserve instructions for send, receive and the native wire bridge.
            # For the larger state machines, save only calls and tail jumps.
            full = name.endswith(("__recv", "__send", "__Step", "poll_read_priv", "poll_write_priv", ">::read", ">::write"))
            for row in code:
                match = re.fullmatch(r"\s*([0-9a-f]+):\s+(\S+)\s*(.*)", row)
                if not match:
                    continue
                site, op, args = match.groups()
                ref = re.search(r"#\s+([a-f0-9]+)", args)
                target = got.get(int(ref[1], 16)) if ref else None
                args = args.split("#")[0].split("<")[0].rstrip()
                if op in ("call", "jmp") and re.fullmatch("[a-f0-9]+", args):
                    address = int(args, 16)
                    if not full and start <= address < start + size:
                        continue
                    target = symbols.get(address)
                if not full and op not in ("call", "jmp"):
                    continue
                text = f"  +{int(site, 16)-start:04x}  {op:8} {args}".rstrip()
                if target:
                    text += "  # " + target
                print(text, file=dst)


inspect("rill", root / "aot-speed/RillAot", {
    "Rill_Rill_Native__recv", "Rill_Rill_Native__send", "Rill_Rill_Native__Write",
    "Rill_Rill_PendingWrite__Send",
    "RillAot_MatchedProtocol__Step", "RillAot_MatchedProtocol__OnRead",
    "Rill_Rill_Poller_Epoll__WaitNative",
    "Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Loop",
    "Rill_Rill_Server_2_Shard<RillAot_MatchedProtocol__RillAot_MatchedState>__Service",
})
inspect("tokio", root / "rust/release/tokio-matched", {
    "tokio_matched::connection::{{closure}}",
    "tokio::net::tcp::stream::TcpStream::poll_read_priv",
    "tokio::net::tcp::stream::TcpStream::poll_write_priv",
    "tokio::runtime::io::driver::Driver::turn",
    "mio::poll::Poll::poll",
    "<&mio::net::tcp::stream::TcpStream as std::io::Read>::read",
    "<&mio::net::tcp::stream::TcpStream as std::io::Write>::write",
    "<&std::net::tcp::TcpStream as std::io::Read>::read",
    "<&std::net::tcp::TcpStream as std::io::Write>::write",
    "<core::future::poll_fn::PollFn<F> as core::future::future::Future>::poll",
})
