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
delete env.RILL_NET_CPUS
const args = ['benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll','pressure-shards']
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

// Exercise the other two clients and a transport whose event loops cannot
// be pinned individually. The server process must inherit a single CPU.
const replicas = {...env,RILL_REPLICA_CPUS:list,RILL_TRACE_NETWORK:'1',RILL_GC:'server',RILL_GC_REPORT:'1'}
function compare(engine,work,clients) {
  const resident = clients===4096
  const header = execFileSync('dotnet',[args[0],resident?'resident':'network','header'],
    {encoding:'utf8'}).trim().split(',')
  const run = spawnSync('dotnet',[args[0],resident?'runtime-shards':'network-shards',
    engine,work,'2','1','1','1'],{env:replicas,encoding:'utf8',timeout:60000})
  assert.equal(run.status,0,run.stderr)
  assert.deepEqual([...run.stderr.matchAll(/^REPLICA,(\d+)$/gm)].map(m=>+m[1]),cpus.slice(0,2))
  if (engine==='match-kestrel')
    assert.equal(run.stderr.match(/^kestrel GC=server /gm)?.length,2)
  const rows = run.stdout.trim().split('\n').map(line=>{
    const values = line.split(',')
    assert.equal(header.length,values.length)
    const t = Object.fromEntries(header.map((k,i)=>[k,values[i]]))
    assert.equal(t.runtime,engine)
    assert.equal(+t.workers,2)
    return t
  })
  if (resident) {
    assert.deepEqual(rows.map(t=>+t.connections),[1,1024,4096])
    for (const t of rows)
      assert.ok(+t.idle_ms===300000 && +t.rss_KiB>=+t.pss_KiB && +t.pss_KiB>0 && +t.private_KiB>0)
  } else {
    const pids = /^MEASURE (\d+,\d+)$/m.exec(run.stderr)[1].split(',')
    assert.equal(new Set(pids).size,2)
    assert.equal(rows.length,1)
    const [t] = rows
    assert.equal(t.work,work)
    assert.equal(t.layout,'replicas')
    assert.equal(+t.clients,clients)
    assert.ok(+t.slowest_client_ops>0 && +t.cpu_s>0 && +t.client_cpu_s>0 && +t.rss_end_MiB>0)
    assert.ok(work==='http' ? +t.body_gbps>0 : +t.operations%16===0)
  }
}
compare('match-libuv','http',8)
compare('match-kestrel','redis',24)
compare('match-tokio','resident-timed',4096)
console.log('Verified independent HTTP, Redis and idle WebSocket processes')

// The isolated diagnostic checks all visible threads at both endpoints,
// including runtime helpers. A guest may expose zero schedstat times.
const isolated = spawnSync('taskset',['-c',String(cpus[0]),'dotnet',args[0],'pressure',
  'match-cpp','1024','4','1','1','1','1','16','16','buffer','20003','pooled-sleep'],{
  env:{...env,RILL_WS_ORDER:'shuffle',RILL_WS_SENDER_CPUS:String(cpus[0]),
    RILL_SERVER_CPUS:String(cpus[1]),RILL_WS_ISOLATED_CPU:String(cpus[1]),RILL_WS_PACED_WARMUP:'1'},
  encoding:'utf8',timeout:60000})
assert.equal(isolated.status,0,isolated.stderr)
const tasks=isolated.stderr.split('\n').filter(l=>l.startsWith('RUNQUEUE,')).map(l=>l.split(','))
assert.deepEqual(tasks.map(t=>t[1]),['server','client'])
for (const [, ,cpu,start,end,common,running,waiting,slices,hot,delay] of tasks) {
  assert.equal(+cpu,cpus[1])
  assert.ok(+common>=1 && +common<=+start && +common<=+end)
  assert.ok(+running>=+hot && +waiting>=+delay && +slices>=0)
}
console.log('Verified disjoint client and server task masks')
