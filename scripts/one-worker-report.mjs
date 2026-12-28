// A single CPU is available to the server. Report it in its own right.
// Multiplying a rate by a desired worker count is not a scaling test.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,near,sum,median,table} from './trial-tables.mjs'

const dir=process.argv[2], manifest=lines(dir,'manifest.txt')
const cfg=/^revision=([a-f0-9]{40}) client=(\d+,\d+,\d+) server=(\d+) rounds=3 warm=2 seconds=4 policy=SCHED_OTHER$/.exec(manifest[0])
assert.ok(cfg && new Set([...cfg[2].split(','),cfg[3]].map(Number)).size===4)
assert.equal(manifest[1],'gc=server processors=2 build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
assert.equal(manifest[2],'sessions=4096 credit=48 idle_ms=3000 slack_ns=1 loaded_ns=1000')
for (const file of ['Rill.Benchmarks.dll','Rill.dll','librill_wire.so','aot-speed/RillAot','cpp-matched','tokio-matched',
  'compare-one-worker.sh','RefreshLab.cs','RunQueue.cs','RuntimePeer.cs'])
  assert.equal(manifest.filter(l=>/^[a-f0-9]{64}  /.test(l)&&l.endsWith('/'+file)).length,1,file)

const engines=['match-aot-speed-wheel','match-tokio','match-cpp']
const labels=['Rill','Tokio','C++ epoll']
const modes=['three','r90','x120','r60','two','r120','x90','r150']
const pressure=read(dir,'pressure'), lanes=read(dir,'lanes'), tasks=read(dir,'tasks')
const order=[]
const key=t=>[t.mode,t.engine,t.run].join('/')
const paced=m=>m!=='two'&&m!=='three'
for(let run=1;run<=3;run++) for(let i=0;i<8;i++) {
  const j=(i+3*(run-1))%8
  for(let k=0;k<3;k++) order.push({mode:modes[j],engine:engines[(j+run-1+k)%3],run})
}
assert.deepEqual(pressure.map(key),order.map(key))
assert.deepEqual(tasks.map(key),order.flatMap(t=>[key(t),key(t)]))
assert.deepEqual(lanes.map(key),order.filter(t=>paced(t.mode)).flatMap(t=>Array(3).fill(key(t))))
const natural=n=>Number.isSafeInteger(n)&&n>=0
for (const t of pressure) {
  assert.equal(t.workers,1)
  assert.equal(t.senders,t.mode==='two'?2:3)
  assert.equal(t.window*t.senders,48)
  assert.equal(t.refill,paced(t.mode)?16:1)
  assert.equal(t.pacing,paced(t.mode)?'pooled-sleep':'unpaced')
  assert.equal(t.rate,paced(t.mode)?Number(t.mode.slice(1))*1000:0)
  assert.equal(t.primer,t.rate/8)
  assert.ok(t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.ordering==='shuffle' &&
    t.masks==='buffer' && t.completions==='fifo' && t.seconds>=4 && t.least>0 && t.most>=t.least &&
    t.updates>=4092*t.least && t.updates<=4092*t.most && t.rss_after_MiB>0)
  assert.ok(t.cpu_s>0 && t.server_cores<=1.02 && t.client_cores>0 && t.client_cores<=3.02 &&
    t.server_user_s<=t.cpu_s+.02 && t.client_user_s<=t.client_cores*t.seconds+.02)
  near(t.updates_s,t.updates/t.seconds)
  near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
  near(t.client_us_update,t.seconds*t.client_cores*1e6/t.updates)
  near(t.server_cores,t.cpu_s/t.seconds)
  assert.ok(t.p50_us<=t.p99_us && t.p99_us<=t.p999_us && t.p99_us>0)
  const pair=tasks.filter(q=>key(t)===key(q))
  assert.deepEqual(pair.map(q=>q.side),['server','client'])
  for(const q of pair) {
    assert.equal(q.server_cpu,+cfg[3])
    assert.ok(Object.values(q).slice(4).every(natural))
    assert.ok(q.common_tasks>=1 && q.common_tasks<=Math.min(q.start_tasks,q.end_tasks) &&
      q.busiest_ns<=q.cpu_ns && q.busiest_delay_ns<=q.delay_ns)
    t[q.side]=q
  }
  if (!paced(t.mode)) continue
  assert.equal(t.updates,t.rate*4)
  assert.ok(t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
  const group=lanes.filter(l=>key(t)===key(l))
  assert.deepEqual(group.map(l=>l.lane).sort(),[0,1,2])
  const progress=[]
  for (const l of group) {
    assert.ok(Object.values(l).slice(2).every(natural) && l.updates>0 && l.cpu_ns>0 &&
      l.verified<=l.dispatched && l.dispatched<=l.updates && l.dispatched-l.verified<=16 &&
      l.dispatch_misses<=l.scheduled_misses && l.scheduled_misses<=l.updates &&
      l.scheduled_p99_us>=Math.max(l.p99_us,l.dispatch_p99_us))
    assert.equal(l.slack_ns,1)
    assert.ok(l.prior_slack_ns>0)
    assert.equal(l.extra_ns,t.mode.startsWith('x')?1000:0)
    assert.ok(l.work_ns<=l.cpu_ns && l.work_ns>=l.extra_ns*l.updates)
    if (!l.extra_ns) assert.equal(l.work_ns,0)
    // The three partitions have unequal sizes. Silent ordinals are
    // 0, 1024, 2048, 3072. Each sender walks its own circular list.
    const first=Math.floor(l.lane*4096/3), end=Math.floor((l.lane+1)*4096/3)
    const active=end-first-Math.ceil(end/1024)+Math.ceil(first/1024)
    progress.push(l.updates/active)
  }
  assert.equal(t.least,Math.floor(Math.min(...progress)))
  assert.equal(t.most,Math.ceil(Math.max(...progress)))
  assert.equal(sum(group,'updates'),t.updates)
  assert.equal(sum(group,'verified'),t.verified_by_end)
  assert.equal(sum(group,'dispatched'),t.dispatch_by_end)
  assert.equal(sum(group,'dispatch_misses'),t.dispatch_miss_500us)
  assert.equal(sum(group,'scheduled_misses'),t.scheduled_miss_500us)
  assert.ok(sum(group,'cpu_ns')/1e9<=t.seconds*t.client_cores+.025)
  t.work=sum(group,'work_ns')/t.updates/1000
  t.busiest=Math.max(...group.map(l=>l.cpu_ns))/1e9/t.seconds
}

const reports=[]
const names={two:'2 senders',three:'3 senders',r60:'60K',r90:'90K',x90:'90K + work',r120:'120K',x120:'120K + work',r150:'150K'}
function compare(modes,emit) {
  for (const [i,engine] of engines.entries()) for (const mode of modes) {
    const a=pressure.filter(t=>t.engine===engine && t.mode===mode)
    assert.deepEqual(a.map(t=>t.run),[1,2,3])
    emit(labels[i],names[mode],(f,n=2)=>median(a,f).toFixed(n),a)
  }
}
const schedule=['r60','r90','x90','r120','x120','r150']
reports.push('# One server CPU and three client CPUs','',
  '[Measured revision](https://github.com/davidfowl/rill/commit/'+cfg[1]+') · [Placement and binaries](manifest.txt) · [Trial order and process CPU](pressure.csv) · [Sender counters](lanes.csv) · [Task counters](tasks.csv)','',
  'Each row gives medians over three independent processes. The server and client have disjoint logical CPU sets. Check the topology before interpreting shared physical resources. Each trial verified progress on 4,092 active WebSockets and expiry on four silent sockets.','',
  '## Saturation with 48 total credits','',
  'Two senders have 24 slots each. Three have 16 each. Each verified response frees one slot. CPU is in microseconds per update. Progress divides the smallest session count by the largest.','')
let row=table(reports,'Transport','Client','k/s','Server CPU','Client CPU','Server cores','Client cores','Reply p99 µs','Progress')
compare(['two','three'],(e,m,v)=>row(e,m,v(t=>t.updates_s/1000),v(t=>t.cpu_us_update),v(t=>t.client_us_update),
  v(t=>t.server_cores),v(t=>t.client_cores),v(t=>t.p99_us,0),v(t=>t.least/t.most*100,1)+'%'))
reports.push('','## CPU under saturation','',
  'CPU is microseconds per update. Calculate the kernel portion per trial before taking medians. Switches count voluntary context switches per thousand replies. CPU and switch counts can move together without one causing the other.','')
row=table(reports,'Transport','Client','Server user','Server kernel','Client user','Client kernel','Server switches/1K','Client switches/1K')
compare(['two','three'],(e,m,v)=>row(e,m,v(t=>1e6*t.server_user_s/t.updates),
  v(t=>1e6*(t.cpu_s-t.server_user_s)/t.updates),v(t=>1e6*t.client_user_s/t.updates),
  v(t=>1e6*(t.client_cores*t.seconds-t.client_user_s)/t.updates),v(t=>1000*t.server_voluntary/t.updates,1),
  v(t=>1000*t.client_voluntary/t.updates,1)))
reports.push('','## Arrival schedule with three senders','',
  'Offered traffic is fixed for four seconds. Count verified replies by cutoff. Charge the complete drain to latency and CPU. Each request keeps its deadline when the group waits for its last arrival. Extra work costs at least 1 µs of client thread CPU per update. The last column counts trials meeting just the 500 µs scheduled p99 target at this rate. These are diagnostic rates below 300K/s.','')
row=table(reports,'Transport','Offer/s','Verified k/s','Server µs','Client µs','Dispatch p99 µs','Reply p99 µs','Scheduled p99 µs','Late at dispatch','Late at verification','p99 passes')
compare(schedule,(e,m,v,a)=>row(e,m,v(t=>t.verified_by_end/4000,3),v(t=>t.cpu_us_update),v(t=>t.client_us_update),
  v(t=>t.dispatch_p99_us,0),v(t=>t.p99_us,0),v(t=>t.scheduled_p99_us,0),v(t=>100*t.dispatch_miss_500us/t.updates)+'%',
  v(t=>100*t.scheduled_miss_500us/t.updates)+'%',a.filter(t=>t.scheduled_p99_us<500).length+'/3'))
reports.push('','## Where capacity is spent','',
  'Server kernel CPU is process CPU less user CPU. Capacity is measured over elapsed time including drain. Busiest sender is the largest per-thread CPU fraction. Delay is the busiest server thread’s runnable wait from Linux schedstat, divided by elapsed time. A disabled statistic can report zero. Steal is guest-wide. The last column counts voluntary server switches per 1,000 verified updates.','')
row=table(reports,'Transport','Offer/s','Server cores','Server kernel µs','Client cores','Busiest sender','Extra µs','Server delay','Guest steal','Switches/1K')
compare(schedule,(e,m,v,a)=>row(e,m,v(t=>t.server_cores),v(t=>(t.cpu_s-t.server_user_s)*1e6/t.updates),
  v(t=>t.client_cores),v(t=>100*t.busiest,1)+'%',v(t=>t.work,3),
  a.every(t=>t.server.busiest_ns>0)?v(t=>100*t.server.busiest_delay_ns/1e9/t.seconds)+'%':'n/a',
  a.every(t=>t.vm_steal_pct!==undefined)?v(t=>t.vm_steal_pct)+'%':'n/a',v(t=>1000*t.server_voluntary/t.updates,1)))
writeFileSync(join(dir,'summary.md'),reports.join('\n')+'\n')
