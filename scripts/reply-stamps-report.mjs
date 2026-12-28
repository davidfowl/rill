// Join a reply to the same scheduled update at dispatch, parser, Linux
// receive and verification. Never subtract percentiles of different clocks.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,table,median} from './trial-tables.mjs'
import {checkCounters,checkLanes,rill,target,natural,kernel,rate} from './reply-checks.mjs'
import {reportControl} from './blind-baseline-report.mjs'

const dir=process.argv[2], blind=join(dir,'blind')
const baseline=reportControl(blind), control=lines(blind,'manifest.txt'), m=lines(dir,'manifest.txt')
const [,sha,cpus]=m[0].match(/^revision=([0-9a-f]{40}) cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4$/)
const [a,b,c,d]=cpus.split(',')
assert.ok(control[0].startsWith('source='+sha+' harness='+sha+' '))
assert.equal(control[1],'study=paired315 cpus='+cpus+' policy=SCHED_BATCH warm=2 seconds=4 slack_ns=1 completions=fifo')
assert.equal(control[2],m[1])
assert.equal(m[2],`sessions=4096 shared=${cpus} batch split=${a},${c}/${b},${d} other slack_ns=1`)
for(const l of lines(blind,'binaries.sha256')) assert.ok(m.includes(l),l)
for(const file of ['cpp-matched','tokio-matched','librill_rx.so','librill_wire.so','Rill.Benchmarks.dll',
  'receive-clock.c','ReceiveClock.cs','compare-reply-stamps.sh']) {
  const ids=m.filter(l=>/^[0-9a-f]{64}  /.test(l)&&l.endsWith('/'+file)).map(l=>l.slice(0,64))
  assert.equal(ids.length,['librill_wire.so','Rill.Benchmarks.dll'].includes(file)?2:1,file)
  assert.equal(ids.length,new Set(ids).size)
}

const trials=read(dir,'pressure'), lanes=read(dir,'lanes'), tcp=read(dir,'tcp')
const arrivals=read(dir,'arrivals'), rx=read(dir,'rx')
const engines=[rill,'match-tokio','match-cpp'], names=['Rill','Tokio','C++ epoll']
const modes=['shared','split-rx','shared-loaded','split','shared-rx','split-loaded']
const key=t=>[t.profile,t.mode,t.engine,t.run,t.window].join('/')
const expected=[]
for(const run of [1,2,3]) for(const i of modes.keys()) for(const k of engines.keys()) for(const n of [0,1]) {
  const j=(i+2*run-2)%6, mode=modes[j]
  expected.push(key({mode,profile:mode.endsWith('-rx')?'probe':'plain',run,
    engine:engines[(k+j+run-1)%3],window:[16,20][(n+k+j+run-1)%2]}))
}
for(const rows of [trials,tcp]) assert.deepEqual(rows.map(key),expected)
for(const rows of [arrivals,rx]) assert.deepEqual(rows.map(key),expected.filter(s=>s.startsWith('probe/')))
assert.equal(lanes.length,324)
function counters(row) {
  for(const [k,v] of Object.entries(row)) if(!['profile','mode','engine'].includes(k))
    assert.ok(natural(v),k+' in '+key(row))
}
for(const [i,t] of trials.entries()) {
  const match=q=>key(q)===key(t)
  assert.equal(t.workers,t.mode.startsWith('shared')?4:2)
  assert.ok(t.senders===t.workers && t.rate===315000 && t.refill===16 && t.completions==='fifo' && t.pacing==='pooled-sleep')
  checkCounters(t,true)
  checkLanes(t,lanes.filter(match))
  const w=tcp[i]
  counters(w)
  assert.ok(w.sockets===4092 && w.updates===t.updates && w.sent===22*t.updates+w.resent &&
    w.received===18*t.updates && w.requests>=t.updates && w.replies>=t.updates &&
    w.segments_out>=w.requests && w.segments_in>=w.replies)
  if(t.profile!=='probe') continue
  const p=arrivals.find(match), q=rx.find(match)
  counters(p)
  counters(q)
  assert.ok(q.reads>=3 && q.delay_ns>=1000000 && q.updates===t.updates && p.updates===t.updates)
  assert.ok(q.earlier+q.later+q.uncertain===t.updates && q.split<=t.updates)
  assert.ok(q.width_ns>=q.max_width_ns && q.width_ns<=q.max_width_ns*t.updates && q.offset_span_ns*t.updates<=q.width_ns)
  assert.ok(p.dispatch_miss===t.dispatch_miss_500us && p.verified_miss===t.scheduled_miss_500us &&
    p.dispatch_miss<=p.arrival_miss && p.arrival_miss+q.rx_miss+q.verify_miss+q.ambiguous===p.verified_miss)
  assert.ok(Math.abs(t.late_dispatch_s*1e9-p.late_lag_ns)<1 &&
    Math.abs(t.late_after_dispatch_s*1e9-p.late_inbound_ns-p.late_outbound_ns)<1)
  assert.ok(Math.max(q.to_rx_p99_us,q.from_rx_p99_us)<=p.outbound_p99_us &&
    Math.max(p.inbound_p99_us,p.outbound_p99_us)<=t.p99_us &&
    Math.max(t.dispatch_p99_us,p.inbound_p99_us)<=p.arrival_p99_us && p.arrival_p99_us<=t.scheduled_p99_us)
  Object.assign(t,{p,q})
}

const out=['# When did Linux timestamp the reply?','',
  'Source `'+sha+'`. The [blind control](blind/summary.md) covered the shared 16-slot baseline. '+
  baseline.pairs+'/8 pairs met every variation budget. '+baseline.sustained+'/16 runs verified at least 99% of arrivals by cutoff.',
  baseline.qualified?'The shared baseline passed its controls.':'**Calibration failed. These runs cannot establish a win.**','',
  'Medians of three runs at 315K/s. Each sender refills 16 positions. A window of 20 carries four positions into the next group. '+
  'Shared pairs four workers and four senders on four logical CPUs. Split gives each process two logical CPUs. '+
  'Rate counts verified replies by four seconds. CPU, late counts and latencies include the drain. RSS is active server memory after drain.','',
  '## Ordinary client','',
  'Loaded adds at least 1 µs of CPU work per update to the sender. Busy is the busiest sender’s CPU fraction. '+
  'Progress divides the least active session count by the most active. '+
  'Met requires over 300K verified/s, below 4.5 µs of server CPU per update and scheduled p99 below 500 µs.','']
const row=table(out,'Mode','Server','Slots','K/s','Server µs','Kernel µs','Client µs','Busy %','RSS MiB','Progress','Dispatch p99 µs','Dispatch → verified p99 µs','Scheduled p99 µs','Range µs','Late %','Met /3')
const stat=(group,f,n=0)=>median(group,f).toFixed(n)
const group=(engine,mode,window)=>trials.filter(t=>t.engine===engine&&t.mode===mode&&t.window===window)
for(const mode of ['shared','shared-loaded','split','split-loaded']) for(const [i,engine] of engines.entries()) for(const w of [16,20]) {
  const g=group(engine,mode,w), times=g.map(t=>t.scheduled_p99_us)
  row(mode,names[i],w,stat(g,rate,3),stat(g,t=>t.cpu_us_update,2),stat(g,kernel,2),stat(g,t=>t.client_us_update,2),
    stat(g,t=>100*t.busy,1),stat(g,t=>t.rss_after_MiB,2),stat(g,t=>t.least/t.most,3),
    stat(g,t=>t.dispatch_p99_us),stat(g,t=>t.p99_us),
    stat(g,t=>t.scheduled_p99_us),Math.min(...times)+'–'+Math.max(...times),
    stat(g,t=>100*t.scheduled_miss_500us/t.updates,2),g.filter(target).length)
}
out.push('','## CPU needed at the offered rate','',
  'At the measured costs, multiply µs/update by 0.315 to get logical CPUs needed for 315K/s. '+
  'Shared has four logical CPUs in total. Split has two per process. Over counts trials that exceed the applicable budget. '+
  'The second figure in each cell includes added sender work. Fitting the arithmetic budget alone cannot establish headroom.','')
const budget=table(out,'Placement','Server','Slots','Server CPUs','Client CPUs','Total CPUs','Over /3','≥99% verified by cutoff /3')
for(const mode of ['shared','split']) for(const [i,engine] of engines.entries()) for(const w of [16,20]) {
  const server=t=>t.cpu_us_update*t.rate/1e6, client=t=>t.client_us_update*t.rate/1e6
  const total=t=>server(t)+client(t)
  const over=t=>mode==='shared'?total(t)>4:Math.max(server(t),client(t))>2
  const both=f=>[mode,mode+'-loaded'].map(m=>f(group(engine,m,w))).join(' / ')
  const cost=f=>both(g=>stat(g,f,2))
  budget(mode,names[i],w,cost(server),cost(client),cost(total),both(g=>g.filter(over).length),
    both(g=>g.filter(t=>t.verified_by_end>=.99*t.updates).length))
}
out.push('','## Instrumented client and parser','',
  'RX is a Linux software receive timestamp, which can precede socket readability. Earlier means the entire clock bracket precedes or equals read entry. '+
  'The two intervals touching RX use the upper endpoint for duration before histogram bucketing. P99s are independent and cannot be added. '+
  'CPU changes are median differences from the corresponding ordinary trials in the same rounds.','')
const timing=table(out,'Placement','Server','Slots','K/s','Server Δ µs','Client Δ µs','Earlier %','Dispatch → parser p99 µs',
  'Parser → RX p99 µs','RX → verified p99 µs','Scheduled p99 µs','Mean bracket ns')
const misses=[]
const counts=table(misses,'Placement','Server','Slots','Dispatch','Parser','RX','Verified','RX boundary unclear','All late')
for(const mode of ['shared','split']) for(const [i,engine] of engines.entries()) for(const w of [16,20]) {
  const g=group(engine,mode+'-rx',w), ordinary=group(engine,mode,w)
  const delta=k=>stat(g,t=>t[k]-ordinary.find(b=>b.run===t.run)[k],2)
  timing(mode,names[i],w,stat(g,rate,3),delta('cpu_us_update'),delta('client_us_update'),
    stat(g,t=>100*t.q.earlier/t.updates,2),stat(g,t=>t.p.inbound_p99_us),stat(g,t=>t.q.to_rx_p99_us),
    stat(g,t=>t.q.from_rx_p99_us),stat(g,t=>t.scheduled_p99_us),stat(g,t=>t.q.width_ns/t.updates,1))
  const total=f=>g.reduce((s,t)=>s+f(t),0)
  counts(mode,names[i],w,total(t=>t.p.dispatch_miss),total(t=>t.p.arrival_miss-t.p.dispatch_miss),
    total(t=>t.q.rx_miss),total(t=>t.q.verify_miss),total(t=>t.q.ambiguous),total(t=>t.p.verified_miss))
}
out.push('','First point at or beyond 500 µs. Counts sum across three trials, 3,780,000 arrivals per row. '+
  'An ambiguous clock bracket crosses the deadline after an on-time parser observation.','',...misses)
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
