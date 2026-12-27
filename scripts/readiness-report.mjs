// Validate the repeated pressure and fairness matrices before summarizing.
import {strict as assert} from 'node:assert'
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
const dir = process.argv[2] ?? 'artifacts/readiness'
const read = file => readFileSync(join(dir,file),'utf8').trim().split('\n')
const rounds = Number(/^rounds=(\d+)/.exec(read('manifest.txt')[0])[1])
assert.ok(rounds > 0)
function csv(file) {
  const [header,...lines] = read(file)
  const keys = header.split(',')
  return lines.map(line => {
    const fields = line.split(',')
    assert.equal(fields.length, keys.length)
    return Object.fromEntries(keys.map((key,i) => [key,fields[i] === '' ? null :
      Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
  })
}
function stats(rows) {
  assert.deepEqual(rows.map(r => r.run),Array.from({length:rounds},(_,i)=>i+1))
  const values = key => rows.map(r => {
    const v = typeof key === 'string' ? r[key] : key(r)
    assert.ok(Number.isFinite(v))
    return v
  })
  const sum = key => values(key).reduce((a,b)=>a+b)
  const med = (key,digits=2) => {
    const a = values(key).sort((a,b)=>a-b)
    return ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(digits)
  }
  const range = key => Math.round(Math.min(...values(key)))+'–'+Math.round(Math.max(...values(key)))
  return {sum,med,range}
}
const pressure = csv('pressure.csv')
const mixed = csv('mixed.csv')
assert.equal(pressure.length,rounds*7)
assert.equal(mixed.length,rounds*3)
const engines = ['match-rill','match-limit','match-batch']
const out = ['# Readiness and fairness controls','',
  'Medians of '+rounds+' trials per row. Ranges span all runs. Repeat counts and missed probes are totals.','',
  '| Mode | Workers | Senders | k updates/s | Range | p99 µs | CPU µs/update | Server cores | Client cores | Polls/update | Repeat events |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
function row(...cells) {out.push('| '+cells.join(' | ')+' |')}
for (const [workers,senders] of [[1,2],[1,3],[2,2]]) {
  for (const name of senders===3 ? ['match-rill'] : engines) {
    const rows = pressure.filter(r => r.workers===workers && r.senders===senders && r.engine===name)
    const {sum,med,range} = stats(rows)
    for (const r of rows) {
      assert.ok(r.clients===4096 && r.expired===4 && r.least>0 && r.senders*r.window===72 &&
        r.ordering==='shuffle' && r.refill===1 && r.masks==='buffer' && r.completions==='fifo' && r.rate===0)
      assert.ok(Number.isInteger(r.events) && Number.isInteger(r.repeat_events) && r.events>=r.repeat_events)
      assert.ok(Math.abs(r.updates_s*r.seconds-r.updates)<0.001)
    }
    const rate = r => r.updates_s/1000
    row(name,workers,senders,med(rate,1),range(rate),med('p99_us',0),med('cpu_us_update'),
      med('server_cores'),med('client_cores'),med(r => r.polls/r.updates,3),sum('repeat_events'))
  }
}
out.push('', '## One worker, 32 bulk HTTP clients and four probe clients', '',
  '| Mode | Gbit/s | Download p99 ms | Probe RTT p99 ms | Scheduled probe p99 ms | Probes ≥50 ms | Probes |',
  '|---|---:|---:|---:|---:|---:|---:|')
for (const name of engines) {
  const rows = mixed.filter(r => r.runtime===name)
  const {sum,med} = stats(rows)
  assert.ok(rows.every(r=>r.workers===1 && r.probes===3000 && r.slowest>0))
  row(name,med('body_gbps'),med(r=>r.download_p99_us/1000),med(r=>r.probe_rtt_p99_us/1000),
    med(r=>r.probe_p99_us/1000),sum('miss_50ms'),sum('probes'))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
