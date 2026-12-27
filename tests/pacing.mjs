// Linux, after scripts/build-matched.sh. Three uneven client partitions,
// partial final refill and a silent socket in the first partition.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'

const app = 'benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll'
const pressure = (...args)=>execFileSync('dotnet',[app,'pressure',...args],{
  encoding:'utf8', timeout:60000,
  env:{...process.env, RILL_WS_ORDER:'shuffle', RILL_WS_READ_PROBES:'0', RILL_WS_IDLE_MS:'3000',
    RILL_WS_COMPLETIONS:'fifo', RILL_GC:'server'}
}).trim().split(',')
const keys = pressure('header')
const values = pressure('match-rill','1024','4','1','1','2','3','17','4','buffer','20003','eager')
assert.equal(keys.length,values.length)
const t = Object.fromEntries(keys.map((k,i)=>[k,values[i]]))
assert.equal(t.pacing,'eager')
assert.equal(+t.expired,1)
assert.equal(+t.updates,80012)
assert.ok(+t.least>0)
for (const k of ['dispatch_by_end','verified_by_end','dispatch_miss_500us','scheduled_miss_500us','early_reads','early_empty'])
  assert.match(t[k],/^\d+$/)
assert.ok(+t.early_reads>0 && +t.early_reads<=+t.updates)
assert.ok(+t.verified_by_end>0 && +t.verified_by_end<=+t.dispatch_by_end && +t.dispatch_by_end<=+t.updates)
assert.ok(+t.dispatch_by_end-t.verified_by_end<=3*17)
assert.ok(+t.dispatch_miss_500us<=+t.scheduled_miss_500us && +t.scheduled_miss_500us<=+t.updates)
assert.ok(+t.scheduled_p99_us>=Math.max(+t.dispatch_p99_us,+t.p99_us))
console.log('Verified '+t.updates+' paced replies across uneven client partitions and checked the final drain')
