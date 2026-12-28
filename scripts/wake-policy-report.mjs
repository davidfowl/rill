// Keep measured trials, the identical-binary control and scheduler traces separate.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,table,median,sum} from './trial-tables.mjs'
import {checkCounters,checkPaired,natural,rill,target,rate,kernel} from './reply-checks.mjs'
import {reportControl} from './blind-baseline-report.mjs'
import {checkNetwork} from './linux-io-report.mjs'

const dir=process.argv[2], blind=join(dir,'blind')
const baseline=reportControl(blind), control=lines(blind,'manifest.txt'), m=lines(dir,'manifest.txt')
const [,sha,cpus]=m[0].match(/^revision=([0-9a-f]{40}) cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4$/)
assert.ok(control[0].startsWith('source='+sha+' harness='+sha+' '))
const workers=m[2].startsWith('study=worker-policy '), study=workers?'worker-policy':'wake-policy'
assert.equal(control[1],'study=paired315 cpus='+cpus+' policy=SCHED_'+(workers?'OTHER':'BATCH')+' warm=2 seconds=4 slack_ns=1 completions=fifo')
assert.equal(m[1],control[2])
assert.equal(m[2],'study='+study+' profiles=server-client paired=1 slack_ns=1 offers=150000,315000 loaded_ns=1000')
for(const l of lines(blind,'binaries.sha256')) assert.ok(m.includes(l),l)
// Preserve the identities of the tools used to collect the pre-migration archives.
const tools=m.some(l=>l.endsWith('/Placement.cs'))?['WakeTrace.cs','Placement.cs']:['wake-trace.py','wake-placement.py']
for(const name of ['Rill.Benchmarks.dll','aot-speed/RillAot','cpp-matched','tokio-matched','librill_wire.so',
  'compare-wake-policy.sh','trace-handoffs.sh',...tools,'RefreshLab.cs','RuntimePeer.cs','HandoffTrace.cs']) {
  const hashes=m.filter(l=>/^[0-9a-f]{64}  /.test(l)&&l.endsWith('/'+name)).map(l=>l.slice(0,64))
  assert.equal(hashes.length,name==='Rill.Benchmarks.dll'&&!workers?2:1,name)
  assert.equal(new Set(hashes).size,hashes.length)
}

if(workers) assert.ok(m.some(l=>l.endsWith('/ThreadPlacement.cs')))
const profiles=workers?['other-other','workers-other','batch-other']:['batch-batch','batch-other','other-other','other-batch']
const peers=workers?[rill]:[rill,'match-tokio','match-cpp'], names=['Rill','Tokio','C++ epoll']
const modes=['low','high','http','high-loaded','redis']
const trials=read(dir,'pressure'), lanes=read(dir,'lanes'), tcp=read(dir,'tcp')
const net=read(dir,'network'), placement=read(dir,'placement')
const key=t=>[t.profile,t.mode??t.work,t.engine??t.runtime,t.run].join('/')
const expected=[], ws=[], network=[]
for(const run of [1,2,3]) for(const i of modes.keys()) for(const k of peers.keys()) for(const l of profiles.keys()) {
  const j=(i+2*run-2)%5, p=(k+j+run-1)%peers.length, q=(l+p+j+run-1)%profiles.length
  const mode=modes[j], id=key({profile:profiles[q],mode,engine:peers[p],run})
  expected.push(id)
  if(mode==='http'||mode==='redis') network.push(id)
  else ws.push(id)
}
assert.deepEqual(placement.map(key),expected)
assert.deepEqual(net.map(key),network)
checkNetwork(net)
for(const a of [trials,tcp]) assert.deepEqual(a.map(key),ws)
assert.equal(lanes.length,trials.length*4)
for(const [i,t] of trials.entries()) checkPaired(t,lanes.filter(l=>key(l)===ws[i]),tcp[i])
for(const t of placement) {
  const [server,client]=t.profile.split('-').map(c=>c==='other'?0:3)
  assert.equal(t.server_policy,server)
  assert.equal(t.client_policy,client)
  if(workers || t.main_policy!==undefined) assert.equal(t.main_policy,t.profile.startsWith('workers-')?0:server)
  assert.equal(t.workers,4)
  assert.equal(t.clients,({http:8,redis:24})[t.mode]??4)
}

const out=[workers?'# Change only Rill’s network workers':'# Linux scheduler policy on each endpoint','',
  'Measured source `'+sha+'`. Four pinned pairs use Linux loopback. Each [policy check](placement.csv) covers every network worker and sender. '+
  'B means SCHED_BATCH and N means Linux’s normal SCHED_OTHER. The server is listed first. '+
  (workers?'W uses SCHED_BATCH on the four event loops only and checks that helpers retain SCHED_OTHER. ':'')+
  'In the ['+(workers?'N/N':'B/B')+' blind control](blind/summary.md) '+baseline.pairs+'/8 pairs passed all variation limits and '+
  baseline.sustained+'/16 trials verified at least 99% by cutoff.',
  baseline.qualified?'The calibration passed.':'**Calibration failed. Treat the results as diagnostic.**','']
const med=(rows,f,n=2)=>median(rows,f).toFixed(n)
const code=p=>p.split('-').map(c=>({other:'N',batch:'B',workers:'W'})[c]).join('/')
const demand=t=>(t.client_us_update+t.cpu_us_update)*t.rate/1e6
const per=(a,field)=>med(a,t=>1000*t[field]/t.updates,1)
for(const mode of ['high','high-loaded','low']) {
  const loaded=mode.endsWith('loaded')
  out.push('## '+(mode==='low'?'150K':'315K')+' updates/s with '+(loaded?'extra sender work':'ordinary senders'),'',
    'Medians of three runs. Verified rates stop at four seconds. Server and client CPU, late counts and p99 include the drain. '+
    'Demand extrapolates total logical CPUs at the offer using the measured CPU cost. '+
    'Scheduled p99 starts at intended arrival. Late means at least 500 µs. '+
    (loaded?'Each sender spent at least 1 µs of additional thread CPU per update. ':'')+
    (mode==='low'?'The offer is below the rate target.':'Pass requires over 300K verified/s, below 4.5 µs server CPU and below 500 µs scheduled p99.'),'')
  const row=table(out,'Stack','Policy','Verified K/s','Server µs','Kernel µs','Client µs','Demand','Dispatch p99 µs',
    'After dispatch p99 µs','Scheduled p99 µs','Late %','Pass /3')
  for(const [i,engine] of peers.entries()) for(const profile of profiles) {
    const a=trials.filter(t=>t.profile===profile && t.engine===engine && t.mode===mode)
    row(names[i],code(profile),med(a,rate,3),med(a,t=>t.cpu_us_update),med(a,kernel),med(a,t=>t.client_us_update),
      med(a,demand),median(a,t=>t.dispatch_p99_us),median(a,t=>t.p99_us),median(a,t=>t.scheduled_p99_us),
      med(a,t=>100*t.scheduled_miss_500us/t.updates,4),mode==='low'?'—':a.filter(target).length)
  }
  out.push('')
}
out.push('## Changing one endpoint at a time','',
  'Each count is the number of pairs in which the second policy had the lower value. '+
  'Nine pairs per row match the stack, rate, client workload and round. Ties count toward neither policy. '+
  'Switch columns use voluntary switches per verified update.','')
const pair=table(out,'Stack','First','Second','Server CPU','Client CPU','Server switches','Client switches',
  'Scheduled p99','Late fraction')
const comparisons=workers?[[0,1],[0,2],[2,1]]:[[0,3],[1,2],[0,1],[3,2]]
for(const [i,engine] of peers.entries()) for(const [from,to] of comparisons) {
  const pairs=trials.filter(t=>t.engine===engine && t.profile===profiles[from]).map(a=>
    [a,trials.find(b=>b.engine===a.engine && b.mode===a.mode && b.run===a.run && b.profile===profiles[to])])
  assert.equal(pairs.length,9)
  const lower=k=>pairs.filter(([a,b])=>b[k]<a[k]).length
  pair(names[i],code(profiles[from]),code(profiles[to]),...['cpu_us_update','client_us_update','server_voluntary',
    'client_voluntary','scheduled_p99_us','scheduled_miss_500us'].map(lower))
}
out.push('','## Switches at 315K/s with ordinary senders','',
  'Voluntary and involuntary context switches per 1,000 verified updates are per-process medians. '+
  'Unsent and outstanding count all three cutoffs. Misses sum over all replies. '+
  'A sender can miss dispatch while waiting for earlier replies or waiting to run.','')
const sw=table(out,'Stack','Policy','Server voluntary','Server involuntary','Client voluntary','Client involuntary',
  'Unsent','Outstanding','Late at dispatch','Newly late after dispatch')
for(const [i,engine] of peers.entries()) for(const profile of profiles) {
  const a=trials.filter(t=>t.profile===profile && t.engine===engine && t.mode==='high')
  const sent=sum(a,'dispatch_by_end'),late=sum(a,'dispatch_miss_500us')
  sw(names[i],code(profile),...['server_voluntary','server_involuntary','client_voluntary','client_involuntary'].map(k=>per(a,k)),
    sum(a,'updates')-sent,sent-sum(a,'verified_by_end'),late,sum(a,'scheduled_miss_500us')-late)
}
out.push('','## Ordinary writes and pipelined GETs','',
  'Medians of three trials. Eight HTTP clients verify 1 MiB objects. Each of 24 Redis clients checks 16 replies per batch. '+
  'Balance is the slowest client’s operation count as a percentage of the fastest in the same run.','')
const nw=table(out,'Stack','Policy','HTTP Gbit/s','Server µs/body','Client µs/body','p99 µs','Balance %',
  'Redis M/s','Server ns/GET','Client ns/GET','Batch p99 µs','Balance %')
const balance=t=>100*t.slowest_client_ops/t.fastest_client_ops
for(const [i,engine] of peers.entries()) for(const profile of profiles) {
  const select=w=>net.filter(t=>t.profile===profile && t.runtime===engine && t.work===w)
  const h=select('http'),r=select('redis')
  nw(names[i],code(profile),med(h,t=>t.body_gbps),med(h,t=>t.cpu_us_op),med(h,t=>t.client_us_op),median(h,t=>t.p99_us),
    med(h,balance,1),med(r,t=>t.ops_s/1e6,3),med(r,t=>t.cpu_us_op*1000,1),med(r,t=>t.client_us_op*1000,1),
    median(r,t=>t.p99_us),med(r,balance,1))
}

out.push('','## Server resident memory','',
  'Medians in MiB across three runs. WebSocket samples bracket the 315K/s workload with ordinary senders, '+
  'from after warm-up through drain. HTTP and Redis show end-of-run RSS. '+
  'These process snapshots exclude kernel socket buffers and do not measure allocations.','')
const rss=table(out,'Stack','Policy','WebSocket start','WebSocket end','HTTP end','Redis end')
for(const [i,engine] of peers.entries()) for(const profile of profiles) {
  const a=trials.filter(t=>t.profile===profile && t.engine===engine && t.mode==='high')
  assert.ok(a.every(t=>t.rss_before_MiB>0 && t.rss_after_MiB>0))
  const end=w=>med(net.filter(t=>t.profile===profile && t.runtime===engine && t.work===w),t=>t.rss_end_MiB)
  rss(names[i],code(profile),med(a,t=>t.rss_before_MiB),med(a,t=>t.rss_after_MiB),end('http'),end('redis'))
}

if(!workers) reportHandoffs()
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log(out.join('\n'))

function reportHandoffs() {
  const probe=read(dir,'probe'),trace=read(dir,'handoff',['phase'])
  const order=['batch-batch','other-batch','other-other','batch-other']
  assert.deepEqual(probe.map(t=>t.profile),order)
  assert.equal(trace.length,order.length*6)
  const status=m.filter(l=>l.startsWith('trace ')).map(l=>l.split(' '))
  assert.deepEqual(status.map(l=>l[1]),order)
  out.push('','## Diagnostic windows on one Rill worker and sender','',
    'A separate build timestamps complete FIFO groups on sender 0. Pace includes refill and waiting until the last target is due. '+
    'Send runs from first dispatch until all writes return. Verify includes reads and state checks. '+
    'Each measured group starts after the previous verification. The first group is excluded. '+
    'Late first counts groups whose first dispatch was at least 500 µs late. These windows are outside the ranking.','',
    'When perf ran, only complete groups in the common clock interval enter this table. '+
    'Running means scheduled on CPU, runnable includes waiting for CPU after wakeup, and sleeping ends at a recorded wakeup. '+
    'A missing wakeup leaves an unknown interval. A dash means no scheduler trace. '+
    'State times are averages in µs per group in the named sender phase.','')
  const phase=table(out,'Policy','Groups','Late first','Sender phase','Duration µs','Sender running','Sender runnable',
    'Sender sleeping','Sender unknown','Worker running','Worker runnable','Worker sleeping','Worker unknown')
  for(const [i,p] of probe.entries()) {
    assert.ok(p.engine===rill && p.rate===315000 && p.run===1 && p.workers===4 && p.senders===4 &&
      p.window===16 && p.refill===16 && p.completions==='fifo' && p.pacing==='pooled-sleep')
    checkCounters({...p,primer:39375},true)
    const group=trace.filter(t=>t.profile===p.profile), kind=status[i][2], sampled=kind==='recorded'
    assert.ok(['recorded','disabled','unavailable','lost'].includes(kind))
    const extract=(side,name)=>group.find(t=>t.side===side && t.phase===name)
    assert.equal(group.length,6)
    for(const t of group) {
      for(const [key,n] of Object.entries(t)) if(!['profile','side','phase'].includes(key)) assert.ok(natural(n))
      assert.ok(t.groups>0 && t.groups===group[0].groups && t.late_first<=t.groups &&
        t.late_first===group[0].late_first && t.elapsed_ns>0)
      assert.equal(t.running_ns+t.runnable_ns+t.sleeping_ns+t.unknown_ns,t.elapsed_ns)
      if(!sampled) assert.ok(t.unknown_ns===t.elapsed_ns && t.sleep_switches+t.preemptions+t.wakeups===0)
    }
    for(const side of ['client','server']) {
      const a=group.filter(t=>t.side===side)
      assert.ok(sum(a,'elapsed_ns')<=p.seconds*1e9)
      if(sampled) assert.ok(sum(a,'running_ns')>0 && sum(a,'wakeups')>0)
    }
    for(const name of ['pace','send','verify']) {
      const a=extract('client',name), b=extract('server',name)
      assert.equal(a.elapsed_ns,b.elapsed_ns)
      assert.ok(a.running_ns+b.running_ns<=a.elapsed_ns)
      const mean=n=>(n/a.groups/1000).toFixed(2)
      const states=t=>[t.running_ns,t.runnable_ns,t.sleeping_ns,t.unknown_ns].map(v=>sampled?mean(v):'—')
      phase(code(p.profile),a.groups,a.late_first,name,mean(a.elapsed_ns),...states(a),...states(b))
    }
  }
  out.push('','See the [trace status](manifest.txt), [phase totals](handoff.csv) and [separate pressure trials](probe.csv).')
}
