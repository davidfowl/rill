// Linux, after the shared peer build and RILL_REPLY_WAITS diagnostic build.
// 80,012 arrivals leave a partial last group. One position expires.
import assert from 'node:assert/strict'
import {spawnSync} from 'node:child_process'

const app='artifacts/reply-build/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll'
const env={...process.env,RILL_WS_ORDER:'shuffle',RILL_WS_READ_PROBES:'0',RILL_WS_IDLE_MS:'3000',
  RILL_WS_COMPLETIONS:'tail',RILL_WS_PACED_WARMUP:'1',RILL_GC:'server'}
const run=(refill,settings={})=>spawnSync('dotnet',[app,'pressure','match-cpp','1024','4','1','1','1',
  '3','17',String(refill),'buffer','20003','pooled-sleep'],{env:{...env,...settings},encoding:'utf8',timeout:60000})
for(const bad of [run(7),run(17,{RILL_WS_DRIVER:'staged'})]) {
  assert.notEqual(bad.status,0)
  assert.match(bad.stderr,/Tail-first verification requires full direct groups/)
}
const trial=run(17)
assert.equal(trial.status,0,trial.stderr)
assert.match(trial.stderr,/^PRIMED,2500$/m)
const rows=trial.stderr.trim().split('\n').filter(l=>l.startsWith('REPLIES,')).map(l=>l.split(',').slice(1).map(Number))
assert.deepEqual(rows.map(l=>l[0]).sort(),[0,1,2])
let replies=0
for(const r of rows) {
  assert.equal(r.length,8)
  const [,n,groups,switchedGroups,first,switched,voluntary,involuntary]=r
  assert.ok(groups>0 && n>0 && n<=17*groups && first<=switchedGroups && switchedGroups<=groups &&
    switchedGroups<=switched && switched<=n && switched<=voluntary && involuntary>=0)
  replies+=n
}
assert.equal(replies,80012)
const header=spawnSync('dotnet',[app,'pressure','header'],{encoding:'utf8'})
assert.equal(header.status,0,header.stderr)
const values=trial.stdout.trim().split(',')
const t=Object.fromEntries(header.stdout.trim().split(',').map((k,i)=>[k,values[i]]))
assert.equal(t.completions,'tail')
assert.equal(+t.updates,replies)
assert.equal(+t.expired,1)
assert.ok(+t.least>0 && +t.scheduled_p99_us>=Math.max(+t.dispatch_p99_us,+t.p99_us))
console.log('Verified the tail-first client, switch counters, a partial group and rejected combinations')
