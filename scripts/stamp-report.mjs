// Audit joins by scenario, server and round. Every miss remains on one
// request's clock even if the run drains well beyond four seconds.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=file=>readFileSync(join(dir,file),'utf8').trim()
const cpus=/^revision=[0-9a-f]{40} cpus=([\d,]+) policy=batch rounds=3 warm=2 seconds=4 diagnostic=parser-clock$/m.exec(read('manifest.txt'))
assert.ok(cpus && new Set(cpus[1].split(',')).size===4 && cpus[1].split(',').length===4)
function csv(file){
  const [header,...rows]=read(file).split('\n')
  assert.equal(rows.length,27)
  const keys=header.split(',')
  return rows.map(line=>{
    const fields=line.split(',')
    assert.equal(fields.length,keys.length)
    return Object.fromEntries(keys.map((key,i)=>[key,fields[i]===''?null:Number.isFinite(+fields[i])?+fields[i]:fields[i]]))
  })
}
const pressure=csv('pressure.csv'), stages=csv('arrivals.csv')
const report=['# When did the server see the complete frame?','',
  'Instrumented Linux loopback runs at 4,096 WebSockets. Three trials per row. The parser records the time when a complete frame is available. The client verifies sequence, running total and timestamp order for each measured reply.','',
  'P99s are in µs. Each interval has its own distribution. The three miss columns divide all updates that missed 500 µs into disjoint groups by the first observation at or above that limit. Percentages are fractions of all updates. The final column counts all late replies. Medians of individual percentages need not sum to the median total.','',
  '| Mode | Server | Verified k/s | Dispatch delay p99 | Dispatch to parser p99 | Parser to verified p99 | Scheduled p99 | Late at dispatch | Newly late by parser | Newly late after parser | All late |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const median=(a,f,n=0)=>a.map(f).sort((x,y)=>x-y)[1].toFixed(n)
for(const scenario of ['fixed315','spin315','spin360'])for(const profile of ['rill','cpp','tokio']){
  const rate=Number(scenario.slice(-3))*1000
  const match=t=>t.scenario===scenario&&t.profile===profile
  const a=pressure.filter(match), b=stages.filter(match)
  for(const list of [a,b])assert.deepEqual(list.map(t=>t.run),[1,2,3])
  for(const [i,t] of a.entries()){
    const s=b[i]
    assert.ok(Object.values(s).slice(2).every(v=>Number.isSafeInteger(v)&&v>=0))
    assert.equal(t.engine,profile==='rill'?'match-aot-speed-wheel':'match-'+profile)
    assert.equal(t.pacing,scenario==='fixed315'?'batch':'pooled-batch')
    assert.ok(t.workers===4 && t.senders===4 && t.clients===4096 && t.expired===4 && t.idle_ms===3000 &&
      t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates && t.ordering==='paired' &&
      t.window===16 && t.refill===16 && t.masks==='buffer' && t.completions==='fifo' && t.read_probes===0 &&
      t.rate===rate && t.updates===4*rate && t.seconds>=3.999 && t.updates===s.updates &&
      t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
      t.dispatch_by_end-t.verified_by_end<=64 && Math.abs(t.updates_s*t.seconds-t.updates)<0.001 &&
      t.cpu_s>0 && Math.abs(t.cpu_s*1e6/t.updates-t.cpu_us_update)<0.001 &&
      Math.abs(t.client_cores*t.seconds*1e6/t.updates-t.client_us_update)<0.001)
    assert.ok(t.dispatch_miss_500us===s.dispatch_miss && t.scheduled_miss_500us===s.verified_miss &&
      s.dispatch_miss<=s.arrival_miss && s.arrival_miss<=s.verified_miss && s.verified_miss<=s.updates &&
      Math.max(s.inbound_p99_us,s.outbound_p99_us)<=t.p99_us &&
      Math.max(s.inbound_p99_us,t.dispatch_p99_us)<=s.arrival_p99_us &&
      Math.max(t.p99_us,s.arrival_p99_us)<=t.scheduled_p99_us)
    assert.ok(Math.abs(t.late_dispatch_s*1e9-s.late_lag_ns)<1 &&
      Math.abs(t.late_after_dispatch_s*1e9-s.late_inbound_ns-s.late_outbound_ns)<1 &&
      s.late_lag_ns+s.late_inbound_ns+s.late_outbound_ns>=500000*s.verified_miss)
  }
  const pct=f=>median(b,s=>100*f(s)/s.updates,3)+'%'
  report.push('| '+[scenario,profile,median(a,t=>t.verified_by_end/4000,3),median(a,t=>t.dispatch_p99_us),
    median(b,t=>t.inbound_p99_us),median(b,t=>t.outbound_p99_us),median(a,t=>t.scheduled_p99_us),
    pct(s=>s.dispatch_miss),pct(s=>s.arrival_miss-s.dispatch_miss),
    pct(s=>s.verified_miss-s.arrival_miss),pct(s=>s.verified_miss)].join(' | ')+' |')
}
writeFileSync(join(dir,'summary.md'),report.join('\n')+'\n')
