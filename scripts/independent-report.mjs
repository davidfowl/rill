// Never combine the delay fixture and the normal server in a comparison.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,median,table} from './trial-tables.mjs'
import {rill,checkCounters,checkLanes,rate,target,kernel} from './reply-checks.mjs'

const dir=process.argv[2], manifest=lines(dir,'manifest.txt')
const [,revision,profile,cpus]=manifest[0].match(/^revision=([a-f0-9]{40}) profile=(probe|plain) cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4$/)
assert.equal(new Set(cpus.split(',').map(Number)).size,4)
assert.equal(manifest[1],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
assert.equal(manifest[2],'sessions=4096 paired=4 policy=batch window=16 idle_ms=3000 slack_ns=1')
const probe=profile==='probe'
const hashes=manifest.filter(s=>/^[0-9a-f]{64}  /.test(s))
for(const file of ['Rill.Benchmarks.dll','Rill.dll','aot-speed/RillAot','librill_wire.so','compare-independent.sh',
  'ArrivalBatch.cs','RefreshLab.cs','Peer.cs','MatchedProtocol.cs',...(probe?[]:['tokio-matched','cpp-matched'])])
  assert.equal(hashes.filter(s=>s.endsWith('/'+file)).length,1,file)
const trials=read(dir,'pressure'), lanes=read(dir,'lanes')
const engines=probe?[rill]:[rill,'match-tokio','match-cpp']
const modes=probe?['low','low-delay','high','high-delay']:['high','high-loaded']
const orders=probe?['full','fifo','ready','ready-all']:['full','ready-all']
const key=t=>[t.profile,t.mode,t.engine,t.run,t.refill,t.completions].join('/')
const rotation=[]
for(const run of [1,2,3]) for(const i of modes.keys()) {
  const j=(i+run-1)%modes.length
  for(const k of engines.keys()) for(const n of orders.keys()) {
    const engine=engines[(j+run-1+k)%engines.length]
    const order=orders[(n+run+j+(probe?-1:k))%orders.length]
    rotation.push(key({profile,mode:modes[j],engine,run,refill:order==='full'?16:8,completions:order==='full'?'fifo':order}))
  }
}
assert.equal(new Set(rotation).size,probe?48:36)
assert.deepEqual(trials.map(key),rotation)
assert.deepEqual(lanes.map(key),rotation.flatMap(k=>Array(4).fill(k)))
for(const t of trials) {
  assert.equal(t.rate,t.mode.startsWith('low')?150000:315000)
  assert.equal(t.pacing,'pooled-sleep')
  assert.ok(t.workers===4 && t.senders===4 && t.window===16)
  checkCounters(t,true)
  checkLanes(t,lanes.filter(l=>key(l)===key(t)))
  const held=probe?(t.mode.endsWith('-delay')?Math.floor(t.updates/2048):0):undefined
  assert.equal(t.held,held)
  assert.equal(t.released,held)
  if(held) assert.ok(t.scheduled_miss_500us>=held)
  if(t.completions==='fifo') assert.equal(t.client_polls,undefined)
  else assert.ok(t.client_polls>=Math.ceil(t.updates/t.window))
}
const out=['# '+(probe?'Injected reply delay':'Client CPU reserve')+' on four shared CPUs','',
  'Revision `'+revision+'`. Each row summarizes three separate processes. All 4,092 live sessions progressed and four expired per trial.',
  'Rate counts verified updates by the four-second cutoff. Latency starts at the intended arrival and includes the drain.',
  'The p99 range covers all three runs. Other measurements are medians. The last column counts trials meeting all three WebSocket rate, CPU and p99 thresholds.','',
  probe?'Delay rows hold every 2,048th measured reply for at least 2 ms. All holds were released.':
    'Loaded rows add at least 1 µs of measured sender CPU per update. The same direct client drives all three servers.','',
  'Full waits for 16 FIFO positions. FIFO and ready wait for eight in send or epoll order. Ready-all also finishes the returned epoll batch.',
  'Thresholds are over 300K verified/s, under 4.5 µs server CPU per update and under 500 µs scheduled p99 in the same trial.','']
const row=table(out,'Server','Offer/s','Condition','Client','Verified K/s','Server µs','Client µs','Dispatch p99 µs','Scheduled p99 µs','Range µs','Late %','Met /3')
const cpu=[], costs=[], budget=4e6/315000
const select=(engine,mode,order)=>trials.filter(t=>t.engine===engine && t.mode===mode &&
  (t.refill===16?'full':t.completions)===order)
for(const [i,engine] of engines.entries()) for(const mode of modes) for(const order of orders) {
  const group=select(engine,mode,order)
  assert.equal(group.length,3)
  const m=(f,d=2)=>median(group,f).toFixed(d)
  const p=group.map(t=>t.scheduled_p99_us)
  const tags=[['Rill','Tokio','C++ epoll'][i],group[0].rate,mode.split('-')[1]??'base',order]
  row(...tags,m(rate,3),m(t=>t.cpu_us_update),m(t=>t.client_us_update),m(t=>t.dispatch_p99_us,0),
    m(t=>t.scheduled_p99_us,0),Math.min(...p)+'–'+Math.max(...p),m(t=>100*t.scheduled_miss_500us/t.updates),group.filter(target).length)
  cpu.push([...tags,m(kernel),m(t=>100*t.busy,1),m(t=>t.work),m(t=>t.rss_after_MiB),
    m(t=>t.least/t.most,3),m(t=>100*t.dispatch_miss_500us/t.updates),m(t=>100*(t.scheduled_miss_500us-t.dispatch_miss_500us)/t.updates)])
  if(!probe) {
    const user=t=>t.client_user_s*1e6/t.updates
    const total=t=>t.client_us_update+t.cpu_us_update
    costs.push([tags[0],tags[2],order,m(t=>t.server_user_s*1e6/t.updates,3),m(kernel,3),m(user,3),
      m(t=>t.client_us_update-user(t),3),m(total,3),group.filter(t=>total(t)<=budget).length])
  }
}
out.push('','Kernel CPU is process CPU less user time. Busy is the busiest sender thread as a fraction of elapsed time.',
  'RSS is the active server after the drain. Progress compares the least and most updated live sessions.',
  'The miss columns split all arrivals by whether their deadline had already elapsed at dispatch.','')
const detail=table(out,'Server','Offer/s','Condition','Client','Server kernel µs','Busy %','Extra CPU µs','RSS MiB','Progress','Late at send %','Late after send %')
for(const a of cpu) detail(...a)
if(probe) {
  out.push('','## Misses outside the delayed replies','',
    'Subtract the known holds from the delayed trial. Exclude the same ordinals from its control, where their individual lateness is unknown.',
    'Each interval bounds the difference in misses on the remaining updates in one round. Positive values mean more misses with holds.',
    'These are counting bounds. They include run-to-run variation and give no statistical confidence level.','')
  const misses=table(out,'Offer/s','Client','Holds per run','Other updates','Unmarked late with holds (median)','Difference 1','Difference 2','Difference 3')
  for(const mode of ['low','high']) for(const order of orders) {
    const base=select(rill,mode,order), delayed=select(rill,mode+'-delay',order)
    const other=t=>t.scheduled_miss_500us-t.held
    const held=delayed[0].held, count=base[0].updates-held
    misses(base[0].rate,order,held,count,median(delayed,other),...base.map((b,i)=>{
      const late=other(delayed[i])
      const low=late-Math.min(count,b.scheduled_miss_500us)
      const high=late-Math.max(0,b.scheduled_miss_500us-held)
      return low===high?low:'['+low+', '+high+']'
    }))
  }
} else {
  out.push('','## CPU budget at the offered rate','',
    'Four logical CPUs supply '+budget.toFixed(3)+' µs per arrival at 315K/s before other work.',
    'The combined cost is calculated per trial before taking medians. Kernel time is process CPU minus user time.',
    'Staying within budget alone cannot establish headroom. Scheduling delays and uneven load can still cause misses.','')
  const cost=table(out,'Server','Condition','Client','Server user µs','Server kernel µs','Client user µs','Client kernel µs','Combined µs','Within budget /3')
  for(const a of costs) cost(...a)
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log('Validated '+trials.length+' trials and '+lanes.length+' sender rows for '+profile)
