# Match Native AOT code extents to direct calls on Linux x64.
# Usage: python3 scripts/inspect-faults.py <before>/RillAot <after>/RillAot
import hashlib, pathlib, re, subprocess, sys

for profile, binary in zip(('before','after'), sys.argv[1:], strict=True):
    def run(*args):
        return subprocess.check_output(args, text=True)
    print(profile, hashlib.sha256(pathlib.Path(binary).read_bytes()).hexdigest())
    symbols=run('nm','-S',binary+'.dbg')
    methods={int(address,16):(name,int(size,16)) for address,size,name in
             re.findall(r'^([0-9a-f]+) ([0-9a-f]+) [tT] (\S+)$',symbols,re.M)}
    for suffix in ['Service','StartTurn','Loop','RunTimers','AcceptLoop','Drop','RecordFault']:
        if suffix=='RecordFault' and profile=='before': continue
        [(start,size)]=[(address,size) for address,(name,size) in methods.items()
                         if name.startswith('Rill_Rill_Server_2')
                         and name.endswith('RillAot_MatchedState>__'+suffix)]
        asm=run('objdump','-d','--no-show-raw-insn','--start-address='+str(start),
                '--stop-address='+str(start+size),binary)
        calls=re.findall(r'^\s*([a-f0-9]+):\s+callq?\s+([a-f0-9]+)\b',asm,re.M)
        print(suffix, size, 'bytes,', len(calls), 'direct calls')
        for at,target in calls:
            name=methods.get(int(target,16),('?',0))[0]
            if suffix=='Service' or 'RecordFault' in name or 'ServerFault' in name:
                print('  +'+str(int(at,16)-start), name)
