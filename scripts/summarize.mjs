// Numeric CSV emitted by Rill.Benchmarks. Fail on missing runs or incorrect traffic totals.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync, existsSync } from 'node:fs'
import { join } from 'node:path'

const dir = process.argv[2] ?? 'artifacts/comparison'
const path = name => join(dir, name)
const read = name => readFileSync(path(name), 'utf8').trim().split(/\r?\n/)
const write = (name, lines) => writeFileSync(path(name), lines.join('\n') + '\n')
const median = values => {
  const sorted = [...values].sort((a,b) => a - b)
  return (sorted[(sorted.length - 1) >> 1] + sorted[sorted.length >> 1]) / 2
}
const fixed = (n, digits = 2) => n.toFixed(digits)

function csv(file) {
  const [header, ...rows] = read(file)
  const keys = header.split(',')
  return rows.map(row => {
    const fields = row.split(',')
    assert.equal(keys.length, fields.length, row)
    return Object.fromEntries(keys.map((key, i) => {
      const v = fields[i]
      assert(v.length > 0)
      if (['variant', 'policy', 'work'].includes(key)) return [key, v]
      assert(Number.isFinite(+v), row)
      return [key, +v]
    }))
  })
}

const workloads = {
  http: {name: 'HTTP object', clients: 8, rx: 41, tx: 1048660, unit: 'Gbit/s'},
  redis: {name: 'RESP2 cache', clients: 24, rx: 22, tx: 71, unit: 'M GET/s'},
  ws: {name: 'WebSocket state', clients: 1024, rx: 22, tx: 18, unit: 'updates/s'}
}
function verify(r) {
  const {clients, rx, tx} = workloads[r.work]
  assert.equal(r.policy, 'Balanced')
  assert.equal(r.workers, 2)
  assert.equal(r.clients, clients)
  assert.equal(r.rx_bytes, r.operations * rx)
  assert.equal(r.tx_bytes, r.operations * tx)
  assert(r.cpu_s > 0 && r.operations > 0 && r.slowest_client_ops > 0)
  assert(r.p50_us <= r.p99_us && r.p99_us <= r.p999_us && r.p999_us <= r.max_us)
  if (r.work === 'redis') assert.equal(r.operations % 16, 0)
  if (r.work === 'ws') assert.equal(r.operations, r.slowest_client_ops * 128)
  r.rate = r.work === 'http' ? r.body_gbps : r.ops_s / (r.work === 'redis' ? 1e6 : 1)
}

const trials = csv('trials.csv')
assert(trials.length > 0)
const variants = ['session','protocol','timed']
if (trials.some(r => r.variant === 'baseline')) variants.unshift('baseline')
const rounds = Math.max(...trials.map(r => r.run))
const runs = Array.from({length: rounds}, (_, i) => i + 1)
assert.equal(trials.length, rounds * variants.length * 3)
const metrics = ['rate','p50_us','p99_us','p999_us','cpu_us_op','cpu_cores','alloc_B_op','rss_high_MiB','turns','polls','blocked','rearms']
const results = []
const md = ['# Rill TCP comparison', '',
  'Medians across ' + rounds + ' trials per variant with two Balanced workers. Ranges are observed minima and maxima. The ≥50 ms column adds all slow responses across the trials.', '',
  'Baseline is 0.2 when supplied. Session and Protocol use the same build and parsers. Timed adds one rolling idle deadline per connection.', '']
for (const [work, spec] of Object.entries(workloads)) {
  md.push('## ' + spec.name, '',
    '| Variant | ' + spec.unit + ' | Range | CPU µs/op | p99 ms | Alloc B/op | Peak MiB | ≥50 ms |',
    '|---|---:|---:|---:|---:|---:|---:|---:|')
  for (const variant of variants) {
    const rows = trials.filter(r => r.work === work && r.variant === variant)
    assert.deepEqual(rows.map(r => r.run), runs)
    rows.forEach(verify)
    const summary = {work, variant}
    for (const key of metrics) {
      const values = rows.map(r => r[key])
      summary[key] = median(values)
      summary[key + '_min'] = Math.min(...values)
      summary[key + '_max'] = Math.max(...values)
    }
    summary.missed = rows.reduce((sum, r) => sum + r.miss_50ms, 0)
    results.push(summary)
    const s = summary
    md.push('| ' + [variant, fixed(s.rate), fixed(s.rate_min) + '–' + fixed(s.rate_max),
      fixed(s.cpu_us_op, 3), fixed(s.p99_us / 1000, 3), fixed(s.alloc_B_op, 4),
      fixed(s.rss_high_MiB), s.missed].join(' | ') + ' |')
  }
  md.push('')
}
const memory = [], longRuns = []
md.push('## Idle WebSockets', '', 'Median growth over a warmed server after forced collection, in three fresh processes per variant.', '',
  '| Variant | Heap B/connection at 4,096 | RSS growth MiB | Heap growth after close KiB |',
  '|---|---:|---:|---:|')
for (const variant of variants) {
  const rows = csv(variant + '-memory.csv')
  for (const run of [1,2,3]) {
    const sample = rows.filter(r => r.run === run)
    assert.deepEqual(sample.map(r => r.connections), [0,128,512,1024,2048,4096,0])
    assert.equal(sample.at(-1).closed, 1)
  }
  const live = rows.filter(r => r.connections === 4096)
  const closed = rows.filter(r => r.closed === 1)
  memory.push([variant, fixed(median(live.map(r => r.heap_growth)) / 4096, 1),
    fixed(median(live.map(r => r.rss_growth)) / 1048576), fixed(median(closed.map(r => r.heap_growth)) / 1024)])
  md.push('| ' + memory.at(-1).join(' | ') + ' |')
}
let first = true
for (const variant of variants) {
  if (!existsSync(path(variant + '-soak.csv'))) continue
  const [r] = csv(variant + '-soak.csv')
  verify(r)
  const duration = r.operations / 2560
  assert(duration >= 60 && Number.isInteger(duration))
  const points = read(variant + '-checkpoints.csv')
  assert.equal(points.length, Math.floor((duration - 1) / 10))
  points.forEach((line, i) => {
    const [seconds, active, rss, heap, cpu, operations] = line.split(',').map(Number)
    assert.equal(seconds, (i+1)*10)
    assert.equal(active,1024)
    assert.equal(operations, seconds*2560)
    assert(rss > 0 && heap > 0 && cpu > 0)
  })
  if (first) {
    md.push('', '## Longer WebSocket trials', '',
      '| Variant | Seconds | Updates | p99 ms | Maximum ms | ≥50 ms | CPU seconds | Peak MiB |',
      '|---|---:|---:|---:|---:|---:|---:|---:|')
    first = false
  }
  longRuns.push([variant, duration, r.operations, fixed(r.p99_us/1000,3),
    fixed(r.max_us/1000,3), r.miss_50ms, fixed(r.cpu_s), fixed(r.rss_high_MiB)])
  md.push('| ' + longRuns.at(-1).join(' | ') + ' |')
}
md.push('', 'The RESP2 latency sample covers a 16-GET pipeline. WebSocket throughput is paced at 2,560 updates/s. Latency includes the client schedule and verification. Process memory excludes kernel socket buffers.')
const heartbeats = existsSync(path('heartbeats.csv')) ? csv('heartbeats.csv') : []
if (heartbeats.length) {
  md.push('', '## Simultaneous deadlines', '',
    'One worker pushes 100 messages per client at 50 Hz. The 128 clients share the same starting deadline. Lateness is measured at callback entry.', '',
    '| Run | Callbacks | p50 µs | p99 µs | Max µs | ≥20 ms |', '|---|---:|---:|---:|---:|---:|')
  for (const r of heartbeats) {
    assert.equal(r.callbacks, r.clients * r.ticks)
    assert(r.max_us >= r.p99_us && r.p99_us >= r.p50_us && r.p50_us >= 0)
    md.push('| ' + [r.run, r.callbacks, r.p50_us, r.p99_us, r.max_us, r.late_periods].join(' | ') + ' |')
  }
}
const template = readFileSync(new URL('./report.html', import.meta.url), 'utf8')
const data = {variants, rounds, trials, results, memory, longRuns, heartbeats}
writeFileSync(path('report.html'), template.replace('@@DATA@@', JSON.stringify(data)))
const keys = Object.keys(results[0])
write('summary.csv', [keys.join(','), ...results.map(row => keys.map(k => row[k]).join(','))])
write('summary.md', md)
console.log(md.join('\n'))
