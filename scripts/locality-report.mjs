// Validate the complete matrix before computing any medians.
import assert from 'node:assert/strict'
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'

const root = process.argv[2] ?? 'artifacts/idle'
const read = file => readFileSync(join(root,file),'utf8').trim().split('\n')
const manifest = read('manifest.txt')
const first = manifest[0]
const policy = manifest.find(line=>line.startsWith('policy='))?.slice(7) ?? 'inherited'
const shards = first.includes(' cpus=')
const study = / (timers|codegen|optimized)=1 /.exec(first)?.[1] ?? (shards ? 'shards' : 'idle')
const [title,description,groups,window] = {
  idle: ['Worker wakeups and CPU placement',
    'The split layout has two senders and two workers on disjoint CPUs, 32 slots per sender. The shared layout pins four workers and four senders to the same four CPUs, eight slots per sender. Probes are extra zero-timeout polls allowed after work.',7,8],
  shards: ['Four independent single-worker WebSocket servers','Each sender has eight outstanding slots.',6,8],
  timers: ['Timer index and sender window','Window sizes are per sender. Both timer indexes use the same Native AOT binary.',4,null],
  codegen: ['Native AOT code generation','Each sender has sixteen slots. Both builds use the hierarchical wheel.',2,16],
  optimized: ['WebSocket comparison with sixteen slots per sender',
    'Rill uses the speed-optimized Native AOT host and hierarchical wheel. Each server runs the same compiled wire protocol.',6,16]
}[study]
const rounds = Number(/^rounds=(\d+) /.exec(first)[1])
const cpus = /(?:shared|cpus)=([\d,]+)$/.exec(first)[1].split(',').map(Number)
assert.ok(rounds>0 && cpus.length===4 && new Set(cpus).size===4)
const [header,...lines] = read('pressure.csv')
const keys = header.split(',')
const rows = lines.map(line=>{
  const fields = line.split(',')
  assert.equal(fields.length,keys.length)
  const t = Object.fromEntries(keys.map((k,i)=>[k,!fields[i] ? null :
    Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
  assert.ok(t.clients===4096 && t.expired===4 && t.least>0 && t.idle_ms===3000)
  assert.ok(t.least*4092<=t.updates && t.updates<=4092*t.most)
  assert.ok(t.seconds>3.99 && Math.abs(t.updates_s*t.seconds-t.updates)<0.001)
  assert.ok(t.refill===1 && t.masks==='buffer' && t.completions==='fifo' && t.read_probes===0)
  assert.ok(t.rss_after_MiB>0 && t.rss_before_MiB>0)
  assert.ok(t.cpu_s>=t.server_user_s && t.server_user_s>0 && t.client_user_s>0)
  assert.ok(t.p50_us>0 && t.p50_us<=t.p99_us && t.p99_us<=t.p999_us)
  assert.ok(t.vm_steal_pct===null || (t.vm_steal_pct>=0 && t.vm_steal_pct<=100))
  const split = t.layout==='split'
  assert.ok(t.workers===(split ? 2 : 4) && t.senders===t.workers)
  assert.ok(study==='timers' ? [8,16].includes(t.window) : t.window===(split ? 32 : window))
  assert.ok(Number.isSafeInteger(t.server_voluntary) && Number.isSafeInteger(t.client_involuntary))
  if (study==='codegen') assert.equal(t.engine,'match-aot-wheel')
  if (study==='optimized') assert.equal(t.engine,t.profile==='aot-speed' ? 'match-aot-wheel' : 'match-'+t.profile)
  assert.ok(Math.abs(1e6*t.cpu_s/t.updates-t.cpu_us_update)<0.001)
  if (shards) assert.ok(!t.layout && t.ordering==='paired')
  else assert.ok(t.engine==='match-rill' && t.polls>0 && t.turns>=t.updates)
  if (t.rate) {
    assert.ok(t.pacing==='fixed' && t.updates===t.rate*4)
    for (const key of ['verified_by_end','dispatch_by_end','scheduled_miss_500us','dispatch_miss_500us'])
      assert.ok(Number.isSafeInteger(t[key]) && t[key]>=0, key)
    const outstanding = t.dispatch_by_end - t.verified_by_end
    assert.ok(t.verified_by_end>0 && t.dispatch_by_end<=t.updates && outstanding>=0 && outstanding<=t.window*t.senders)
    assert.ok(t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
    assert.ok(t.scheduled_miss_500us>=t.dispatch_miss_500us && t.scheduled_miss_500us<=t.updates)
    assert.ok(t.updates-t.dispatch_by_end<=t.dispatch_miss_500us+Math.ceil(t.rate/2000))
  } else assert.ok(t.pacing==='unpaced' && t.verified_by_end==null)
  return t
})
assert.equal(rows.length,groups*rounds)
const out = ['# '+title,'',
  'Medians over '+rounds+' fresh runs per row. All ranges include every trial. The client verifies each sequence and total and checks four idle expirations across 4,096 connections.','',
  (shards ? 'Each server shares one logical CPU with its sender. CPU totals sum the four processes. Launch policy is '+policy+'. ' : '')+description,'',
  '## Saturation','',
  '| Configuration | k updates/s | Range | p99 µs | Server µs/update | Server user µs/update | Server kernel µs/update | Client µs/update | Server RSS MiB | Polls/update | Server voluntary switches/1k | Client involuntary switches/1k | Steal % |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const paced = ['','## Fixed arrival schedule','',
  '| Configuration | Target k/s | Verified in 4 s, k/s | Range | Undispatched at 4 s | Unverified at 4 s | Drain ms | Send p99 µs | Dispatch lag p99 ms | Scheduled p99 ms | Scheduled ≥500 µs | Server µs/update | Client µs/update | Steal % |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const row = fields=>'| '+fields.join(' | ')+' |'
function summarize(label,filter,rate=0) {
  const group=rows.filter(t=>t.rate===rate && filter(t))
  assert.deepEqual(group.map(t=>t.run).sort((a,b)=>a-b),Array.from({length:rounds},(_,i)=>i+1),label)
  function stat(key,digits=2,range=false) {
    const a=group.map(t=>typeof key==='function' ? key(t) : t[key]).sort((a,b)=>a-b)
    if (key==='vm_steal_pct' && a.includes(null)) return '—'
    assert.ok(a.every(Number.isFinite),String(key))
    return range ? a[0].toFixed(digits)+'–'+a.at(-1).toFixed(digits) :
      ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(digits)
  }
  const goodput = rate ? t=>t.verified_by_end/4000 : t=>t.updates_s/1000
  const rates=[stat(goodput,1),stat(goodput,1,true)]
  const steal=stat('vm_steal_pct',1)
  if (rate) paced.push(row([label,rate/1000,...rates,stat(t=>t.updates-t.dispatch_by_end,0),
    stat(t=>t.updates-t.verified_by_end,0),stat(t=>Math.max(0,t.seconds-4)*1000),stat('p99_us',0),
    stat(t=>t.dispatch_p99_us/1000,3),stat(t=>t.scheduled_p99_us/1000,3),
    stat(t=>100*t.scheduled_miss_500us/t.updates)+'%',stat('cpu_us_update'),stat('client_us_update'),steal]))
  else out.push(row([label,...rates,stat('p99_us',0),stat('cpu_us_update'),
    stat(t=>1e6*t.server_user_s/t.updates),stat(t=>1e6*(t.cpu_s-t.server_user_s)/t.updates),stat('client_us_update'),stat('rss_after_MiB'),
    shards ? '—' : stat(t=>t.polls/t.updates),stat(t=>1000*t.server_voluntary/t.updates,0),stat(t=>1000*t.client_involuntary/t.updates,2),steal]))
}
if (study==='optimized') {
  for (const profile of ['aot-speed','tokio','cpp'])
    for (const rate of [0,300000]) summarize(profile,t=>t.profile===profile,rate)
} else if (study==='codegen') {
  for (const profile of ['aot','aot-speed']) summarize(profile,t=>t.profile===profile)
} else if (study==='timers') {
  for (const window of [8,16])
    for (const peer of ['match-aot','match-aot-wheel'])
      summarize(peer+' × '+window,t=>t.engine===peer && t.window===window)
} else if (shards) {
  for (const peer of ['match-aot','match-tokio','match-cpp'])
    for (const rate of [0,330000]) summarize(peer,t=>t.engine===peer,rate)
} else {
  for (const n of [0,4,16]) summarize('Split, '+n+' probes',t=>t.layout==='split' && t.ordering==='shuffle' && t.idle_probes===n)
  for (const order of ['shuffle','paired'])
    for (const rate of order==='shuffle' ? [0] : [0,300000,330000])
      summarize('Shared, '+order,t=>t.layout==='shared' && t.ordering===order && t.idle_probes===0,rate)
}
if (rows.some(t=>t.rate>0)) out.push(...paced,'','Unverified includes undispatched updates and outstanding replies. Send p99 starts before encoding and ends after verification. Scheduled p99 starts at the intended send time. Drain and CPU include any catch-up.')
out.push('',shards ? 'Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.' :
  'Server RSS is the process snapshot at the end of each trial.','',
  'Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.','')
writeFileSync(join(root,'summary.md'),out.join('\n'))
