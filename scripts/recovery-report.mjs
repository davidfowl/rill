// Calibrate the same binaries, then reconcile every timed arrival with
// its lane and the phase, recovery and refill counters in diagnostic runs.
import assert from 'node:assert/strict'
import {reportControl} from './blind-baseline-report.mjs'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {lines,read,sum,median,table} from './trial-tables.mjs'
import {checkCounters,checkLanes,kernel,natural,rate,rill,target} from './reply-checks.mjs'

const dir=process.argv[2], blind=join(dir,'blind')
const baseline=reportControl(blind)
const manifest=lines(dir,'manifest.txt')
const [,revision,cpus]=manifest[0].match(/^revision=([a-f0-9]{40}) profile=recovery cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4$/)
assert.equal(manifest[1],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
assert.equal(manifest[2],'sessions=4096 paired=4 policy=batch window=16,32 idle_ms=3000 slack_ns=1')
const control=lines(blind,'manifest.txt')
assert.ok(control[0].startsWith('source='+revision+' harness='+revision+' '))
assert.equal(control[1],'study=paired315 cpus='+cpus+' policy=SCHED_BATCH warm=2 seconds=4 slack_ns=1 completions=fifo')
assert.equal(control[2],manifest[1])
for (const line of lines(blind,'binaries.sha256')) {
  if(!line.endsWith('.bin')) assert.ok(manifest.includes(line.replace('  artifacts/peers/aot-speed/','  ./artifacts/peers/aot-speed/')),line)
}
for (const path of ['Rill.Benchmarks.dll','tokio-matched','cpp-matched','RecoveryProbe.cs','SenderGaps.cs','compare-independent.sh'])
  assert.equal(manifest.filter(s=>/^[0-9a-f]{64}  /.test(s) && s.endsWith('/'+path)).length,path.endsWith('.dll')?2:1)
const trials=read(dir,'pressure'), lanes=read(dir,'lanes'), bursts=read(dir,'catchup')
const phases=read(dir,'phases'), gaps=read(dir,'gaps'), samples=read(dir,'recovery'), refills=read(dir,'refills')
const engines=[rill,'match-tokio','match-cpp'], names=['Rill','Tokio','C++ epoll']
const traced=['low-trace','low-pause','high-trace','high-pause']
const plain=['high','high-loaded']
const policies=['full','catchup','wide']
const key=t=>[t.profile,t.mode,t.engine,t.run,t.refill,t.completions,t.window,t.pacing].join('/')
const rotation=[]
function add(run,mode,engine,policy) {
  rotation.push(key({profile:'recovery',mode,engine,run,refill:policy==='wide'?32:16,completions:'fifo',
    window:policy==='full'?16:32,pacing:policy==='catchup'?'pooled-catchup':'pooled-sleep'}))
}
for(const run of [1,2,3]) for(const i of traced.keys()) {
  const j=(i+run-1)%4
  for(const k of [0,1]) add(run,traced[j],rill,policies[(k+j+run-1)%2])
}
for(const run of [1,2,3]) for(const i of [0,1]) {
  const j=(i+run-1)%2
  for(const k of engines.keys()) for(const n of policies.keys())
    add(run,plain[j],engines[(j+run-1+k)%3],policies[(n+run-1+j+k)%3])
}
assert.equal(new Set(rotation).size,78)
assert.deepEqual(trials.map(key),rotation)
const four=k=>Array(4).fill(k)
assert.deepEqual(lanes.map(key),rotation.flatMap(four))
assert.deepEqual(bursts.map(key),rotation.filter(k=>k.endsWith('pooled-catchup')).flatMap(four))
const diag=rotation.slice(0,24).flatMap(four)
for(const csv of [samples,refills]) assert.deepEqual(csv.map(key),diag)
assert.deepEqual(phases.map(key),diag.flatMap(k=>Array(6).fill(k)))
assert.deepEqual(gaps.map(key),diag.flatMap(four))
const phaseNames=['Start','Pace','Send','Verify','Other','Accumulated']
const laneKey=t=>key(t)+'/'+t.lane
const index=rows=>Map.groupBy(rows,laneKey)
const byBurst=index(bursts),bySample=index(samples),byRefill=index(refills),byPhase=index(phases),byGap=index(gaps)
for(const t of trials) {
  const rows=lanes.filter(l=>key(l)===key(t))
  assert.equal(t.rate,t.mode.startsWith('low')?150000:315000)
  assert.ok(t.senders===4 && t.workers===4 && t.held===undefined && t.released===undefined)
  checkCounters(t,true)
  checkLanes(t,rows)
  const diagnostic=traced.includes(t.mode)
  t.policy=t.pacing==='pooled-catchup'?'catchup':t.window===32?'wide':'full'
  t.expanded=0
  const counts=[]
  for(const lane of rows) {
    const id=laneKey(lane), expanded=byBurst.get(id)
    let groups=0,n=0
    if(t.policy==='catchup') {
      assert.equal(expanded.length,1)
      groups=expanded[0].groups
      n=expanded[0].expanded
      assert.ok(natural(groups) && natural(n) && groups*31<=n && n<=groups*32 && n<=lane.updates)
      t.expanded+=n
    }
    if(!diagnostic) continue
    const p=byPhase.get(id), g=byGap.get(id), r=byRefill.get(id), q=bySample.get(id)
    assert.deepEqual(p.map(x=>x.work),phaseNames)
    assert.deepEqual(g.map(x=>x.work),phaseNames.slice(1,-1))
    assert.equal(sum(p,'late'),lane.dispatch_misses)
    for(const phase of p) {
      assert.ok(phase.hz===1e9 && phase.longest<=phase.late && phase.onsets<=phase.late &&
        phase.long_ticks<=phase.ticks && phase.long_ticks>=phase.long_count*500000)
    }
    for(const [i,x] of g.entries()) {
      assert.equal(x.count,p[i+1].long_count)
      assert.equal(x.gap_ns,p[i+1].long_ticks)
      assert.ok(x.gap_ns<=x.bracket_ns && x.with_voluntary<=Math.min(x.count,x.voluntary) &&
        x.with_involuntary<=Math.min(x.count,x.involuntary))
    }
    assert.equal(r.length,1)
    const f=r[0]
    assert.equal(f.updates,lane.updates)
    assert.equal(f.prior_start+f.prior_finish+f.between+f.sending,lane.dispatch_misses)
    assert.equal(f.verifying+lane.dispatch_misses,lane.scheduled_misses)
    assert.ok(f.groups>=groups && f.updates-n<=(f.groups-groups)*16 && f.busy_ns<=sum(p,'ticks'))
    assert.equal(q.length,1)
    const s=q[0]
    assert.ok(s.prior_late<=s.prior && s.following_dispatch<=s.following_late &&
      s.following_late<=s.following && s.following_dispatch<=lane.dispatch_misses &&
      s.prior_late+s.following_late<=lane.scheduled_misses)
    counts.push(s)
  }
  if(diagnostic) {
    assert.equal(sum(counts,'inside'),t.rate*32/1000)
    assert.equal(sum(counts,'prior'),t.rate*320/1000)
    assert.equal(sum(counts,'following'),t.rate*320/1000)
    for(const k of ['prior_late','following_late','following_dispatch']) t[k]=sum(counts,k)
  }
}

const out=['# WebSocket backlog recovery','',
  'Source `'+revision+'`. In the [identical-binary control](blind/summary.md), '+baseline.pairs+'/8 pairs passed all variation limits and '+baseline.sustained+'/16 trials met the delivery floor.',
  baseline.qualified?'The control met the repeatability limits.':'**The control failed. These measurements cannot establish a performance win.**',
  'Full drains 16 positions. Wide drains 32. Catchup drains 16 unless at least 128 unclaimed arrivals are due, then it can drain 32.','',
  '## Optimized client, 315K/s','',
  'Each row shows medians of three runs. Rate counts replies verified in four seconds. CPU and latency include every reply through drain.',
  'Loaded trials add at least 1 µs of sender CPU per update. Expanded is the share of updates served in larger catch-up groups.',
  'Met counts trials above 300K verified/s with server CPU below 4.5 µs and scheduled p99 below 500 µs.','']
const main=table(out,'Server','Load','Client','K/s','Server µs','Kernel µs','Client µs','RSS MiB','Min/max progress','Expanded %','Dispatch p99 µs','Scheduled p99 µs','Range µs','Late %','Met /3')
for(const [i,engine] of engines.entries()) for(const mode of plain) for(const policy of policies) {
  const rows=trials.filter(t=>t.mode===mode && t.engine===engine && t.policy===policy)
  const m=(f,d=2)=>median(rows,f).toFixed(d)
  const p=rows.map(t=>t.scheduled_p99_us)
  main(names[i],mode==='high'?'base':'loaded',policy,m(rate,3),m(t=>t.cpu_us_update),m(kernel),m(t=>t.client_us_update),
    m(t=>t.rss_after_MiB),m(t=>t.least/t.most,3),m(t=>100*t.expanded/t.updates),m(t=>t.dispatch_p99_us,0),
    m(t=>t.scheduled_p99_us,0),Math.min(...p)+'–'+Math.max(...p),m(t=>100*t.scheduled_miss_500us/t.updates),rows.filter(target).length)
}
out.push('','## Rill diagnostic client','',
  'Trace uses the original schedule. Pause holds groups due during each of 16 two-millisecond intervals.',
  'Before and after count misses among arrivals in the adjacent 20 ms on each side. They exclude the pauses themselves.',
  'The last column lists after counts in trial order. Other values are medians.','')
const recovery=table(out,'Rate','Mode','Client','Expanded %','P99 µs','Updates each side','Before','After','Already late at dispatch after','After by run')
for(const mode of traced) for(const policy of policies.slice(0,2)) {
  const rows=trials.filter(t=>t.mode===mode && t.policy===policy)
  const m=k=>median(rows,t=>t[k])
  recovery(m('rate'),mode,policy,(100*m('expanded')/m('updates')).toFixed(2),m('scheduled_p99_us'),
    m('rate')*320/1000,m('prior_late'),m('following_late'),m('following_dispatch'),rows.map(t=>t.following_late).join(', '))
}
out.push('','## Long intervals in the unpaused full FIFO control','',
  'Totals across all four sender threads and all three runs at each rate. Phase duration is at least 500 µs.',
  'The counter brackets include surrounding work. Runnable time is Linux run queue delay. Switch counts are numbers of intervals containing that switch type.',
  'Late starts count dispatches in streaks classified by the longest interval preceding the first miss. Accumulated means no single interval exceeded the threshold.','')
const gap=table(out,'Rate','Phase','Long intervals','Gap ms','Bracket ms','CPU ms','Runnable ms','Voluntary','Involuntary','Late starts')
for(const mode of ['low-trace','high-trace']) for(const phase of phaseNames) {
  const pick=t=>t.mode===mode && t.window===16 && t.work===phase
  const g=gaps.filter(pick), p=phases.filter(pick)
  const ms=k=>g.length?(sum(g,k)/1e6).toFixed(2):'—'
  gap(mode==='low-trace'?150000:315000,phase,sum(p,'long_count'),(sum(p,'long_ticks')/1e6).toFixed(2),
    ms('bracket_ns'),ms('cpu_ns'),ms('runnable_ns'),g.length?sum(g,'with_voluntary'):'—',
    g.length?sum(g,'with_involuntary'):'—',sum(p,'late'))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log('Verified 16 controls, 24 diagnostic and 54 optimized trials on '+cpus)
