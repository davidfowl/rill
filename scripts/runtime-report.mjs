// Independent process metrics, common workload generator and full response verification.
import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'

const dir = process.argv[2] ?? 'artifacts/runtimes'
const mode = file => {
  if (!existsSync(join(dir,file))) return 'unspecified'
  const value = readFileSync(join(dir,file),'utf8').trim()
  assert(['workstation','server'].includes(value))
  return value
}
const gc = mode('gc.txt')
const reused = existsSync(join(dir,'reuse.txt'))
const settings = 'Rill and Kestrel use '+gc+' GC. '+(reused?'Tokio, Netty and libuv rows are from the earlier run on this host.':'')
const save = (name, text) => writeFileSync(join(dir, name), text + '\n')
function csv(name) {
  const [header, ...lines] = readFileSync(join(dir, name), 'utf8').trim().split(/\r?\n/)
  const keys = header.split(',')
  return lines.map(line => {
    const fields = line.split(',')
    assert.equal(fields.length, keys.length, line)
    return Object.fromEntries(keys.map((key,i) => {
      const val = fields[i]
      if (key === 'runtime' || key === 'work') return [key,val]
      assert(val && Number.isFinite(+val), line)
      return [key,+val]
    }))
  })
}
const names = {rill:'Rill', tokio:'Tokio', netty:'Netty', libuv:'libuv', kestrel:'Kestrel'}
const specs = {
  http: {title:'HTTP downloads', unit:'Gbit/s', clients:8, batch:1, bytes:1048576},
  redis: {title:'RESP2 cache', unit:'M GET/s', clients:24, batch:16, bytes:64},
  ws: {title:'WebSocket state', unit:'updates/s', clients:1024, batch:1, bytes:16}
}
const trials = csv('runtime.csv'), idle = csv('idle.csv')
const rounds = Number(process.argv[3] ?? Math.max(...trials.map(r=>r.run)))
const runs = Array.from({length:rounds}, (_,i)=>i+1)
assert(rounds > 0 && trials.length === rounds * 15 && idle.length === rounds * 15)
const {workers,warm_s} = trials[0]
assert(workers > 0 && warm_s > 0)
function median(values) {
  values.sort((a,b)=>a-b)
  return (values[(values.length-1)>>1] + values[values.length>>1]) / 2
}
const fixed = (n,d=2) => n.toFixed(d)
const row = vals => '| '+vals.join(' | ')+' |'
const results = []
const summary = ['# Native loopback comparison','',
  settings.trim(),'',
  rounds+' trials per runtime and workload, '+workers+' workers or Kestrel I/O queues, '+warm_s+' s warm-up. Reported values are medians of individual runs. The ≥50 ms column totals late observations. CPU and RSS cover the entire server process.','',
  'All servers implement the same narrow wire formats. Kestrel uses ConnectionHandler and the Rill benchmark parsers. The RESP2 workload uses a read-only fixture. WebSocket delivery is paced and includes client scheduling.','']
for (const [work,spec] of Object.entries(specs)) {
  summary.push('## '+spec.title,'',row(['Runtime',spec.unit,'Range','CPU µs/op','CPU cores','p99 ms','p99.9 ms','≥50 ms','End RSS MiB']),
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|')
  const target = Math.floor(trials.find(t=>t.work===work).seconds)
  for (const [runtime,name] of Object.entries(names)) {
    const rows = trials.filter(r=>r.work===work&&r.runtime===runtime)
    assert.deepEqual(rows.map(r=>r.run),runs)
    for (const r of rows) {
      assert.equal(r.workers,workers)
      assert.equal(r.warm_s,warm_s)
      assert.equal(r.clients,spec.clients)
      assert.equal(r.operations % spec.batch,0)
      assert(r.seconds >= target && r.seconds < target + 1)
      assert(r.cpu_s > 0 && r.rss_ready_MiB > 0 && r.rss_end_MiB > 0 && r.rss_high_MiB > 0)
      // Linux process counters are sampled separately and may disagree slightly.
      // Keep the raw readings in the CSV and include both observed endpoints.
      r.rss_high_MiB = Math.max(r.rss_high_MiB,r.rss_ready_MiB,r.rss_end_MiB)
      assert(r.operations > 0 && r.slowest_client_ops > 0 && r.fastest_client_ops >= r.slowest_client_ops)
      assert(r.miss_50ms >= 0 && r.miss_50ms <= r.operations/spec.batch)
      assert(r.p50_us <= r.p99_us && r.p99_us <= r.p999_us && r.p999_us <= r.max_us)
      assert(Math.abs(r.ops_s * r.seconds - r.operations) < 1e-5)
      assert(Math.abs(r.body_gbps - r.ops_s*spec.bytes*8e-9) < 1e-7)
      assert(Math.abs(r.cpu_us_op * r.operations - r.cpu_s*1e6) < 1e-5)
      if (work==='ws') {
        assert.equal(r.operations,target*2560)
        assert.equal(r.slowest_client_ops,target*20)
      }
      r.rate = work==='http' ? r.body_gbps : work==='redis' ? r.ops_s/1e6 : r.ops_s
      r.per_core = r.rate / r.cpu_cores
      r.client_ratio = 100*r.slowest_client_ops/r.fastest_client_ops
    }
    const s = {work,runtime,workers,seconds:target}
    for (const k of ['rate','per_core','cpu_cores','cpu_us_op','p50_us','p99_us','p999_us','max_us','rss_end_MiB','rss_high_MiB','client_ratio']) {
      const vals = rows.map(r=>r[k])
      s[k] = median(vals)
      s[k+'_min'] = Math.min(...vals)
      s[k+'_max'] = Math.max(...vals)
    }
    s.misses = rows.reduce((a,r)=>a+r.miss_50ms,0)
    s.samples = rows.reduce((a,r)=>a+r.operations/spec.batch,0)
    results.push(s)
    summary.push(row([name,fixed(s.rate),fixed(s.rate_min)+'–'+fixed(s.rate_max),fixed(s.cpu_us_op,3),fixed(s.cpu_cores,3),
      fixed(s.p99_us/1000,3),fixed(s.p999_us/1000,3),s.misses,fixed(s.rss_end_MiB)]))
  }
  summary.push('')
}
const soak = []
if (existsSync(join(dir,'soak.csv'))) {
  const points = csv('soak.csv')
  assert.deepEqual(points.map(p=>p.runtime).sort(),Object.keys(names).sort())
  const duration = points[0].operations/2560
  assert(Number.isInteger(duration) && duration>=60)
  summary.push('## Longer WebSocket trial','',duration+' seconds per runtime in fresh processes. Every session was verified again at the end.','',
    '| Runtime | Updates | CPU s | CPU µs/update | p99 ms | p99.9 ms | Max ms | ≥50 ms | Start MiB | End MiB |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
  for (const p of points) {
    assert(p.work==='ws' && p.workers===workers && p.warm_s===warm_s && p.clients===1024 && p.run===1)
    assert(p.operations===duration*2560 && p.seconds>=duration && p.seconds<duration+1)
    assert(p.cpu_s>0 && p.rss_end_MiB>0 && p.rss_ready_MiB>0 && p.p50_us<=p.p99_us && p.p99_us<=p.p999_us && p.p999_us<=p.max_us)
    assert(p.miss_50ms>=0 && p.miss_50ms<=p.operations)
    assert(Math.abs(p.cpu_us_op*p.operations-p.cpu_s*1e6)<1e-5)
    const cells=[names[p.runtime],p.operations,fixed(p.cpu_s),fixed(p.cpu_us_op,3),fixed(p.p99_us/1000,3),
      fixed(p.p999_us/1000,3),fixed(p.max_us/1000,3),p.miss_50ms,fixed(p.rss_ready_MiB),fixed(p.rss_end_MiB)]
    soak.push(cells)
    summary.push(row(cells))
  }
  summary.push('')
}
summary.push('## Idle WebSockets','','Fresh server processes, no forced collections. Each session is checked before and after the sweep. RSS excludes kernel buffers.','',
  '| Runtime | 1 client MiB | 1,024 clients MiB | 4,096 clients MiB | Growth from 1 to 4,096 MiB |','|---|---:|---:|---:|---:|')
const memory = []
for (const [runtime,name] of Object.entries(names)) {
  const rows = idle.filter(r=>r.runtime===runtime)
  for (const run of runs) {
    const points = rows.filter(r=>r.run===run)
    assert.deepEqual(points.map(r=>r.connections),[1,1024,4096])
    for (const r of points) {
      assert.equal(r.workers,workers)
      assert(r.rss_MiB>0)
      assert(Math.abs(r.rss_MiB-points[0].rss_MiB-r.growth_MiB)<1e-6)
    }
  }
  const at = (count,key='rss_MiB')=>median(rows.filter(r=>r.connections===count).map(r=>r[key]))
  const vals = [at(1),at(1024),at(4096),at(4096,'growth_MiB')]
  memory.push({runtime,vals})
  summary.push(row([name,...vals.map(v=>fixed(v))]))
}
summary.push('','Rates include response verification by a separate client process on the same host. HTTP counts body bytes. Cache latency covers a pipeline of 16 GETs, CPU is per GET. All WebSocket servers are offered 2,560 updates/s. These tests do not establish maximum WebSocket capacity or isolate scheduler cost.')
const previous = mode('previous-gc.txt')
const comparison = []
if (reused && existsSync(join(dir,'previous.csv'))) {
  const prior = csv('previous.csv')
  summary.push('','## .NET server configuration','',
    'Separate groups of trials. Differences include run-to-run variation.','',
    '| Server | Workload | GC | Rate | CPU µs/op | p99 ms | End RSS MiB |',
    '|---|---|---|---:|---:|---:|---:|')
  for (const r of results.filter(t=>['rill','kestrel'].includes(t.runtime))) {
    const p = prior.find(t=>t.runtime===r.runtime&&t.work===r.work)
    assert(p && p.workers===r.workers && p.seconds===r.seconds)
    for (const t of [p,r]) {
      const spec = specs[t.work]
      const cells = [names[t.runtime],spec.title,t===r?gc:previous,fixed(t.rate)+' '+spec.unit,
        fixed(t.cpu_us_op,3),fixed(t.p99_us/1000,3),fixed(t.rss_end_MiB)]
      summary.push(row(cells))
      comparison.push(cells)
    }
  }
}
const quantum = []
if (existsSync(join(dir,'quantum.csv'))) {
  const raw = csv('quantum.csv')
  assert.equal(raw.length,8)
  summary.push('','## Rill HTTP budget experiment','','Four paired trials on two Balanced workers. The low-depth budget is four times the quantum.','',
    '| Quantum KiB | Gbit/s | CPU µs/download | p99 ms | Turns/download | Slowest / fastest client % |','|---:|---:|---:|---:|---:|---:|')
  for (const q of [65536,524288]) {
    const group = raw.filter(r=>r.quantum_bytes===q)
    assert.deepEqual(group.map(r=>r.run),[1,2,3,4])
    const med = key=>median(group.map(r=>r[key]))
    const cells = [q/1024,fixed(med('body_gbps')),fixed(med('cpu_us_op')),fixed(med('p99_us')/1000,3),
      fixed(med('turns_op'),3),fixed(median(group.map(r=>100*r.slowest_client_ops/r.fastest_client_ops)),1)]
    quantum.push(cells)
    summary.push(row(cells))
  }
}
const keys = Object.keys(results[0])
save('summary.csv',[keys.join(','),...results.map(r=>keys.map(k=>r[k]).join(','))].join('\n'))
save('summary.md',summary.join('\n'))
const template = readFileSync(new URL('./runtimes.html',import.meta.url),'utf8')
const data = {names,specs,rounds,warm_s,workers,results,trials,memory,soak,settings,comparison,quantum}
save('report.html',template.replace('@@DATA@@',()=>JSON.stringify(data).replaceAll('<','\\u003c')))
console.log(summary.join('\n'))
