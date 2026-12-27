// Validate the complete matrix, including late sends and the final drain.
// The arrival schedule runs four seconds, even when the process runs longer.
import assert from 'node:assert/strict'
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
const root = process.argv[2] ?? 'artifacts/pacing'
const read = file=>readFileSync(join(root,file),'utf8').trim().split('\n')
const rounds = Number(/^rounds=(\d+)/.exec(read('manifest.txt')[0])[1])
assert.ok(rounds>0)
const [header,...lines] = read('pressure.csv')
const keys = header.split(',')
const rows = lines.map(line=>{
  const fields = line.split(',')
  assert.equal(fields.length,keys.length)
  return Object.fromEntries(keys.map((key,i)=>[key,fields[i] === '' ? null :
    Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
})
assert.equal(rows.length,9*rounds)
const out = ['# Paced WebSocket arrivals','',
  'Medians of '+rounds+' fresh processes per row. Each sender retains its share of the original four-second schedule until it verifies every reply. The window holds at most 72 updates across all senders.','',
  '## Timing and backlog','',
  '| Server | Target k/s | Senders | Reader | Verified in 4 s, k/s | Range | Verified by end | Drain ms | Dispatch p99 ms | Scheduled p99 ms | Late at dispatch | Late at verification |',
  '|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|']
const cost = ['','## From dispatch to verification','',
  '| Server | Target k/s | Senders | Reader | p50 µs | p99 µs | Early reads | Server µs/update | Client µs/update | Server cores | Client cores | Throttled ms |',
  '|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|']
const row = fields=>'| '+fields.join(' | ')+' |'
function summarize(engine,rate,senders,pacing) {
  const trials = rows.filter(t=>t.engine===engine && t.rate===rate && t.senders===senders && t.pacing===pacing)
  assert.deepEqual(trials.map(t=>t.run),Array.from({length:rounds},(_,i)=>i+1))
  for (const t of trials) {
    assert.ok(t.workers===2 && t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.least>0)
    assert.ok(t.ordering==='shuffle' && t.masks==='buffer' && t.completions==='fifo' && t.read_probes===0)
    assert.ok(t.window*senders===72 && t.refill===1 && t.updates===4*rate && t.seconds>3.99)
    assert.ok(Math.abs(t.updates-t.seconds*t.updates_s)<0.001)
    assert.ok(t.updates>=4092*t.least && t.updates<=4092*t.most)
    for (const key of ['verified_by_end','dispatch_by_end','dispatch_miss_500us','scheduled_miss_500us','early_reads','early_empty']) {
      const n = t[key]
      assert.ok(Number.isSafeInteger(n) && n>=0 && (key==='early_empty' || n<=t.updates), key)
    }
    const outstanding = t.dispatch_by_end-t.verified_by_end
    assert.ok(outstanding>=0 && outstanding<=72 && t.verified_by_end>0)
    assert.ok(t.scheduled_miss_500us>=t.dispatch_miss_500us)
    assert.ok(t.scheduled_p99_us>=Math.max(t.p99_us,t.dispatch_p99_us))
    assert.ok(t.p50_us<=t.p99_us)
    if (pacing==='fixed') assert.equal(t.early_reads+t.early_empty,0)
    for (const k of ['dispatch','scheduled'])
      assert.equal(t[k+'_p99_us']<500,t[k+'_miss_500us']<=t.updates/100)
    // After the end, only the final half millisecond of scheduled
    // arrivals could still be on time.
    assert.ok(t.updates-t.dispatch_by_end<=t.dispatch_miss_500us+Math.ceil(rate/2000))
    assert.ok(t.updates-t.verified_by_end<=t.scheduled_miss_500us+Math.ceil(rate/2000))
  }
  function report(f,digits=2,range=false) {
    const a = trials.map(f).sort((a,b)=>a-b)
    assert.ok(a.every(Number.isFinite))
    return range ? a[0].toFixed(digits)+'–'+a.at(-1).toFixed(digits) :
      ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(digits)
  }
  const fraction = k=>report(t=>100*t[k]/t.updates,3)+'%'
  const goodput = t=>t.verified_by_end/4000
  const labels = [engine,rate/1000,senders,pacing]
  out.push(row([...labels,report(goodput,1),report(goodput,1,true),fraction('verified_by_end'),
    report(t=>Math.max(0,t.seconds-4)*1000),report(t=>t.dispatch_p99_us/1000,3),
    report(t=>t.scheduled_p99_us/1000,3),fraction('dispatch_miss_500us'),fraction('scheduled_miss_500us')]))
  cost.push(row([...labels,report(t=>t.p50_us,0),report(t=>t.p99_us,0),fraction('early_reads'),
    report(t=>t.cpu_us_update),report(t=>t.client_us_update),report(t=>t.server_cores),report(t=>t.client_cores),
    trials.every(t=>t.throttled_ms!=null) ? report(t=>t.throttled_ms,1) : '—']))
}
for (const mode of ['fixed','eager']) summarize('match-rill',100000,2,mode)
for (const senders of [2,3])
  for (const peer of ['match-rill','match-tokio','match-cpp']) summarize(peer,300000,senders,'fixed')
summarize('match-rill',300000,2,'eager')
out.push(...cost,'',
  'Late means at least 500 µs from the scheduled arrival. Dispatch is the start of the client update. Scheduled latency ends after full reply verification. Early reads are replies verified while waiting for a subsequent send. CPU and throttling include catch-up. The paced generator spins between arrivals, so client CPU includes intentional waiting.','')
writeFileSync(join(root,'summary.md'),out.join('\n'))
