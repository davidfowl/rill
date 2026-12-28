// Counterpart to the worker allocation study. Keep uninstrumented reset
// timing separate from end-to-end JIT sample traffic.
import assert from 'node:assert/strict'
import {existsSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,near,median,table} from './trial-tables.mjs'

const dir=process.argv[2], manifest=lines(dir,'manifest.txt')
assert.ok(manifest.includes('study=gate'))
const layout=/^client=(\d+),(\d+) server=(\d+),(\d+) rounds=4 warm=2 seconds=4 policy=SCHED_OTHER$/
const cpus=layout.exec(manifest.find(l=>layout.test(l)))
assert.ok(cpus && new Set(cpus.slice(1).map(Number)).size===4)
const reset=read(dir,'reset'), socket=read(dir,'socket')
const profiles=['stock','explicit'], indices=['heap','locked','wheel'], sizes=[4096,65536]
const reverse=manifest.includes('order=reverse')
const order=reverse?[...profiles].reverse():profiles
assert.equal(reset.length,72)
assert.equal(socket.length,16)
let r=0,s=0
for (let run=1;run<=6;run++) for (const n of sizes) for (let slot=0;slot<3;slot++) for (const k of [0,1]) {
  const t=reset[r++]
  assert.deepEqual([t.profile,t.index,t.run,t.connections],[order[(run-1+k+slot)%2],indices[(run-1+slot)%3],run,n])
  assert.equal(t.expired,n/1024)
  assert.equal(t.refreshes,1048576-1024)
  assert.ok(t.ns_refresh>0 && t.drain_us>=0 && t.ns_cancel>0 && t.entry_B>0 && Number.isSafeInteger(t.refresh_alloc_B))
}
for (let run=1;run<=4;run++) for (const index of ['heap','wheel']) for (const k of [0,1]) {
  const t=socket[s++]
  assert.deepEqual([t.profile,t.engine,t.run],[order[(run-1+k)%2],index,run])
  assert.ok(t.clients===4096 && t.workers===2 && t.senders===2 && t.window===16 && t.refill===1 &&
    t.ordering==='shuffle' && t.masks==='buffer' && t.completions==='fifo' && t.pacing==='unpaced' && t.rate===0 &&
    t.expired===4 && t.idle_ms===3000 && t.least>=1 && t.most>=t.least &&
    t.updates>=4092*t.least && t.updates<=4092*t.most && t.seconds>=4 && t.rss_after_MiB>0)
  assert.ok(t.cpu_s>0 && t.client_cores>0 && t.server_user_s<=t.cpu_s+.02 &&
    t.p50_us<=t.p99_us && t.p99_us<=t.p999_us && t.turns>0 && t.polls>0 &&
    Number.isSafeInteger(t.allocated_B) && Number.isSafeInteger(t.gen0))
  near(t.updates_s,t.updates/t.seconds)
  near(t.server_cores,t.cpu_s/t.seconds)
  near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
  near(t.client_us_update,t.client_cores*t.seconds*1e6/t.updates)
}
const out=['# Object monitor and explicit lock','',
  '[Host and binaries](manifest.txt) · [Reset and cancellation](reset.csv) · [TCP trials](socket.csv) · [Worker allocations]('+(reverse?'../':'')+'summary.md)','',
  'Each pair uses the same .NET 11 source. Stock locks a private object. Explicit locks a System.Threading.Lock. The checkpoint builds are excluded from these timing tables.','',
  '## Deadline index','',
  'Medians of six pairs with tiering disabled. One idle timer out of every 1,024 expires. The rest are extended and then cancelled. Drain covers all due timers in that run. Locked uses the shared wheel. Wheel uses the single-owner refresh path. The last column is the largest allocation delta during the refresh loop.','']
if (reverse) {
  assert.deepEqual(manifest.filter(l=>/^[a-f0-9]{64}  /.test(l)),lines(dir,'../manifest.txt').filter(l=>/^[a-f0-9]{64}  /.test(l)))
  out.push('This repeat uses the original binaries and reverses the order within each pair. Allocation intervals are from the first rotation only.','')
}
let row=table(out,'Index','Sessions','Gate','Reset ns','Drain µs','Cancel ns','Max reset B')
for(const index of indices) for(const n of sizes) for(const profile of profiles) {
  const a=reset.filter(t=>t.index===index&&t.connections===n&&t.profile===profile)
  row(index,n,profile,...['ns_refresh','drain_us','ns_cancel'].map(k=>median(a,t=>t[k]).toFixed(2)),
    Math.max(...a.map(t=>t.refresh_alloc_B)))
}
out.push('','## Deadline pairs','',
  'Each column counts how often the explicit gate took less time than the monitor in the same round at the same population. This includes both sizes, six pairs each.','')
row=table(out,'Index','Faster reset','Faster drain','Faster cancellation')
for (const index of indices) {
  const [a,b]=profiles.map(p=>reset.filter(t=>t.profile===p&&t.index===index))
  const wins=key=>a.filter((t,i)=>b[i][key]<t[key]).length+'/12'
  row(index,wins('ns_refresh'),wins('drain_us'),wins('ns_cancel'))
}
out.push('','## Timed WebSockets','',
  'Medians of four pairs on disjoint logical CPUs with normal JIT tiering. The sample protocol handles 4,096 connections. Each trial verifies every active connection and four expirations. Latency starts at encoding in this saturation test. Allocation is process-wide and includes measurement and connection expiry. No scheduled p99 or per-request allocation claim follows from it.','')
row=table(out,'Index','Gate','k/s','Server µs','User µs','Client µs','Reply p99 µs','End RSS MiB','Alloc B','Gen 0')
for (const index of ['heap','wheel']) for(const profile of profiles) {
  const a=socket.filter(t=>t.engine===index&&t.profile===profile)
  const v=(f,n=2)=>median(a,f).toFixed(n)
  row(index,profile,v(t=>t.updates_s/1000),v(t=>t.cpu_us_update),v(t=>1e6*t.server_user_s/t.updates,3),
    v(t=>t.client_us_update),v(t=>t.p99_us,1),v(t=>t.rss_after_MiB),v(t=>t.allocated_B,0),v(t=>t.gen0,1))
}
out.push('','## Paired comparisons','',
  'Each column counts trials in which the explicit lock had a better reading than the object monitor in the same round. Equal values count for neither.','')
row=table(out,'Index','Higher rate','Lower server CPU','Lower user CPU','Lower p99')
for(const index of ['heap','wheel']) {
  const [a,b]=profiles.map(p=>socket.filter(t=>t.profile===p&&t.engine===index))
  const wins=f=>a.filter((t,i)=>f(b[i])<f(t)).length+'/4'
  row(index,wins(t=>-t.updates_s),wins(t=>t.cpu_us_update),wins(t=>t.server_user_s/t.updates),wins(t=>t.p99_us))
}
const memory=join(dir,'memory')
if (existsSync(memory)) {
  const build=lines(memory,'manifest.txt')
  const config=/^revision=([a-f0-9]{40}) rid=linux-(x64|arm64) cpus=([0-9,]+) rounds=4 workers=4 idle_ms=300000$/.exec(build[0])
  assert.ok(config && manifest[0].startsWith('revision='+config[1]+' '))
  assert.deepEqual(config[3].split(','),cpus.slice(1))
  assert.equal(build[1],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
  const binary=path=>{
    const match=build.filter(l=>/^[0-9a-f]{64}  /.test(l)&&l.endsWith('  '+path))
    assert.equal(match.length,1)
    return match[0].slice(0,64)
  }
  assert.equal(...profiles.map(p=>binary(p+'/artifacts/peers/librill_wire.so')))
  assert.notEqual(...profiles.map(p=>binary(p+'/artifacts/peers/aot-speed/RillAot')))
  const samples=read(memory,'resident')
  assert.equal(samples.length,24)
  let n=0
  for (let run=1;run<=4;run++) for(const k of [0,1]) for(const connections of [1,1024,4096]) {
    const t=samples[n++]
    assert.deepEqual([t.profile,t.runtime,t.run,t.workers,t.connections,t.idle_ms],
      [profiles[(run-1+k)%2],'match-aot-speed-wheel',run,4,connections,300000])
    assert.ok(t.pss_KiB>0 && t.rss_KiB>=t.pss_KiB && t.private_KiB>0 && t.private_KiB<=t.rss_KiB)
  }
  out.push('','## Native AOT idle memory','',
    'Separate matched servers with four workers and five-minute deadlines. The table shows medians over four fresh processes at 4,096 verified sessions. [Builds](memory/manifest.txt) · [Page counts](memory/resident.csv)','')
  row=table(out,'Gate','Executable bytes','RSS MiB','PSS MiB','Private MiB','Under 7 MiB RSS')
  for (const p of profiles) {
    const size=Number(build.find(l=>l.startsWith(p+'/artifacts/peers/aot-speed/RillAot '))?.split(' ')[1])
    assert.ok(Number.isSafeInteger(size)&&size>0)
    const a=samples.filter(t=>t.profile===p&&t.connections===4096)
    row(p,size,...['rss','pss','private'].map(k=>median(a,t=>t[k+'_KiB']/1024).toFixed(3)),
      a.filter(t=>t.rss_KiB<7*1024).length+'/4')
  }
}
writeFileSync(join(dir,'timing.md'),out.join('\n')+'\n')
