"""Save disassembly from the actual NativeAOT server and label direct calls."""
from pathlib import Path
import re
import subprocess
import sys

exe, out = sys.argv[1:]
symbols = {}
for line in subprocess.check_output(["nm", "-S", exe + ".dbg"], text=True).splitlines():
    match = re.fullmatch(r"([0-9a-f]+) ([0-9a-f]+) [tT] (.*)", line)
    if match:
        symbols[int(match[1], 16)] = (match[3], int(match[2], 16))

with Path(out).open("w") as dest:
    for start, (name, size) in sorted(symbols.items()):
        if not re.fullmatch(r"RillAot_Rill_Samples_(WebSocketProtocol|WebSocketFrame|RealtimeState|EchoStream)__[A-Za-z]+", name):
            continue
        header = f"{name} {size} bytes"
        print(header)
        print(header, file=dest)
        asm = subprocess.check_output(["objdump", "-d", "--no-show-raw-insn",
            "--start-address=" + str(start), "--stop-address=" + str(start + size), exe], text=True)
        for line in asm.splitlines():
            call = re.match(r"\s*([0-9a-f]+):\s+(callq?|jmpq?|bl|b)\s+([0-9a-f]+)\b", line)
            if call and int(call[3], 16) in symbols:
                target = symbols[int(call[3], 16)][0]
                line += "  # " + target
                print(f"  +{int(call[1], 16) - start} {call[2]} {target}")
            print(line, file=dest)
if Path(out).stat().st_size == 0:
    raise RuntimeError("No WebSocket symbols")
