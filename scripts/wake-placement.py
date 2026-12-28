"""Verify the pinned participants while the benchmark is warming up."""
import os
from pathlib import Path
import subprocess
import sys
import time


def child_of(parent):
    # Some kernels omit /proc/<pid>/task/<tid>/children.
    child = subprocess.run(['pgrep', '-P', str(parent)], stdout=subprocess.PIPE)
    if child.returncode == 1:
        return None
    child.check_returncode()
    return int(child.stdout)


def pinned(pid, policy, count):
    result = [[] for _ in cpus]
    for task in Path(f'/proc/{pid}/task').iterdir():
        tid = int(task.name)
        try:
            # Server GC pins its own heap threads on these machines.
            if (task / 'comm').read_text().startswith('.NET '):
                continue
            mask = os.sched_getaffinity(tid)
            if len(mask) != 1:
                continue
            cpu = next(iter(mask))
            actual = os.sched_getscheduler(tid)
        except (ProcessLookupError, FileNotFoundError):
            continue
        if actual != policy:
            raise ValueError(f'Expected Linux policy {policy} on CPU {cpu}, got {actual}')
        result[cpus.index(cpu)].append(tid)
    if all(len(lane) == count for lane in result):
        return result
    return None


parent = int(sys.argv[1])
cpus = list(map(int, sys.argv[2].split(',')))
classes = {'other': os.SCHED_OTHER, 'batch': os.SCHED_BATCH, 'workers': os.SCHED_BATCH}
server, client = (classes[x] for x in sys.argv[3].split('-'))
count = {'http': 2, 'redis': 6}.get(sys.argv[4], 1)
assert len(cpus) == len(set(cpus)) == 4
stop = time.monotonic() + 5
while time.monotonic() < stop:
    child = child_of(parent)
    if child:
        workers = pinned(child, server, 1)
        senders = pinned(parent, client, count)
        if workers and senders:
            # Whole-process BATCH must also apply to the helpers. The
            # worker-only variant must leave all those tasks on OTHER.
            main = os.SCHED_OTHER if sys.argv[3].startswith('workers-') else server
            net = {tid for group in workers for tid in group}
            for task in Path(f'/proc/{child}/task').iterdir():
                tid = int(task.name)
                if tid in net:
                    continue
                try:
                    if os.sched_getscheduler(tid) != main:
                        raise ValueError('Unexpected scheduling class on server helper')
                except ProcessLookupError:
                    continue
            print(child, workers[0][0], senders[0][0], server, client, 4, 4 * count, main)
            break
    time.sleep(.05)
else:
    raise RuntimeError('Missing pinned workers or clients')
