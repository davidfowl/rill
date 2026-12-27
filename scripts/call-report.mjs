// Approximate CPU/elapsed time inside the call boundaries. Project each
// sampled cost with inverse probability weighting after clock calibration.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
const dir = process.argv[2] ?? 'artifacts/calls'
const read = f => readFileSync(join(dir,f),'utf8').trim().split('\n')
const rounds = Number(/^rounds=(\d+)/.exec(read('manifest.txt')[0])[1])
function rows(file) {
  const [header,...lines] = read(file)
  const keys = header.split(',')
  return lines.map(line => {
    const fields = line.split(',')
    assert.equal(fields.length, keys.length)
    return Object.fromEntries(keys.map((key,i)=>[key,fields[i]]))
  })
}
const trials = rows('pressure.csv')
const calls = rows('calls.csv')
const clientOnly = read('manifest.txt')[0].includes('client_only=1')
const engines = clientOnly ? ['match-aot','match-tokio','match-cpp'] : ['match-rill','match-limit','match-batch']
assert.equal(trials.length, engines.length*rounds)
const out = clientOnly ? ['# Client socket costs by server', '',
  'Medians of '+rounds+' trials in µs per verified update. Only the generator uses call probes. Process totals cover all threads.','',
  '| Server | k updates/s | Server CPU | Server kernel CPU | Client CPU | Client kernel CPU | Client send CPU | Client receive CPU |',
  '|---|---:|---:|---:|---:|---:|---:|---:|'] : ['# Diagnostic call costs', '',
  'Median of '+rounds+' runs. Estimates are µs per verified update, summed across the indicated threads. Poll includes calls with and without a timeout. The acceptor and control threads are excluded.','',
  '| Mode | k updates/s | Server CPU, all threads | Server kernel CPU | Worker send CPU | Worker receive CPU | Worker poll CPU | Sender send CPU | Sender receive CPU |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|']
const wall = clientOnly ? ['','## Client elapsed time including waits','',
  '| Server | Send | Receive | Server voluntary switches per 1k updates | Client cores |','|---|---:|---:|---:|---:|'] : ['','## Elapsed time including waits','',
  '| Mode | Worker send | Worker receive | Worker poll | Sender send | Sender receive |',
  '|---|---:|---:|---:|---:|---:|']
const raw = ['engine,run,scope,operation,samples,estimated_cpu_us_update,estimated_elapsed_us_update']
for (const engine of engines) {
  const runs = trials.filter(t=>t.engine===engine)
  assert.deepEqual(runs.map(t=>+t.run),Array.from({length:rounds},(_,i)=>i+1))
  const costs = runs.map(t=>{
    assert.ok(+t.updates > 0 && +t.expired === 4 && +t.least > 0)
    if (clientOnly) {
      assert.ok(+t.workers===2 && +t.senders===2 && +t.window===32 && +t.refill===1 && +t.clients===4096)
      assert.ok(t.completions==='fifo' && +t.read_probes===0 && t.ordering==='shuffle' && +t.idle_ms===3000)
    }
    const data = calls.filter(x=>x.engine===engine && x.run===t.run &&
      (/^Rill \d+$/.test(x.thread) || /^Generator \d+$/.test(x.thread)))
    assert.equal(new Set(data.map(x=>x.thread)).size,(clientOnly ? 0 : +t.workers) + +t.senders)
    const cost = (scope,op)=>{
      const selected = data.filter(x=>x.side===scope && x.operation.startsWith(op))
      if (clientOnly) assert.equal(new Set(selected.map(s=>s.thread)).size,+t.senders)
      const n = selected.reduce((s,x)=>s+Number(x.samples),0)
      assert.ok(n>0)
      const estimate = field => selected.reduce((sum,x)=>{
        const pair = data.find(y=>y.thread===x.thread && y.operation==='ClockPair')
        return sum + (+x[field] - x.samples*pair[field]/pair.samples)
      },0)*64/(+t.updates*1000)
      const cpu = estimate('cpu_ns')
      const elapsed = estimate('elapsed_ns')
      assert.ok(Number.isFinite(cpu) && Number.isFinite(elapsed))
      raw.push([engine,t.run,scope,op,n,cpu,elapsed].join(','))
      return {cpu,elapsed}
    }
    if (clientOnly) return [cost('client','Send'),cost('client','Receive')]
    return [cost('server','Send'),cost('server','Receive'),cost('server','Poll'),cost('client','Send'),cost('client','Receive')]
  })
  const median = values => {
    const a = values.sort((a,b)=>a-b)
    return ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(2)
  }
  const cols = f => costs[0].map((_,i)=>median(costs.map(row=>row[i][f])))
  out.push('| '+[engine,median(runs.map(t=>t.updates_s/1000)),median(runs.map(t=>+t.cpu_us_update)),
    median(runs.map(t=>(t.cpu_s-t.server_user_s)*1e6/t.updates)),
    ...clientOnly ? [median(runs.map(t=>+t.client_us_update)),median(runs.map(t=>t.client_us_update-t.client_user_s*1e6/t.updates))] : [],
    ...cols('cpu')].join(' | ')+' |')
  wall.push('| '+[engine,...cols('elapsed'),
    ...clientOnly ? [median(runs.map(t=>1000*t.server_voluntary/t.updates)),median(runs.map(t=>+t.client_cores))] : []
  ].join(' | ')+' |')
}
writeFileSync(join(dir,'costs.csv'),raw.join('\n')+'\n')
writeFileSync(join(dir,'summary.md'),[...out,...wall,'',
  'The probe samples about 1/64 calls. Subtract each thread’s mean clock-pair cost and multiply the sampled total by 64 before dividing by verified updates. These estimates include native interop and userspace work within the timed boundary. Only the process kernel '+(clientOnly?'columns isolate':'column isolates')+' kernel CPU. Elapsed times overlap across threads. Sampling noise and independent medians preclude exact sums.',''].join('\n'))
