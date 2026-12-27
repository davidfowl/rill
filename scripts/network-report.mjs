// Linux loopback. Validate each completed exchange before comparing fresh processes.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const root = process.argv[2] ?? 'artifacts/network-paired'
const read = path=>readFileSync(join(root,path),'utf8').trim().split('\n')
const [,n,layout,list] = /^rounds=(\d+) layout=(paired|shared) cpus=([\d,]+)$/.exec(read('manifest.txt')[0])
const rounds = Number(n)
const cpus = list.split(',').map(Number)
assert.ok(rounds>0 && cpus.length===4 && new Set(cpus).size===4)
const [header,...lines]=read('network.csv')
const keys=header.split(',')
const rows=lines.map(line=>{
  const fields=line.split(',')
  assert.equal(fields.length,keys.length)
  const t=Object.fromEntries(keys.map((k,i)=>[k,fields[i]==='' ? null :
    Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
  assert.ok(t.workers===4 && t.layout===layout && t.warm_s===2 && t.seconds>=3.99)
  assert.ok(t.work==='http' || t.work==='redis')
  const http=t.work==='http', batch=http ? 1 : 16
  assert.ok(t.clients===(http ? 8 : 24))
  for (const key of ['operations','slowest_client_ops','fastest_client_ops'])
    assert.ok(Number.isSafeInteger(t[key]) && t[key]>0 && t[key]%batch===0)
  assert.ok(t.slowest_client_ops*t.clients<=t.operations && t.operations<=t.fastest_client_ops*t.clients)
  assert.ok(t.p50_us>0 && t.p50_us<=t.p99_us && t.p99_us<=t.p999_us && t.p999_us<=t.max_us)
  assert.ok(t.rss_end_MiB>0 && t.rss_ready_MiB>0 && t.rss_high_MiB>=t.rss_end_MiB)
  assert.ok(t.cpu_s>0 && t.server_user_s>=0 && t.server_user_s<=t.cpu_s)
  assert.ok(t.client_cpu_s>0 && t.client_user_s>=0 && t.client_user_s<=t.client_cpu_s)
  assert.ok(Number.isSafeInteger(t.miss_50ms) && t.miss_50ms>=0 && t.miss_50ms<=t.operations/batch)
  assert.ok(t.throttled_ms===null || t.throttled_ms>=0)
  assert.ok(t.vm_steal_pct===null || t.vm_steal_pct>=0 && t.vm_steal_pct<=100)
  const close=(a,b)=>assert.ok(Math.abs(a-b)<0.001, a+' vs '+b)
  close(t.ops_s*t.seconds,t.operations)
  close(t.body_gbps,t.ops_s*(http?1048576:64)*8e-9)
  close(t.cpu_us_op,t.cpu_s*1e6/t.operations)
  close(t.client_us_op,t.client_cpu_s*1e6/t.operations)
  close(t.cpu_cores,t.cpu_s/t.seconds)
  close(t.client_cores,t.client_cpu_s/t.seconds)
  return t
})
assert.equal(rows.length,12*rounds)
const title=layout==='paired' ? 'Round-robin admission and pinned clients' : 'Native scheduling on four shared CPUs'
const out=['# HTTP and Redis on four CPUs','',title+'. Medians over '+rounds+' fresh servers per row. The client checks each complete response. All trials contribute to the ranges.','']
for (const work of ['http','redis']) {
  const http=work==='http'
  const unit=http ? 'Gbit/s' : 'M GET/s'
  const cpu=['','| Server | Policy | Server µs/op | Server kernel µs/op | Client µs/op | Server cores | Client cores | End RSS MiB | Throttled ms | Steal % |',
    '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|']
  out.push('## '+(http?'HTTP, 1 MiB objects':'Redis, 16 GETs per pipeline'),'',
    '| Server | Policy | '+unit+' | Range | Runs over '+(http?'80':'4')+' | p99 µs | p99.9 µs | Total ≥50 ms | Slowest / fastest |',
    '|---|---|---:|---:|---:|---:|---:|---:|---:|')
  for (const policy of ['other','batch']) for (const name of ['aot-speed-wheel','tokio','cpp']) {
    const group=rows.filter(t=>t.work===work && t.policy===policy && t.runtime==='match-'+name)
    assert.deepEqual(group.map(t=>t.run).sort((a,b)=>a-b),Array.from({length:rounds},(_,i)=>i+1))
    const speed=t=>http ? t.body_gbps : t.ops_s/1e6
    function stat(key,digits=2,range=false) {
      const a=group.map(t=>typeof key==='function'?key(t):t[key]).sort((x,y)=>x-y)
      if ((key==='vm_steal_pct'||key==='throttled_ms') && a.includes(null)) return '—'
      assert.ok(a.every(Number.isFinite))
      return range ? a[0].toFixed(digits)+'–'+a.at(-1).toFixed(digits) :
        ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(digits)
    }
    out.push('| '+[name,policy,stat(speed),stat(speed,2,true),group.filter(t=>speed(t)>(http?80:4)).length+'/'+rounds,
      stat('p99_us',0),stat('p999_us',0),group.reduce((n,t)=>n+t.miss_50ms,0),
      stat(t=>100*t.slowest_client_ops/t.fastest_client_ops,1)+'%'].join(' | ')+' |')
    cpu.push('| '+[name,policy,stat('cpu_us_op',3),stat(t=>(t.cpu_s-t.server_user_s)*1e6/t.operations,3),
      stat('client_us_op',3),stat('cpu_cores'),stat('client_cores'),stat('rss_end_MiB'),stat('throttled_ms',1),
      stat('vm_steal_pct',1)].join(' | ')+' |')
  }
  out.push(...cpu,'')
}
out.push('Server and client CPU are process totals divided by verified operations. HTTP counts whole objects and Redis counts individual GETs. Latency covers one object or one complete pipeline, including client verification. Slowest / fastest is the ratio of per-client completion counts within each trial. The slow exchange count sums all trials. Throttling covers the whole cgroup. Steal is the guest-wide Linux statistic.','')
writeFileSync(join(root,'summary.md'),out.join('\n'))
