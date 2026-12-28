// Linux. Keep the same TCP verification path as the normal pressure client.
// Check a single credit and a full lap with uneven groups and a partial tail.
import {execFileSync,spawnSync} from 'node:child_process'
import {readFileSync} from 'node:fs'
import assert from 'node:assert/strict'

const cpus=/^Cpus_allowed_list:\s*(.+)$/m.exec(readFileSync('/proc/self/status','utf8'))[1]
  .split(',').flatMap(part=>{
    const [a,b=a]=part.split('-').map(Number)
    return Array.from({length:b-a+1},(_,i)=>a+i)
  })
assert.ok(cpus.length>=2)
const app='benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll'
const keys=execFileSync('dotnet',[app,'pressure','header'],{encoding:'utf8'}).trim().split(',')
for(const [window,group] of [[1,1],[1023,13]]){
  const r=spawnSync('dotnet',[app,'pressure','match-rill',1024,4,1,1,2,1,window,group,'buffer',20003,'split'],{
    encoding:'utf8',timeout:60000,env:{...process.env,RILL_WS_ORDER:'shuffle',RILL_WS_PACED_WARMUP:'1',
      RILL_WS_SENDER_CPUS:String(cpus[0]),RILL_WS_VERIFIER_CPUS:String(cpus[1]),
      RILL_WS_IDLE_MS:'3000',RILL_WS_COMPLETIONS:'fifo',RILL_GC:'server'}
  })
  const log=r.stderr
  assert.equal(r.status,0,log)
  assert.match(log,/^PRIMED,2500$/m)
  const fields=r.stdout.trim().split(',')
  assert.equal(fields.length,keys.length)
  const v=Object.fromEntries(keys.map((key,i)=>[key,Number(fields[i])]))
  const stats=log.split('\n').filter(l=>l.startsWith('SPLIT,'))
  assert.equal(stats.length,1)
  const [n,posted,ret,read,peak,waits,total,max,wcpu,rcpu,write,p99,longest,miss]=stats[0].split(',').slice(1).map(Number)
  assert.equal(n,80012)
  assert.equal(v.updates,n)
  assert.equal(v.expired,1)
  assert.ok(v.least>0 && v.most-v.least<=1)
  assert.ok(v.verified_by_end<=posted && posted<=v.dispatch_by_end && v.dispatch_by_end-v.verified_by_end<=window)
  assert.ok(v.dispatch_p99_us<=ret && ret<=v.scheduled_p99_us && read<=v.p99_us)
  assert.ok(v.dispatch_miss_500us<=miss && miss<=v.scheduled_miss_500us)
  assert.ok(peak>=group && peak<=window && waits<=n && total>=max && max>=0)
  assert.ok(wcpu>0 && rcpu>0 && write>0 && longest>=p99 && p99>=0)
  console.log('Verified '+n+' updates with a window of '+window+' and publication groups of '+group)
}
