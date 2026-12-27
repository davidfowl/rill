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
const out = ['# WebSocket resident memory and client wakeups', '']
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

const [,count,names] = /^rounds=(\d+) peers=(.+)$/.exec(read('resident','manifest.txt')[0])
const peers = names.split(' ')
const idle = csv('resident','idle')
assert.equal(idle.length, 6*peers.length*count)
assert.ok(idle.every(t=>t.workers===2 && t.rss_KiB > 0 && t.pss_KiB > 0 && t.rss_KiB >= t.private_KiB))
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
for (const workers of [1,2]) {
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
