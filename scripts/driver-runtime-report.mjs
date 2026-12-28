// The server is Native AOT in both trials. Only the JIT client's tiering
// setting changes. Keep these diagnostics out of transport rankings.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,median,sum,table} from './trial-tables.mjs'
import {checkCounters,checkLanes,natural,rate,rill} from './reply-checks.mjs'

const dir=process.argv[2], m=lines(dir,'manifest.txt')
const [,sha,cpus]=m[0].match(/^revision=([a-f0-9]{40}) cpus=(\d+,\d+,\d+,\d+) rounds=4 warm=2 seconds=4$/)
const [a,b,c,d]=cpus.split(',')
assert.equal(new Set(cpus.split(',')).size,4)
assert.equal(m[1],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
assert.equal(m[2],`sessions=4096 shared=${cpus} batch split=${a},${c}/${b},${d} other slack_ns=1`)
assert.ok(m.includes('runtime=driver tiering=1,0 diagnostic=1'))
for(const path of ['Rill.Benchmarks.dll','aot-speed/RillAot','DriverRuntime.cs','librill_wire.so'])
  assert.equal(m.filter(l=>/^[a-f0-9]{64}  /.test(l)&&l.endsWith('/'+path)).length,1)
const trials=read(dir,'pressure'), lanes=read(dir,'lanes'), tcp=read(dir,'tcp')
const runtime=read(dir,'runtime'), senders=read(dir,'senders')
const key=t=>[t.profile,t.mode,t.engine,t.run,t.window].join('/')
const modes=['shared','split'], order=[]
for(const run of [1,2,3,4]) for(const i of [0,1]) for(const k of [0,1]) {
  const j=(i+run-1)%2
  order.push(key({profile:'tier-'+((run+j+k)%2),mode:modes[j],engine:rill,run,window:16}))
}
for(const rows of [trials,runtime,tcp]) assert.deepEqual(rows.map(key),order)
assert.ok(lanes.length===48 && senders.length===48)
for(const [i,t] of trials.entries()) {
  const match=q=>key(q)===key(t), s=senders.filter(match), r=runtime[i], w=tcp[i]
  assert.ok(t.senders===t.workers && t.workers===(t.mode==='shared'?4:2) && t.rate===315000 &&
    t.refill===16 && t.completions==='fifo' && t.pacing==='pooled-sleep')
  checkCounters(t,true)
  checkLanes(t,lanes.filter(match))
  assert.equal(w.sockets,4092)
  assert.ok(w.updates===t.updates && w.sent===22*t.updates+w.resent && w.received===18*t.updates)
  assert.deepEqual(s.map(l=>l.lane).sort(),Array.from({length:t.senders},(_,i)=>i))
  for(const l of s) assert.ok([l.methods,l.jit_ticks,l.allocated_B].every(natural))
  assert.ok([r.methods,r.jit_ticks,r.pause_ticks,r.gen0,r.gen1,r.gen2].every(natural))
  Object.assign(t,{r,s})
}
const out=['# WebSocket load generator runtime','',
  'Source `'+sha+'`. Four rounds per row. The Native AOT Rill server stays fixed. Tiering applies to the JIT client. '+
  'Throughput counts checks by cutoff. Costs, pauses and scheduled p99 include the drain. '+
  'JIT time includes background compilation and can overlap other work. Sender JIT counts only compilation on those threads.','',
  'Throughput, CPU per update and p99 are medians. All other columns sum four runs. Collections sums the three generation counter changes.','']
const row=table(out,'Placement','Tiering','K/s','Client µs','Scheduled p99 µs','JIT methods','JIT ms',
  'Sender methods','Sender JIT ms','Sender bytes','Collections','GC pause ms')
for(const mode of modes) for(const tier of [1,0]) {
  const g=trials.filter(t=>t.profile==='tier-'+tier&&t.mode===mode)
  const p=g.map(t=>t.r), s=g.flatMap(t=>t.s)
  const ms=(rows,k)=>(sum(rows,k)/10000).toFixed(4)
  row(mode,tier?'on':'off',median(g,rate).toFixed(3),median(g,t=>t.client_us_update).toFixed(2),
    median(g,t=>t.scheduled_p99_us),sum(p,'methods'),ms(p,'jit_ticks'),sum(s,'methods'),ms(s,'jit_ticks'),
    sum(s,'allocated_B'),sum(p,'gen0')+sum(p,'gen1')+sum(p,'gen2'),ms(p,'pause_ticks'))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
