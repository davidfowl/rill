// Validate the complete matrix before computing any medians.
import assert from 'node:assert/strict'
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'

const root = process.argv[2] ?? 'artifacts/idle'
const read = file => readFileSync(join(root,file),'utf8').trim().split('\n')
const manifest = read('manifest.txt')
const first = manifest[0]
const policy = manifest.find(line=>line.startsWith('policy='))?.slice(7) ?? 'inherited'
const study = / (timers|codegen|optimized|single|slots|arrivals|storage|lean|dispatch|dispatch-paced)=1 /.exec(first)?.[1]
  ?? (first.includes(' cpus=') ? 'shards' : 'idle')
const arrivals = study==='arrivals'
const lean = study==='lean'
const dispatchPaced = study==='dispatch-paced'
const single = dispatchPaced || lean || arrivals || study==='single'
const slots = study==='slots'
const dispatch = study==='dispatch' || dispatchPaced
const configurations=dispatchPaced ? ['default','finish','tokio','cpp'] : ['default','home','finish','both','tokio','cpp']
const storage = study==='storage'
const shards = ['shards','timers','codegen','optimized'].includes(study)
const hosts = ['aot-speed-base','aot-speed','aot-speed-reuse']
const [title,description,groups,window] = {
  idle: ['Worker wakeups and CPU placement',
    'The split layout has two senders and two workers on disjoint CPUs, 32 slots per sender. The shared layout pins four workers and four senders to the same four CPUs, eight slots per sender. Probes are extra zero-timeout polls allowed after work.',7,8],
  shards: ['Four independent single-worker WebSocket servers','Each sender has eight outstanding slots.',6,8],
  timers: ['Timer index and sender window','Window sizes are per sender. Both timer indexes use the same Native AOT binary.',4,null],
  codegen: ['Native AOT code generation','Each sender has sixteen slots. Both builds use the hierarchical wheel.',2,16],
  storage: ['Native AOT startup and reply ownership',
    'One listener, four worker and sender pairs, 16 outstanding slots per sender. All builds use speed optimization and wheel timers. The original startup is aot-speed-base. The other two use a lighter startup callback. Only aot-speed-reuse shares drained reply arrays. Launch policy is '+policy+'.',3,16],
  arrivals: ['Fixed and pooled WebSocket arrival schedules',
    'One listener, four worker and sender pairs, 16 outstanding slots per sender, one shared parser. Each sender cycles through its own sockets. Fixed assigns every fourth arrival to the same sender. Pooled assigns each arrival to the next available sender. Launch policy is '+policy+'.',6,16],
  'dispatch-paced': ['WebSocket polling at 300K scheduled arrivals per second',
    'Four pinned sender and worker pairs, one listener and the same compiled protocol. Each sender keeps up to 16 outstanding requests. Both Rill rows use the same speed-optimized Native AOT build with wheel timers and reuse of drained replies. Finish allows one turn per event before checking epoll again, with a minimum of eight turns. Launch policy is '+policy+'.',4,16],
  dispatch: ['WebSocket event loop and connection placement',
    'Four pinned sender and worker pairs, 16 outstanding slots per sender. All servers use one listener and the same compiled protocol. The four Rill variants share one speed-optimized Native AOT executable with reply reuse and wheel timers. Home groups slots by worker. Finish gives the returned level-triggered batch a turn before polling again. Launch policy is '+policy+'.',6,16],
  slots: ['Connection slot placement',
    'Four worker and sender pairs share CPUs in one server process. Both settings use the same speed-optimized Native AOT binary, wheel timers and 16 outstanding slots per sender. Launch policy is '+policy+'.',2,16],
  lean: ['Optimized WebSocket comparison with reply reuse',
    'One listener and four pinned worker and sender pairs. All three runtimes execute the same compiled protocol. Rill uses speed-optimized Native AOT, a wheel and per-worker reuse of drained output buffers. Tokio and C++ keep a reply array per connection. Launch policy is '+policy+'.',6,16],
  single: ['Single-process WebSocket comparison',
    'Each server uses one listener and four pinned workers. Each worker shares a CPU with one sender. Rill uses speed-optimized Native AOT and the hierarchical wheel. All peers use the same compiled parser. Launch policy is '+policy+'.',6,16],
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
  if (storage) assert.ok(t.engine==='match-aot-speed-wheel' && hosts.includes(t.profile))
  if (dispatch) {
    assert.ok(configurations.includes(t.profile) && t.rate===(dispatchPaced ? 300000 : 0) && t.window===16)
    assert.equal(t.engine,['tokio','cpp'].includes(t.profile) ? 'match-'+t.profile : 'match-aot-speed-wheel')
  }
  if (slots) assert.ok(t.engine==='match-aot-wheel' && [0,1].includes(t.grouped))
  if (single) {
    if (!dispatchPaced) assert.equal(t.engine,t.profile===(lean ? 'aot-speed-reuse' : 'aot-speed') ? 'match-aot-speed-wheel' : 'match-'+t.profile)
    assert.ok(t.window===16 && !t.layout && t.ordering==='paired')
    if (t.rate) {
      const a=t.late_dispatch_s, b=t.late_after_dispatch_s
      assert.ok(Number.isFinite(a) && Number.isFinite(b) && a>=0 && b>=0)
      assert.ok(a+b+1e-9>=t.scheduled_miss_500us*0.0005 && a+1e-9>=t.dispatch_miss_500us*0.0005)
      assert.ok(a+b<=t.scheduled_miss_500us*t.seconds)
    } else assert.ok(t.late_dispatch_s===null && t.late_after_dispatch_s===null)
  }
  if (study==='optimized') assert.equal(t.engine,t.profile==='aot-speed' ? 'match-aot-wheel' : 'match-'+t.profile)
  assert.ok(Math.abs(1e6*t.cpu_s/t.updates-t.cpu_us_update)<0.001)
  if (study!=='idle') assert.ok(!t.layout && t.ordering==='paired')
  else assert.ok(t.engine==='match-rill' && t.polls>0 && t.turns>=t.updates)
  if (t.rate) {
    assert.ok((t.pacing==='fixed' || (arrivals && t.pacing==='pooled')) && t.updates===t.rate*4)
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
const delayed = ['','## Updates at or above 500 µs from scheduled arrival','',
  '| Configuration | Late updates | Already late at dispatch | Share already late | Mean before dispatch, µs | Mean after dispatch, µs | Share of elapsed time before dispatch |',
  '|---|---:|---:|---:|---:|---:|---:|']
const fairness = ['','## Per-session progress and CPU use','',
  '| Configuration | Fewest updates | Most updates | Fewest / most | Client cores | Server cores | Throttled ms |',
  '|---|---:|---:|---:|---:|---:|---:|']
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
  if (single && rate) {
    fairness.push(row([label,stat('least',0),stat('most',0),stat(t=>100*t.least/t.most)+'%',
      stat('client_cores'),stat('server_cores'),group.some(t=>t.throttled_ms===null) ? '—' : stat('throttled_ms')]))
    const ratio = (key,scale)=>stat(t=>t.scheduled_miss_500us ? scale*t[key]/t.scheduled_miss_500us : 0)
    delayed.push(row([label,stat('scheduled_miss_500us',0),stat('dispatch_miss_500us',0),
      ratio('dispatch_miss_500us',100)+'%',ratio('late_dispatch_s',1e6),ratio('late_after_dispatch_s',1e6),
      stat(t=>t.scheduled_miss_500us ? 100*t.late_dispatch_s/(t.late_dispatch_s+t.late_after_dispatch_s) : 0)+'%']))
  }
  if (rate) paced.push(row([label,rate/1000,...rates,stat(t=>t.updates-t.dispatch_by_end,0),
    stat(t=>t.updates-t.verified_by_end,0),stat(t=>Math.max(0,t.seconds-4)*1000),stat('p99_us',0),
    stat(t=>t.dispatch_p99_us/1000,3),stat(t=>t.scheduled_p99_us/1000,3)+
      (single ? ' ('+stat(t=>t.scheduled_p99_us/1000,3,true)+')' : ''),
    stat(t=>100*t.scheduled_miss_500us/t.updates)+'%',stat('cpu_us_update'),stat('client_us_update'),steal]))
  else out.push(row([label,...rates,stat('p99_us',0),stat('cpu_us_update'),
    stat(t=>1e6*t.server_user_s/t.updates),stat(t=>1e6*(t.cpu_s-t.server_user_s)/t.updates),stat('client_us_update'),stat('rss_after_MiB'),
    (study!=='idle') ? '—' : stat(t=>t.polls/t.updates),stat(t=>1000*t.server_voluntary/t.updates,0),stat(t=>1000*t.client_involuntary/t.updates,2),steal]))
}
if (arrivals) {
  out.splice(out.indexOf('## Saturation')-1)
  for (const profile of ['aot-speed','tokio','cpp'])
    for (const pacing of ['fixed','pooled'])
      summarize(profile+' '+pacing,t=>t.profile===profile && t.pacing===pacing,300000)
} else if (storage) {
  const [head,...lines]=read('idle.csv')
  const keys=head.split(',')
  const idle=lines.map(line=>{
    const values=line.split(',')
    assert.equal(values.length,keys.length)
    const t=Object.fromEntries(keys.map((key,i)=>[key,i ? Number(values[i]) : values[i]]))
    assert.ok(hosts.includes(t.runtime) && t.workers===4 && t.idle_ms===300000)
    assert.ok(t.rss_KiB>=t.pss_KiB && t.pss_KiB>0 && t.private_KiB>0)
    return t
  })
  assert.equal(idle.length,9*rounds)
  for (const profile of hosts) summarize(profile,t=>t.profile===profile)
  out.push('','## Idle sessions with five-minute deadlines','',
    '| Build | RSS at 1, MiB | At 1,024 | At 4,096 | Range at 4,096 | Below 7 MiB |',
    '|---|---:|---:|---:|---:|---:|')
  for (const host of hosts) {
    const rss = [1,1024,4096].map(count=>{
      const group=idle.filter(t=>t.runtime===host && t.connections===count)
      assert.deepEqual(group.map(t=>t.run).sort((a,b)=>a-b),Array.from({length:rounds},(_,i)=>i+1))
      return group.map(t=>t.rss_KiB/1024).sort((a,b)=>a-b)
    })
    const last=rss.at(-1)
    out.push(row([host,...rss.map(a=>((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(2)),
      last[0].toFixed(2)+'–'+last.at(-1).toFixed(2),last.filter(mb=>mb<7).length+'/'+rounds]))
  }
  out.push('','Each idle sweep uses another fresh server. Linux smaps measures all resident pages after 500 ms at each connection count. Every client verifies an update before measurement and a second one before close.')
} else if (dispatch) {
  const [head,...data]=read('lifetime.csv')
  assert.equal(head,'profile,run,finish,turns,polls,events,repeats')
  const measured=configurations.slice(0,-2)
  assert.equal(data.length,measured.length*rounds)
  const counters=new Map()
  for (const line of data) {
    const [name,run,finish,turns,polls,events,repeats]=line.split(',')
    assert.ok(measured.includes(name))
    assert.equal(+finish,Number(['finish','both'].includes(name)))
    assert.ok([turns,polls,events,repeats].every(n=>Number.isSafeInteger(+n) && +n>=0))
    assert.ok(+turns>0 && +polls>0 && +events>0 && +events>=+repeats)
    counters.set(name+'-'+run,{turns:+turns,polls:+polls,events:+events,repeats:+repeats})
  }
  assert.equal(counters.size,measured.length*rounds)
  if (dispatchPaced) out.splice(out.indexOf('## Saturation')-1)
  for (const name of configurations) summarize(name,t=>t.profile===name,dispatchPaced ? 300000 : 0)
  out.push('','## Rill readiness counters over the whole process lifetime','',
    'The counters include admission, warm-up, verification and shutdown. Timed results exclude those phases. Repeats count readiness notifications that found the connection already queued.','',
    '| Configuration | Turns | Polls per 1,000 turns | Events per poll | Repeats | Repeats / events |',
    '|---|---:|---:|---:|---:|---:|')
  for (const name of measured) {
    const group=rows.filter(t=>t.profile===name).map(t=>{
      const c=counters.get(name+'-'+t.run)
      assert.ok(c && c.turns>=t.updates)
      return c
    })
    const median=(get,digits=2)=>{
      const a=group.map(get).sort((x,y)=>x-y)
      return ((a[Math.floor((rounds-1)/2)]+a[Math.floor(rounds/2)])/2).toFixed(digits)
    }
    out.push(row([name,median(t=>t.turns,0),median(t=>1000*t.polls/t.turns),median(t=>t.events/t.polls),
      median(t=>t.repeats,0),median(t=>100*t.repeats/t.events,4)+'%']))
  }
} else if (slots) {
  summarize('Admission order', t=>t.grouped===0)
  summarize('Grouped by home worker', t=>t.grouped===1)
} else if (study==='optimized' || single) {
  for (const profile of [lean ? 'aot-speed-reuse' : 'aot-speed','tokio','cpp'])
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
if (single) out.push('','Parentheses give the full run range for scheduled p99.',...delayed,'',
  'Both intervals refer to the same late updates. Percentages and per-update means are calculated per trial before taking medians. A trial without misses contributes zero. Time before dispatch includes waiting for earlier responses, scheduling delays and client work. Time after dispatch includes encoding, both TCP paths, server work and client verification.')
if (single) out.push(...fairness,'',
  'The ratio compares the least and most active sessions within each paced run. CPU throttling is cgroup-wide and includes other processes in the same group.')
if (arrivals) out.push('','Steal is the guest-wide fraction from Linux CPU accounting.','')
else out.push('',shards ? 'Server RSS sums all four processes at the end of each trial. Shared mappings count separately for each process.' :
  'Server RSS is the process snapshot at the end of each trial.','',
  'Switch counts are per thousand verified updates. Steal is the guest-wide fraction from Linux CPU accounting.','')
writeFileSync(join(root,'summary.md'),out.join('\n'))
