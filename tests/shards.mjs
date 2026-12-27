// Linux, after build-matched.sh. Verify two real child processes on
// separate loopback ports, one independently expiring socket per sender.
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { execFileSync, spawnSync } from 'node:child_process'

const allowed = /^Cpus_allowed_list:\s*([\d,-]+)/m.exec(readFileSync('/proc/self/status','utf8'))[1]
const cpus = allowed.split(',').flatMap(range=>{
  const [a,b=a] = range.split('-').map(Number)
  return Array.from({length:b-a+1},(_,i)=>i+a)
})
assert.ok(cpus.length>=2,'This test requires two allowed CPUs')
const list = cpus.slice(0,2).join(',')
const env = {...process.env,RILL_WS_SENDER_CPUS:list,RILL_WS_REPLICA_CPUS:list,RILL_WS_ORDER:'paired',
  RILL_WS_COMPLETIONS:'fifo',RILL_WS_IDLE_MS:'3000',RILL_WS_READ_PROBES:'0'}
delete env.RILL_WS_WORKER_CPUS
delete env.RILL_SERVER_CPUS
const args = ['benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll','pressure-shards']
const keys = execFileSync('dotnet',[...args,'header'],{encoding:'utf8'}).trim().split(',')
const result = spawnSync('dotnet',[...args,'match-cpp','2048','4','1','1','2','2','8','1','buffer','24001'],
  {env,encoding:'utf8',timeout:60000})
assert.equal(result.status,0,result.stderr)
const pids = /^MEASURE (\d+,\d+) match-cpp 2048 4$/m.exec(result.stderr)[1].split(',')
assert.equal(new Set(pids).size,2)
const values = result.stdout.trim().split(',')
assert.equal(keys.length,values.length)
const t = Object.fromEntries(keys.map((k,i)=>[k,values[i]]))
assert.equal(+t.expired,2)
assert.equal(+t.updates,96004)
assert.ok(+t.least>0 && +t.least*2046<=+t.updates && +t.updates<=+t.most*2046)
assert.ok(+t.cpu_s>0 && +t.client_us_update>0 && +t.rss_after_MiB>0)
const inFlight = Number(t.dispatch_by_end) - Number(t.verified_by_end)
assert.ok(+t.verified_by_end>0 && +t.dispatch_by_end<=+t.updates && inFlight>=0 && inFlight<=16)
console.log('Verified both single-worker endpoints, 96004 updates and two idle expirations')
