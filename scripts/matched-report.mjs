// Validate an entire rotated matrix before computing medians. Numeric CSV only,
// apart from the peer names, workload names and fixed labels in the harness.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const dir = process.argv[2] ?? 'artifacts/matched'
const read = name => readFileSync(join(dir, name), 'utf8').trim().split('\n')
const [, studies, count, names] = /^studies=(.+) rounds=(\d+) peers=(.+)$/.exec(read('manifest.txt')[0])
const rounds = Number(count)
const peers = names.split(' ')
assert.ok(rounds > 0 && new Set(peers).size === peers.length)
const out = ['# Matched Linux loopback trials', '',
  'Medians of '+rounds+' runs per configuration. Ranges span all runs. Each p99 is the median of the run percentiles. CPU time includes all process threads.', '']
function csv(name) {
  const [header, ...rows] = read(name+'.csv')
  const keys = header.split(',')
  return rows.map(line => {
    const fields = line.split(',')
    assert.equal(fields.length, keys.length, line)
    return Object.fromEntries(keys.map((k, i) => {
      const value = fields[i]
      return [k, !value ? null : Number.isFinite(Number(value)) ? Number(value) : value]
    }))
  })
}
function table(title, columns) {
  out.push('## '+title, '', '| '+columns.join(' | ')+' |', '|---|'+'---:|'.repeat(columns.length-1))
}
function row(...fields) { out.push('| '+fields.join(' | ')+' |') }
function group(data, peer, matches) {
  const rows = data.filter(r => (r.engine ?? r.runtime) === peer && matches(r))
  assert.deepEqual(rows.map(r => r.run).sort((a,b) => a-b), Array.from({ length: rounds }, (_, i) => i+1), peer)
  const values = key => rows.map(r => {
    const n = typeof key === 'function' ? key(r) : r[key]
    assert.ok(Number.isFinite(n), String(key))
    return n
  }).sort((a,b) => a-b)
  const median = (key, digits=2) => {
    const a = values(key)
    return ((a[Math.floor((rounds-1)/2)] + a[Math.floor(rounds/2)])/2).toFixed(digits)
  }
  const range = (key, digits=0) => {
    const a = values(key)
    return a[0].toFixed(digits)+'–'+a.at(-1).toFixed(digits)
  }
  return { rows, median, range }
}

const configs = {
  order: ['linear', 'shuffle'],
  senders: [1, 2, 4, 8],
  pace: [150000, 200000, 300000],
  policies: ['rolling']
}
for (const study of studies.split(' ')) {
  if (study === 'network') {
    const data = csv('network')
    const idle = csv('idle')
    assert.equal(data.length, 2*peers.length*rounds)
    assert.equal(idle.length, 3*peers.length*rounds)
    table('HTTP, Redis and idle WebSockets', ['Server','HTTP Gbit/s','CPU µs/object','p99 ms','M GET/s','CPU µs/GET','Batch p99 µs','Idle MiB at 1','At 1,024','At 4,096'])
    for (const peer of peers) {
      const http = group(data, peer, r => r.work === 'http')
      const redis = group(data, peer, r => r.work === 'redis')
      const rss = [1,1024,4096].map(n => group(idle, peer, r => r.connections === n).median('rss_MiB'))
      for (const r of [...http.rows, ...redis.rows]) {
        assert.ok(r.workers === 2 && r.slowest_client_ops > 0 && r.clients === (r.work === 'http' ? 8 : 24))
        assert.equal(r.operations % (r.work === 'http' ? 1 : 16), 0)
      }
      row(peer, http.median('body_gbps'), http.median('cpu_us_op'), http.median(r => r.p99_us/1e3),
        redis.median(r => r.ops_s/1e6), redis.median('cpu_us_op',3), redis.median('p99_us',0), ...rss)
    }
    out.push('')
    continue
  }
  const data = csv(study)
  assert.equal(data.length, configs[study].length*peers.length*rounds)
  const paced = study === 'pace'
  const policies = study === 'policies'
  const title = { order: 'Connection order', senders: 'Sender count', pace: 'Scheduled updates per second', policies: 'Scheduling and timer controls' }[study]
  table(title, ['Server', 'Setting', 'k updates/s', 'Range', 'p99 µs', 'Server µs/update', 'Client µs/update',
    'Server cores', 'Client cores', 'Server voluntary switches/1k updates', 'Throttled ms/run',
    ...paced ? ['Dispatch p99 µs', 'Scheduled p99 µs', 'Elapsed s'] : []])
  for (const setting of configs[study]) for (const peer of peers) {
    const { rows, median, range } = group(data, peer, r =>
      ({order: r.ordering, senders: r.senders, pace: r.rate, policies: 'rolling'})[study] === setting)
    for (const r of rows) {
      const senders = study === 'senders' ? setting : 2
      assert.equal(r.senders, senders)
      assert.equal(r.window, study === 'order' ? 64 : paced ? 16 : 64/senders)
      assert.equal(r.refill, study === 'order' ? 64 : 1)
      assert.equal(r.rate, paced ? setting : 0)
      assert.equal(r.ordering, study === 'order' ? setting : 'shuffle')
      assert.ok(r.workers === 2 && r.masks === 'buffer' && r.clients === 4096 && r.expired === 4 && r.idle_ms === 3000)
      assert.ok(r.least > 0 && r.updates >= r.least*4092 && r.updates <= r.most*4092)
      assert.ok(Math.abs(r.updates_s*r.seconds-r.updates) < 0.001)
      if (paced) assert.equal(r.updates, setting*4)
    }
    const k = r => r.updates_s/1000
    row(peer, setting, median(k,1), range(k), median('p99_us',0), median('cpu_us_update'), median('client_us_update'),
      median('server_cores'), median('client_cores'), median(r => 1000*r.server_voluntary/r.updates,0), median('throttled_ms',1),
      ...paced ? [median('dispatch_p99_us',0), median('scheduled_p99_us',0), median('seconds',3)] : [])
  }
  out.push('')
  if (policies) {
    table('CPU and scheduler events', ['Server','Server user µs/update','Server kernel µs/update',
      'Client user µs/update','Client kernel µs/update','Polls/update','Would-block/update','Rearms/update','Steals/run'])
    for (const peer of peers) {
      const { rows, median } = group(data, peer, () => true)
      row(peer, median(r => 1e6*r.server_user_s/r.updates), median(r => 1e6*(r.cpu_s-r.server_user_s)/r.updates),
        median(r => 1e6*r.client_user_s/r.updates), median(r => r.client_us_update-1e6*r.client_user_s/r.updates),
        ...rows[0].polls == null ? ['—','—','—','—'] :
          [median(r => r.polls/r.updates), median(r => r.blocked/r.updates), median(r => r.arms/r.updates), median('steals',0)])
    }
    out.push('')
  }
}
// Use the last process snapshot of each active workload. The idle sweep
// measures a different process, with and without deadlines in footprint-report.
if (['network','policies'].every(study=>studies.split(' ').includes(study))) {
  const net = csv('network'), ws = csv('policies')
  table('Server memory under load', ['Server','HTTP MiB','Redis MiB','WebSocket MiB'])
  for (const peer of peers) {
    const http = group(net,peer,t=>t.work==='http')
    const redis = group(net,peer,t=>t.work==='redis')
    const state = group(ws,peer,()=>true)
    assert.ok([...http.rows,...redis.rows].every(r=>r.rss_end_MiB>0) && state.rows.every(r=>r.rss_after_MiB>0))
    row(peer,http.median('rss_end_MiB'),redis.median('rss_end_MiB'),state.median('rss_after_MiB'))
  }
  out.push('', 'Median whole-process RSS at the end of each timed run. The samples include native libraries and exclude the separate client and kernel socket buffers. The WebSocket trial starts with 4,096 sockets and expires four.','')
}
writeFileSync(join(dir,'summary.md'), out.join('\n'))
