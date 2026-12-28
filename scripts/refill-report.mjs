// Diagnostic driver only. Never combine these runs with the A/A sample.
import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {lines,near,read,sum,table} from './trial-tables.mjs'

const dir=process.argv[2] ?? 'artifacts/blind-current'
const [source]=lines(dir,'manifest.txt')
assert.match(source,/^source=([a-f0-9]{40}) harness=\1 rid=linux-(x64|arm64) pairs=8$/)
const hashes=lines(dir,'probe.sha256')
const prefix='probe/bin/Rill.Benchmarks/release/'
assert.deepEqual(hashes.map(s=>s.slice(66)),[prefix+'Rill.Benchmarks.dll',prefix+'Rill.dll','diagnostic.csv','refills.csv'])
for(const s of hashes) assert.match(s,/^[a-f0-9]{64}  /)
assert.notEqual(hashes[0].slice(0,64),lines(dir,'binaries.sha256')[0].slice(0,64))
for(const s of hashes.slice(2)) assert.equal(s.slice(0,64),
  createHash('sha256').update(readFileSync(join(dir,s.slice(66)))).digest('hex'))
const trials=read(dir,'diagnostic'), lanes=read(dir,'refills')
assert.deepEqual(trials.map(t=>t.rate),[150000,315000,315000,150000,150000,315000])
assert.equal(lanes.length,12)
const out=['# Which group was running at the 500 µs deadline?','',
  'These are instrumented trials after the [separate blind control](summary.md). The server executable and CPU masks are unchanged. Both senders must finish verifying a group before claiming another. The five categories are disjoint. Each uses the original scheduled arrival, including work that finished after cutoff.','']
const row=table(out,'Run','Offered/s','Verified/s','Scheduled p99 µs','Late by previous start','During previous group','Between groups','During current sends','After own dispatch','Total late')
const totals=[]
for (const [index,t] of trials.entries()) {
  assert.ok(t.run===index+1 && t.engine==='match-aot-speed-wheel' && t.updates===t.rate*4 && t.seconds>=4 &&
    t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.least>0 && t.most*4092>=t.updates &&
    t.least*4092<=t.updates && t.senders===2 && t.workers===2 && t.window===16 && t.refill===16 &&
    t.pacing==='pooled-batch' && t.ordering==='shuffle' && t.completions==='fifo' && t.masks==='buffer')
  assert.ok(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
    t.dispatch_by_end-t.verified_by_end<=32 && t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
  near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
  near(t.client_us_update,t.seconds*t.client_cores*1e6/t.updates)
  const sample=lanes.filter(l=>l.run===t.run)
  assert.deepEqual(sample.map(l=>l.lane).sort(),[0,1])
  const fields=['prior_start','prior_finish','between','sending','verifying']
  for (const l of sample) {
    for(const k of ['groups','updates','busy_ns',...fields]) assert.ok(Number.isSafeInteger(l[k]) && l[k]>=0)
    assert.ok(l.groups>0 && l.updates<=16*l.groups && l.updates>=15*(l.groups-1)+1 &&
      l.busy_ns>0 && l.busy_ns<=t.seconds*1e9 && fields.reduce((a,k)=>a+l[k],0)<=l.updates)
  }
  assert.equal(sum(sample,'updates'),t.updates)
  const buckets=fields.map(k=>sum(sample,k))
  assert.equal(buckets.slice(0,4).reduce((a,b)=>a+b),t.dispatch_miss_500us)
  assert.equal(buckets.reduce((a,b)=>a+b),t.scheduled_miss_500us)
  row(t.run,t.rate,t.verified_by_end/4,t.scheduled_p99_us,...buckets,t.scheduled_miss_500us)
  totals.push([t.run,sum(sample,'groups'),(sum(sample,'busy_ns')/2e7/t.seconds).toFixed(2)+'%',
    t.client_cores.toFixed(2),t.cpu_us_update.toFixed(3),t.p99_us,t.dispatch_p99_us])
}
out.push('','Each group spans its first dispatch through its final checked reply. Group wall time divides the sum of these intervals by the elapsed time of both lanes. It includes waiting and descheduling. Client cores measure actual process CPU.','')
const timing=table(out,'Run','Groups','Group wall time','Client cores','Server CPU µs/update','Dispatch to reply p99 µs','Dispatch delay p99 µs')
for(const values of totals) timing(...values)
writeFileSync(join(dir,'refills.md'),out.join('\n')+'\n')
