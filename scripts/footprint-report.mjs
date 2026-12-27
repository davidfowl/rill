// Validate complete runs before computing any medians. All input is emitted
// by the Linux benchmark harness, with numeric fields and short fixed labels.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const root = process.argv[2] ?? 'artifacts/footprint'
const read = (dir,file) => readFileSync(join(root,dir,file),'utf8').trim().split('\n')
function csv(dir,file) {
  const [header,...lines] = read(dir,file+'.csv')
  const keys = header.split(',')
  return lines.map(line => {
    const fields = line.split(',')
    assert.equal(fields.length, keys.length, line)
    return Object.fromEntries(keys.map((key,i) => [key,fields[i] === '' ? null :
      Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
  })
}
const samples = process.argv[3] === 'samples'
const placed = process.argv[3] === 'placed'
const resident = placed || process.argv[3] === 'resident'
const dir = placed ? '.' : 'resident'
const out = [resident ? '# Resident memory of matched WebSocket hosts' : samples ? '# WebSocket output storage and sample allocations' : '# WebSocket resident memory and client wakeups', '']
function table(title, columns) {
  out.push('## '+title, '', '| '+columns.join(' | ')+' |', '|---|'+'---:|'.repeat(columns.length-1))
}
function row(...fields) { out.push('| '+fields.join(' | ')+' |') }
function group(rows, rounds) {
  assert.ok(rounds > 0)
  assert.deepEqual(rows.map(r=>r.run).sort((a,b)=>a-b), Array.from({length:rounds},(_,i)=>i+1))
  return (select, digits=2, range=false) => {
    const a = rows.map(select).sort((a,b)=>a-b)
    assert.ok(a.every(Number.isFinite))
    if (range) return a[0].toFixed(digits)+'–'+a.at(-1).toFixed(digits)
    return ((a[Math.floor((rounds-1)/2)] + a[Math.floor(rounds/2)])/2).toFixed(digits)
  }
}

const [,count,names] = /^rounds=(\d+) peers=(.+)$/.exec(read(dir,'manifest.txt')[0])
const peers = names.split(' ')
const idle = csv(dir,'idle')
assert.equal(idle.length, 6*peers.length*count)
if (placed) {
  const cpus = read(dir,'manifest.txt').find(line=>line.startsWith('cpus=')).slice(5).split(',')
  assert.ok(cpus.length===4 && new Set(cpus).size===4)
  assert.deepEqual(peers,['match-aot-speed-wheel','match-tokio','match-cpp'])
  out.push('One listener and four pinned workers per process. Each session completed a handshake and an update before the snapshot, then verified a second update after the last snapshot.','')
}
assert.ok(idle.every(t=>t.workers===(placed ? 4 : 2) && t.rss_KiB > 0 && t.pss_KiB > 0 && t.rss_KiB >= t.private_KiB))
out.push('Linux smaps medians over '+count+' fresh servers per setting. Ranges include all runs. The last column counts runs below 7 MiB at 4,096 sessions. Growth divides each process’s RSS change by 4,095 additional sessions.', '')
for (const deadline of [0,300000]) {
  table(deadline ? 'Five-minute deadline per connection' : 'No deadline',
    ['Server','RSS MiB at 1','At 1,024','At 4,096','Range at 4,096','Anonymous MiB','Crypto mappings MiB','Growth B/session','Below 7 MiB'])
  for (const name of peers) {
    const data = n => idle.filter(t=>t.runtime===name && t.idle_ms===deadline && t.connections===n)
    const rss = r=>r.rss_KiB/1024
    const last = data(4096)
    const stats = group(last,+count)
    row(name,...[1,1024,4096].map(n=>group(data(n),+count)(rss)),stats(rss,2,true),
      stats(t=>t.anonymous_KiB/1024),stats(t=>t.crypto_mapping_KiB/1024),
      stats(t=>(t.rss_KiB-data(1).find(r=>r.run===t.run).rss_KiB)*1024/4095,0),
      last.filter(t=>t.rss_KiB<7168).length+'/'+count)
  }
  out.push('')
}
if (samples) {
  const trials = csv('.','pressure')
  assert.deepEqual(peers,['aot-reference','aot','aot-small'])
  assert.equal(trials.length,peers.length*count)
  for (const t of trials) {
    assert.ok(t.workers===2 && t.clients===4096 && t.expired===4 && t.least>0 && t.updates>=4092*t.least)
    assert.ok(t.senders===2 && t.window===32 && t.refill===1 && t.ordering==='shuffle' && t.completions==='fifo')
    assert.ok(t.idle_ms===3000 && t.rate===0 && t.masks==='buffer' && t.read_probes===0)
    assert.ok(Math.abs(t.updates_s*t.seconds-t.updates)<0.001)
  }
  table('C# WebSocket sample with a three-second idle deadline',
    ['Server','k updates/s','Range','p99 µs','Server µs/update','Kernel µs/update','Client µs/update','Client cores'])
  for (const name of peers) {
    const median = group(trials.filter(t=>t.engine===name),+count)
    const k = t=>t.updates_s/1000
    row(name,median(k,1),median(k,1,true),median(t=>t.p99_us,0),median(t=>t.cpu_us_update),
      median(t=>1e6*(t.cpu_s-t.server_user_s)/t.updates),median(t=>t.client_us_update),median(t=>t.client_cores))
  }
  out.push('', 'Medians over '+count+' fresh processes per build. All data replies and four expirations verified per trial.', '')
  const alloc = csv('.','allocations')
  assert.equal(alloc.length,3*count)
  table('JIT with Server GC and timed sample protocols',
    ['Work','Verified operations','Total worker 0 bytes','Total worker 1 bytes','Positive control bytes per worker'])
  for (const work of ['http','redis','ws']) {
    const rows = alloc.filter(t=>t.work===work)
    group(rows,+count)
    const controls = []
    for (const t of rows) {
      assert.ok(t.clients===8 && t.workers===2 && t.rounds>0 && t.operations===t.clients*t.rounds*(work==='redis'?16:1))
      assert.equal(t.written_B,t.operations*({http:1048660,redis:71,ws:18})[work])
      assert.equal(t.read_B,t.operations*({http:41,redis:22,ws:22})[work])
      assert.ok([t.worker0_B,t.worker1_B,t.control0_B,t.control1_B].every(b=>Number.isSafeInteger(b) && b>=0))
      assert.ok(t.control0_B>=4096 && t.control1_B>=4096)
      controls.push(t.control0_B,t.control1_B)
    }
    const total = key => rows.reduce((sum,t)=>sum+t[key],0)
    row(work,total('operations'),total('worker0_B'),total('worker1_B'),Math.min(...controls)+'–'+Math.max(...controls))
  }
  out.push('', 'Totals across '+count+' trials per workload. Control allocations occurred before each measured window. Setup, the load generator, native memory and other threads are excluded.', '')
} else if (!resident) for (const workers of [1,2]) {
  const dir = workers===1 ? 'wakes' : 'wakes2'
  const [,rounds,n] = /^rounds=(\d+) workers=(\d+) /.exec(read(dir,'manifest.txt')[0])
  assert.equal(+n,workers)
  const trials = csv(dir,'pressure')
  const calls = csv(dir,'calls')
  assert.equal(trials.length, 3*rounds)
  for (const t of trials) {
    assert.ok(t.workers===workers && t.engine==='match-rill' && t.clients===4096 && t.expired===4 && t.least>0)
    assert.ok(t.senders===2 && t.window===36 && t.refill===1 && t.ordering==='shuffle' && t.completions==='fifo')
    assert.ok(t.idle_ms===3000 && t.rate===0 && t.masks==='buffer' && Math.abs(t.updates_s*t.seconds-t.updates)<0.001)
    assert.ok(t.empty_reads>=t.fallbacks*t.read_probes && t.empty_reads<=t.updates*t.read_probes && t.fallbacks<=t.updates)
    const data = calls.filter(s=>s.run===t.run && s.read_probes===t.read_probes && s.engine===t.engine && s.side==='server')
    let sum = 0
    for (let i=0;i<workers;i++) {
      const one = op => {
        const rows = data.filter(s=>s.thread==='Rill '+i && s.operation===op)
        assert.ok(rows.length===1 && rows[0].samples>0)
        return rows[0]
      }
      const send = one('Send'), clock = one('ClockPair')
      sum += send.cpu_ns-send.samples*clock.cpu_ns/clock.samples
    }
    t.send = sum*64/(1000*t.updates)
  }
  table('Diagnostic build with '+workers+' server worker'+(workers===1?'':'s'),
    ['Client retries','k updates/s','Range','p99 µs','Server µs/update','Kernel µs/update','Send µs/update','Client cores','Client µs/update','Voluntary client switches/1k','Empty reads/update','Fallback %'])
  for (const p of [0,8,64]) {
    const median = group(trials.filter(t=>t.read_probes===p), +rounds)
    const k = t=>t.updates_s/1000
    row(p,median(k,1),median(k,1,true),median(t=>t.p99_us,0),median(t=>t.cpu_us_update),
      median(t=>1e6*(t.cpu_s-t.server_user_s)/t.updates),median(t=>t.send),median(t=>t.client_cores),
      median(t=>t.client_us_update),median(t=>1000*t.client_voluntary/t.updates,0),
      median(t=>t.empty_reads/t.updates),p ? median(t=>100*t.fallbacks/t.updates) : '—')
  }
  out.push('', 'Medians over '+rounds+' trials. The send column estimates worker CPU inside the send call, including interop. The kernel column covers the whole server process. These columns overlap. Fallback counts clients exhausting all probes before a blocking read. A blocking read may return immediately.', '')
}
writeFileSync(join(root,'summary.md'),out.join('\n'))
