// Linux diagnostic only. Include every round, including high guest steal time.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const root = process.argv[2] ?? 'artifacts/placement'
const read = name => readFileSync(join(root,name),'utf8').trim().split('\n')
const [,count,server,client] = /^rounds=(\d+) server=(\d+,\d+) client=(\d+,\d+)$/.exec(read('manifest.txt')[0])
const rounds = Number(count)
assert.ok(rounds>0 && new Set((server+','+client).split(',').map(Number)).size===4)
const [header,...lines] = read('pressure.csv')
const keys = header.split(',')
const rows = lines.map(line=>{
  const fields = line.split(',')
  assert.equal(fields.length,keys.length)
  const t = Object.fromEntries(keys.map((key,i)=>[key,fields[i] === '' ? null :
    Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
  assert.ok(t.engine==='match-rill' && t.workers===2 && t.senders===2 && t.clients===4096)
  assert.ok(t.idle_ms===3000 && t.expired===4 && t.least>0 && t.seconds>=3.99)
  assert.ok(t.window===32 && t.refill===1 && t.masks==='buffer' && t.completions==='fifo')
  assert.ok(t.read_probes===0 && t.pacing==='unpaced' && t.rate===0)
  assert.ok(Math.abs(t.updates-t.seconds*t.updates_s)<0.001)
  assert.ok(4092*t.least<=t.updates && t.updates<=4092*t.most)
  for (const k of ['cpu_s','server_user_s','server_voluntary','polls','cpu_us_update','client_us_update','p99_us'])
    assert.ok(Number.isFinite(t[k]) && t[k]>=0,k)
  assert.ok(t.cpu_s>=t.server_user_s && t.p99_us>=t.p50_us)
  assert.ok(t.vm_steal_pct===null || (t.vm_steal_pct>=0 && t.vm_steal_pct<=100))
  return t
})
assert.equal(rows.length,rounds*6)

const out = ['# WebSocket sender and worker placement','',
  'Medians of '+rounds+' fresh processes per setting. Server CPUs '+server+' and client CPUs '+client+'. Ranges include all runs. Each run used 4,096 sessions with four verified idle expirations.','',
  '| Placement | Order | k updates/s | Range | p99 µs | Server µs/update | Kernel µs/update | Client µs/update | Voluntary switches/1k | Polls/update | Guest steal % | Max steal % |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const switches = t=>1000*t.server_voluntary/t.updates
let greater = 0
for (const placement of ['mask','aligned','crossed']) {
  let reference
  for (const order of ['shuffle','paired']) {
    const group = rows.filter(t=>t.placement===placement && t.ordering===order)
    assert.deepEqual(group.map(t=>t.run),Array.from({length:rounds},(_,i)=>i+1))
    if (order==='shuffle') reference = group
    else greater += group.filter((t,i)=>switches(t)>switches(reference[i])).length
    function stat(f,digits=2,kind='median') {
      const a = group.map(f).sort((a,b)=>a-b)
      if (a.includes(null)) return '—'
      assert.ok(a.every(Number.isFinite))
      if (kind==='range') return a[0].toFixed(digits)+'–'+a.at(-1).toFixed(digits)
      if (kind==='max') return a.at(-1).toFixed(digits)
      return ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(digits)
    }
    const rate = t=>t.updates_s/1000
    const fields = [placement,order,stat(rate,1),stat(rate,1,'range'),stat(t=>t.p99_us,0),
      stat(t=>t.cpu_us_update),stat(t=>1e6*(t.cpu_s-t.server_user_s)/t.updates),stat(t=>t.client_us_update),
      stat(switches,0),stat(t=>t.polls/t.updates),stat(t=>t.vm_steal_pct,1),stat(t=>t.vm_steal_pct,1,'max')]
    out.push('| '+fields.join(' | ')+' |')
  }
}
out.push('','Paired order had more voluntary server context switches per thousand updates in '+greater+
  ' of '+rounds*3+' comparisons within the same round and placement. Kernel time is total server CPU less user CPU. Steal is guest-wide. No rates were adjusted.','')
writeFileSync(join(root,'summary.md'),out.join('\n'))
