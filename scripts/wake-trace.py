"""Join one FIFO lane to Linux switch and wake events on its pinned CPU."""
import re
import sys
from pathlib import Path

PHASES = ('pace', 'send', 'verify')
STATES = ('running', 'runnable', 'sleeping', 'unknown')
HEADER = ('profile,side,phase,groups,late_first,elapsed_ns,running_ns,runnable_ns,'
          'sleeping_ns,unknown_ns,sleep_switches,preemptions,wakeups')


def events(lines, tids):
    # perf script --ns -F time,event,trace. Ignore names and use numeric IDs.
    stamp = re.compile(r'(\d+)\.(\d{9}):\s+sched:sched_(switch|wakeup):\s+(.*)')
    switch = re.compile(r'prev_pid=(\d+).*prev_state=(\S+).*next_pid=(\d+)')
    short = re.compile(r':(\d+)\s+\[\d+\]\s+(\S+)\s+==>.*:(\d+)\s+\[\d+\]')
    wake = re.compile(r'\bpid=(\d+)|:(\d+)\s+\[\d+\]')
    previous = 0
    for line in lines:
        if not line.strip() or line.startswith('#'):
            continue
        m = stamp.search(line)
        if not m:
            raise ValueError('Unknown perf time or event format')
        sec, ns, kind, fields = m.groups()
        now = int(sec) * 1_000_000_000 + int(ns)
        if now < previous:
            raise ValueError('Scheduler events out of order')
        previous = now
        if kind == 'switch':
            match = switch.search(fields) or short.search(fields)
            if not match:
                raise ValueError('Unknown switch format')
            out, state, incoming = match.groups()
            if int(out) in tids:
                yield now, int(out), 'runnable' if state.startswith('R') else 'sleeping'
            if int(incoming) in tids:
                yield now, int(incoming), 'running'
        else:
            match = wake.search(fields)
            if not match:
                raise ValueError('Unknown wakeup format')
            tid = int(match[1] or match[2])
            if tid in tids:
                yield now, tid, 'wake'


def intervals(records):
    # A wakeup may be emitted on a different CPU. A switch in without
    # a wake leaves the preceding sleep/run-queue split unknown.
    spans = []
    for (begin, state), (end, after) in zip(records, records[1:]):
        valid = {'sleeping': ('wake',), 'wake': ('running',), 'runnable': ('running',),
                 'running': ('sleeping', 'runnable')}
        category = 'runnable' if state == 'wake' else state
        if after not in valid[state]:
            category = 'unknown'
        spans.append((begin, end, category, after))
    return spans


def timeline(lines):
    groups = []
    meta = lane = None
    for line in lines:
        if line.startswith('TIMELINE,'):
            assert meta is None
            meta = list(map(int, line.split(',')[1:]))
        if line.startswith('LANE,0,'):
            lane = int(line.split(',')[2])
        if line.startswith('GROUP,'):
            due, dispatch, sent, end = map(int, line.split(',')[1:])
            assert due <= dispatch <= sent <= end
            if groups:
                assert groups[-1][3] <= dispatch and groups[-1][0] < due
            groups.append((due, dispatch, sent, end))
    start, cutoff, updates, count = meta
    assert len(groups) == count and lane == updates and start <= groups[0][0] < groups[-1][0] < cutoff
    return groups


def integrate(phases, spans):
    # Sweep consecutive, non-overlapping time intervals once. Events at a
    # phase boundary count in the phase ending there. All values are ns.
    rows = {p: dict.fromkeys(('elapsed', *STATES, 'sleep', 'preempt', 'wake'), 0) for p in PHASES}
    i = 0
    for phase, begin, end in phases:
        row = rows[phase]
        row['elapsed'] += end - begin
        if not spans:
            row['unknown'] += end - begin
            continue
        while i < len(spans):
            t, u, state, action = spans[i]
            if t >= end:
                break
            row[state] += max(0, min(u, end) - max(t, begin))
            if u > end:
                break
            if u > begin and action != 'running':
                row[{'sleeping': 'sleep', 'runnable': 'preempt', 'wake': 'wake'}[action]] += 1
            i += 1
    for row in rows.values():
        assert sum(row[s] for s in STATES) == row['elapsed']
    return rows


def summarize(profile, groups, trace, client, server):
    tasks = {client: [], server: []}
    begin, end = groups[0][3], groups[-1][3]
    if trace is not None:
        for t, tid, action in events(trace, tasks):
            tasks[tid].append((t, action))
        for records in tasks.values():
            if len(records) < 2:
                raise ValueError('Missing target switches')
            begin = max(begin, records[0][0])
            end = min(end, records[-1][0])
    phases = []
    late = 0
    for previous, (due, dispatch, sent, verified) in zip(groups, groups[1:]):
        if previous[3] < begin or verified > end:
            continue
        phases.extend([('pace', previous[3], dispatch), ('send', dispatch, sent), ('verify', sent, verified)])
        late += dispatch - due >= 500_000
    if not phases:
        raise ValueError('No complete groups on the common monotonic clock')
    for tid, side in [(client, 'client'), (server, 'server')]:
        for phase, row in integrate(phases, intervals(tasks[tid])).items():
            print(profile, side, phase, len(phases) // 3, late, *row.values(), sep=',')


if __name__ == '__main__':
    if sys.argv[1:] == ['header']:
        print(HEADER)
    else:
        label, log, client, worker, *trace = sys.argv[1:]
        with Path(log).open() as source:
            frames = timeline(source)
        if trace:
            with Path(trace[0]).open() as source:
                summarize(label, frames, source, int(client), int(worker))
        else:
            summarize(label, frames, None, int(client), int(worker))
