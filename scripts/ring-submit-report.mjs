// The same executable selects epoll or either submission policy at startup.
// Keep the instrumented build and its full-lifetime counters out of timed rows.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,table,median,sum,near} from './trial-tables.mjs'
import {checkPaired,rill,target,natural,kernel,rate} from './reply-checks.mjs'
import {reportControl} from './blind-baseline-report.mjs'

const dir=process.argv[2], blind=join(dir,'blind')
const baseline=reportControl(blind), control=lines(blind,'manifest.txt'), m=lines(dir,'manifest.txt')
const [,sha,cpus]=m[0].match(/^revision=([0-9a-f]{40}) cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4$/)
assert.ok(control[0].startsWith('source='+sha+' harness='+sha+' '))
assert.equal(control[1],'study=paired315 cpus='+cpus+' policy=SCHED_BATCH warm=2 seconds=4 slack_ns=1 completions=fifo')
assert.equal(control[2],m[1])
assert.equal(control[4],'io=ring')
assert.equal(m[2],'sessions=4096 policy=batch paired=1 slack_ns=1 offers=150000,315000 loaded_ns=1000')
for(const l of lines(blind,'binaries.sha256')) assert.ok(m.includes(l),l)
for(const file of ['cpp-matched','tokio-matched','librill_wire.so','Rill.Benchmarks.dll','aot-speed/RillAot',
  'PollRing.cs','UringPoll.cs','compare-ring-submit.sh','RefreshLab.cs']) {
  const ids=m.filter(l=>/^[0-9a-f]{64}  /.test(l)&&l.endsWith('/'+file)).map(l=>l.slice(0,64))
  assert.equal(ids.length,file==='aot-speed/RillAot'?2:1,file)
  assert.equal(ids.length,new Set(ids).size)
}

const trials=read(dir,'pressure'), lanes=read(dir,'lanes'), tcp=read(dir,'tcp'), counts=read(dir,'counts')
const network=read(dir,'network'), idle=read(dir,'resident')
const profiles=['epoll','ring','batch','tokio','cpp']
const names=['Rill epoll','Rill immediate','Rill batched','Tokio','C++ epoll']
const modes=['low','high','http','low-loaded','high-loaded','redis','idle']
const ws=[], net=[], rss=[]
const key=t=>[t.profile,t.engine??t.runtime,t.run,t.mode??t.work??t.connections].join('/')
for(const run of [1,2,3]) for(const i of modes.keys()) for(const k of profiles.keys()) {
  const j=(i+2*run-2)%7, mode=modes[j], p=(k+j+2*run-2)%5
  const profile=profiles[p], engine=p<3?rill:'match-'+profile
  const id=n=>key({profile,engine,run,mode:n})
  if(mode==='idle') rss.push(...[1,1024,4096].map(id))
  else if(['http','redis'].includes(mode)) net.push(id(mode))
  else ws.push(id(mode))
}
for(const rows of [trials,tcp]) assert.deepEqual(rows.map(key),ws)
assert.deepEqual(network.map(key),net)
assert.deepEqual(idle.map(key),rss)
assert.equal(lanes.length,ws.length*4)
for(const [i,t] of trials.entries()) {
  checkPaired(t,lanes.filter(l=>key(l)===ws[i]),tcp[i])
}
for(const t of network) {
  const http=t.work==='http', ops=t.operations
  assert.ok(t.workers===4 && t.clients===(http?8:24) && t.warm_s===2 && t.seconds>=4 && t.layout==='paired')
  assert.ok(t.slowest_client_ops>0 && t.slowest_client_ops*t.clients<=ops && t.fastest_client_ops*t.clients>=ops &&
    ops%(http?1:16)===0 && t.rss_end_MiB>0 && t.p99_us>0 && t.p99_us<=t.p999_us && t.cpu_s>0 && t.client_cpu_s>0)
  near(t.ops_s,ops/t.seconds)
  near(t.body_gbps,t.ops_s*(http?1048576:64)*8e-9)
  near(t.cpu_us_op,t.cpu_s*1e6/ops)
  near(t.client_us_op,t.client_cpu_s*1e6/ops)
}
for(const t of idle) assert.ok(t.workers===4 && t.idle_ms===300000 && t.rss_KiB>=t.pss_KiB && t.pss_KiB>=t.private_KiB && t.private_KiB>0)
assert.deepEqual(counts.map(t=>t.profile),['ring','batch'].flatMap(p=>Array(4).fill(p)))
for(const q of counts) {
  assert.ok(['reads','enters','waits','groups','largest'].every(k=>natural(q[k])) && q.reads>0 && q.enters>0)
  if(q.profile==='ring') assert.ok(q.largest===0 && q.groups===0 && q.enters>=q.reads)
  else assert.ok(q.largest>1 && q.largest<=8 && q.groups>0 && q.enters>=q.groups &&
    q.reads>q.groups && q.reads<=q.groups*q.largest)
}

const out=['# How often does a worker enter the ring?','',
  'Source `'+sha+'`. The [blind immediate control](blind/summary.md) met all variation limits in '+baseline.pairs+
    '/8 pairs. '+baseline.sustained+'/16 runs verified at least 99% by cutoff.',
  baseline.qualified?'Calibration passed.':'**Calibration failed. Use this run for diagnosis only.**','',
  'Medians of three trials with four pinned worker and client pairs on Linux loopback. Each process warms for two seconds. '+
  'Verified rates count replies checked by the four-second cutoff. CPU and scheduled latency include the drain. '+
  'The loaded client spends at least one extra microsecond of thread CPU per update. Busy is the busiest sender’s CPU fraction. '+
  'Late counts replies at least 500 µs after the intended arrival. Met requires over 300K/s, under 4.5 µs of server CPU per update and scheduled p99 below 500 µs.','']
const med=(rows,f,n=2)=>median(rows,f).toFixed(n)
const range=(a,f)=>Math.min(...a.map(f))+'–'+Math.max(...a.map(f))
for(const band of ['low','high']) {
  out.push('## '+(band==='low'?'150K':'315K')+' offered updates/s','')
  const row=table(out,'Server','Client','Verified K/s','Server µs','Kernel µs','Client µs','Busy %','Dispatch p99 µs',
    'After dispatch p99 µs','Scheduled p99 µs','Scheduled range µs','Late %','Met /3')
  for(const mode of [band,band+'-loaded']) for(const [i,p] of profiles.entries()) {
    const a=trials.filter(t=>t.profile===p && t.mode===mode)
    row(names[i],mode===band?'Ordinary':'Loaded',med(a,rate,3),med(a,t=>t.cpu_us_update),med(a,kernel),
      med(a,t=>t.client_us_update),med(a,t=>100*t.busy,1),median(a,t=>t.dispatch_p99_us),median(a,t=>t.p99_us),
      median(a,t=>t.scheduled_p99_us),range(a,t=>t.scheduled_p99_us),med(a,t=>100*t.scheduled_miss_500us/t.updates,4),
      band==='high'?a.filter(target).length:'—')
  }
  out.push('')
}
const pairs=trials.filter(t=>t.profile==='batch')
const lower=(a,b)=>pairs.filter(t=>{
  const cost=p=>trials.find(q=>q.profile===p && q.run===t.run && q.mode===t.mode).cpu_us_update
  return cost(a)<cost(b)
}).length
const high=trials.filter(t=>t.rate===315000)
const cores=med(high.filter(t=>t.mode==='high' && t.profile==='epoll'),t=>(t.cpu_us_update+t.client_us_update)*.315)
out.push('Across all four client conditions, batching took less server CPU per update than immediate submission in '+
  lower('batch','ring')+'/'+pairs.length+' matched runs. Epoll took less than batching in '+
  lower('epoll','batch')+'/'+pairs.length+'. Compare within a round and condition.','',
  'At 315K/s, '+sum(high,'dispatch_miss_500us')+' of '+sum(high,'scheduled_miss_500us')+
  ' late replies were already late at dispatch across all five servers and both client loads. '+
  'At the observed CPU cost the ordinary Rill epoll pair would need '+cores+
  ' logical CPUs at the offered rate. This extrapolation assumes unchanged costs.','',
  '## Ordinary HTTP, Redis GET and idle WebSockets','',
  'HTTP serves 1 MiB bodies to eight clients. Redis has 24 clients issuing groups of 16 verified GETs. '+
  'Idle RSS includes the whole server process with 4,096 upgraded connections and five-minute idle deadlines.','')
const row=table(out,'Server','HTTP Gbit/s','Server µs/body','Client µs/body','HTTP p99 µs','Redis M/s','Server ns/GET',
  'Client ns/GET','Redis batch p99 µs','Idle RSS MiB','Idle PSS MiB')
for(const [i,p] of profiles.entries()) {
  const byWork=work=>network.filter(t=>t.profile===p && t.work===work)
  const h=byWork('http'), r=byWork('redis'), a=idle.filter(t=>t.profile===p && t.connections===4096)
  row(names[i],med(h,t=>t.body_gbps),med(h,t=>t.cpu_us_op),med(h,t=>t.client_us_op),median(h,t=>t.p99_us),
    med(r,t=>t.ops_s/1e6,3),med(r,t=>t.cpu_us_op*1000,1),med(r,t=>t.client_us_op*1000,1),median(r,t=>t.p99_us),
    med(a,t=>t.rss_KiB/1024),med(a,t=>t.pss_KiB/1024))
}
out.push('','## Diagnostic syscall counts','',
  'One separate build at 315K/s. Totals across all four workers include handshakes, warm-up, drain and shutdown. '+
  'Entries count all io_uring_enter calls including wakes and cancellation. Reads count asynchronous receive requests. '+
  'The ratio can exceed one. These are independent runs with different amounts of work in warm-up.','')
const stat=table(out,'Server','Reads','Enters','Enters/read','ppoll','Reads/group','Max group')
for(const p of ['ring','batch']) {
  const a=counts.filter(t=>t.profile===p)
  stat(names[profiles.indexOf(p)],sum(a,'reads'),sum(a,'enters'),(sum(a,'enters')/sum(a,'reads')).toFixed(3),
    sum(a,'waits'),p==='ring'?1:(sum(a,'reads')/sum(a,'groups')).toFixed(2),p==='ring'?1:Math.max(...a.map(t=>t.largest)))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log(out.join('\n'))
