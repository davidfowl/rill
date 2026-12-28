import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,sum,median,table} from './trial-tables.mjs'
import {rill,natural,config,target,checkTrial,checkTasks,kernel,rate,latency,switches} from './reply-checks.mjs'

const dir=process.argv[2], {revision,cpu}=config(dir,true)
const trials=read(dir,'pressure'), replies=read(dir,'replies'), tasks=read(dir,'tasks'), lanes=read(dir,'lanes')
const engines=[rill,'match-tokio','match-cpp'], names=['Rill','Tokio','C++ epoll']
const modes=['two','split','shared-loaded','three','split-loaded','shared']
const orders=['single','fifo','tail']
const key=t=>[t.profile,t.mode,t.engine,t.run,t.refill,t.completions].join('/')
const one=t=>t.mode==='two'||t.mode==='three'
const expected=[]
function add(profile,mode,engine,run,order) {
  const refill=order==='single'?1:mode==='two'?24:16
  expected.push({profile,mode,engine,run,refill,completions:order==='tail'?'tail':'fifo',order})
}
for(const run of [1,2]) for(const m of ['two','three'])
  for(const order of run===1?orders:orders.toReversed()) add('probe',m,rill,run,order)
for(let run=1;run<=3;run++) for(let i=0;i<6;i++) {
  const j=(i+2*run-2)%6, m=modes[j]
  for(let k=0;k<3;k++) {
    const e=engines[(j+run-1+k)%3]
    if(one({mode:m})) for(const n of [0,1,2]) add('plain',m,e,run,orders[(n+run+j+2*k)%3])
    else for(const n of [0,1]) add('plain',m,e,run,orders[1+(n+run+j)%2])
  }
}
assert.equal(new Set(expected.map(key)).size,138)
assert.deepEqual(trials.map(key),expected.map(key))
assert.deepEqual(tasks.map(key),trials.filter(one).flatMap(t=>[key(t),key(t)]))
const diagnostic=t=>t.profile==='probe'
const keys=t=>Array(t.senders).fill(key(t))
assert.deepEqual(replies.map(key),trials.filter(diagnostic).flatMap(keys))
assert.deepEqual(lanes.map(key),trials.filter(t=>!one(t)).flatMap(keys))

for (const [i,t] of trials.entries()) {
  t.order=expected[i].order
  checkTrial(t,t.order)
  const same=r=>key(t)===key(r)
  if (one(t)) checkTasks(tasks.filter(same),cpu)
  if (one(t)&&!diagnostic(t)) continue
  const a=(diagnostic(t)?replies:lanes).filter(same)
  assert.deepEqual(a.map(l=>l.lane).sort(),Array.from({length:t.senders},(_,i)=>i))
  assert.equal(sum(a,'updates'),t.updates)
  const progress=[]
  for (const l of a) {
    assert.ok(Object.values(l).slice(6).every(natural)&&l.updates>0)
    const start=Math.floor(l.lane*4096/t.senders), end=Math.floor((l.lane+1)*4096/t.senders)
    const active=end-start-Math.ceil(end/1024)+Math.ceil(start/1024)
    progress.push(l.updates/active)
    if (diagnostic(t)) {
      assert.ok(l.groups>0 && l.groups<=l.updates && l.groups*t.window>=l.updates &&
        l.first_switched<=l.switched_groups && l.switched_groups<=l.groups &&
        l.switched_groups<=l.switched && l.switched<=l.updates && l.voluntary>=l.switched &&
        l.switched-l.first_switched<=l.updates-l.groups && natural(l.involuntary))
      // A rolling sender drains its last outstanding positions together.
      if (t.order==='single') assert.ok(l.updates-l.groups<t.window)
      else assert.ok(l.updates<=l.groups*t.window && l.updates>=l.groups*(t.window-1))
      continue
    }
    assert.ok(l.cpu_ns>0 && l.verified<=l.dispatched && l.dispatched<=l.updates &&
      l.dispatched-l.verified<=16 && l.dispatch_misses<=l.scheduled_misses &&
      l.scheduled_misses<=l.updates && l.scheduled_p99_us>=Math.max(l.p99_us,l.dispatch_p99_us))
    assert.ok(l.prior_slack_ns>0 && l.slack_ns===1)
    assert.equal(l.extra_ns,t.mode.endsWith('-loaded')?1000:0)
    assert.ok(l.work_ns<=l.cpu_ns && l.work_ns>=l.extra_ns*l.updates)
    if (!l.extra_ns) assert.equal(l.work_ns,0)
  }
  assert.equal(t.least,Math.floor(Math.min(...progress)))
  assert.equal(t.most,Math.ceil(Math.max(...progress)))
  if (diagnostic(t)) {
    t.reads=sum(a,'switched')
    t.first=sum(a,'first_switched')
    t.voluntary=sum(a,'voluntary')
    t.groups=sum(a,'groups')
    t.waitGroups=sum(a,'switched_groups')
    assert.ok(t.voluntary<=t.client_voluntary)
  } else {
    for(const [lane,field] of [['verified','verified_by_end'],['dispatched','dispatch_by_end'],
      ['dispatch_misses','dispatch_miss_500us'],['scheduled_misses','scheduled_miss_500us']])
      assert.equal(sum(a,lane),t[field])
    assert.ok(sum(a,'cpu_ns')/1e9<=t.seconds*t.client_cores+.025)
    t.work=sum(a,'work_ns')/t.updates/1000
    t.busy=Math.max(...a.map(l=>l.cpu_ns))/1e9/t.seconds
  }
}

const out=['# WebSocket reply order','',
  '[Measured revision](https://github.com/davidfowl/rill/commit/'+revision+') · [Build and placement](manifest.txt) · [Trials](pressure.csv) · [Read probes](replies.csv) · [Paced senders](lanes.csv) · [Task snapshots](tasks.csv)','',
  'Each process upgraded 4,096 sockets. Every reply passed the state check. Four idle sessions expired. All 4,092 active sessions made progress. Each ordinary row gives medians over three processes. Compare within a placement.','',
  '## One server CPU, 48 total positions','',
  'Single refills after each reply. FIFO and tail refill after the whole group. Tail checks the final position first and then checks the rest in order. Both clients skip silent positions. CPU is µs per update. Switches count all voluntary client context switches per thousand replies. Reply p99 starts at encoding. Progress divides minimum by maximum session count.','']
const labels={single:'Single',fifo:'FIFO',tail:'Tail'}
const med=a=>(f,n=2)=>median(a,f).toFixed(n)
const select=(mode,order,engine=rill,profile='plain')=>{
  const a=trials.filter(t=>t.mode===mode&&t.order===order&&t.engine===engine&&t.profile===profile)
  assert.deepEqual(a.map(t=>t.run),profile==='probe'?[1,2]:[1,2,3])
  return a
}
let row=table(out,'Server','Senders','Read','k/s','Server CPU','Kernel','Client CPU','Switches/1K','Reply p99 µs','Progress')
for (const [i,e] of engines.entries()) for(const m of ['two','three']) for(const o of orders) {
  const a=select(m,o,e), v=med(a)
  row(names[i],a[0].senders,labels[o],v(rate),v(t=>t.cpu_us_update),v(kernel),v(t=>t.client_us_update),
    v(switches,1),v(latency,0),v(t=>100*t.least/t.most,1)+'%')
}
out.push('','## Diagnostic read boundaries','',
  'Two independent Rill trials per row with getrusage around each reply. Counts pool both trials. A switched read spans at least one voluntary switch. Multiple sleeps can occur inside a single read. The ratio counts all checked replies divided by voluntary switches in verification. Timing results above exclude these probes.','')
row=table(out,'Senders','Read','Replies','Switched reads','Switched %','First in group','Later in group','Groups with switch','Replies/switch')
for (const m of ['two','three']) for(const o of orders) {
  const a=select(m,o,rill,'probe'), n=sum(a,'updates'), count=sum(a,'reads'), voluntary=sum(a,'voluntary')
  row(a[0].senders,labels[o],n,count,(100*count/n).toFixed(2)+'%',sum(a,'first'),count-sum(a,'first'),
    (100*sum(a,'waitGroups')/sum(a,'groups')).toFixed(2)+'%',voluntary?(n/voluntary).toFixed(2):'n/a')
}
out.push('','## Scheduled arrivals at 315K/s','',
  'Split uses two sender CPUs and two other server CPUs. Shared pairs four workers with four senders on four CPUs. Loaded adds at least 1 µs of client thread CPU per update. Rate counts replies verified within four seconds. CPU and scheduled latency include the drain. A pass requires over 300K/s, under 4.5 µs server CPU and under 500 µs scheduled p99 together.','')
row=table(out,'Layout','Server','Read','k/s','Server µs','Kernel µs','Client µs','Extra µs','Busiest sender','Dispatch p99 µs','Reply p99 µs','Scheduled p99 µs','Passes')
for (const m of ['split','split-loaded','shared','shared-loaded']) for(const [i,e] of engines.entries()) for(const o of ['fifo','tail']) {
  const a=select(m,o,e),v=med(a)
  row(m,names[i],labels[o],v(rate,3),v(t=>t.cpu_us_update),v(kernel),v(t=>t.client_us_update),
    v(t=>t.work,3),v(t=>100*t.busy,1)+'%',v(t=>t.dispatch_p99_us,0),v(t=>t.p99_us,0),v(latency,0),a.filter(target).length+'/3')
}
out.push('','## Tail versus FIFO in the same round','',
  'Each column counts strict improvements with the same host, server, round, placement and full refill. The single-refill controls are excluded. At a fixed offer the two throughputs can differ by only a few replies.','')
row=table(out,'Layout','Pairs','Higher rate','Lower server CPU','Lower kernel CPU','Lower client CPU','Fewer client switches','Lower p99')
for (const m of ['two','three','split','split-loaded','shared','shared-loaded']) {
  const pairs=engines.flatMap(e=>select(m,'tail',e).map((t,i)=>[t,select(m,'fifo',e)[i]]))
  const wins=f=>pairs.filter(([t,b])=>f(t)<f(b)).length
  row(m,pairs.length,wins(t=>-rate(t)),wins(t=>t.cpu_us_update),wins(kernel),wins(t=>t.client_us_update),
    wins(switches),wins(latency))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
