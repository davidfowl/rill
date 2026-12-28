// Join only counters with the same run, arrival policy and server binary.
import {existsSync,readFileSync,writeFileSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]??'artifacts/paired-poll'
const read=name=>readFileSync(join(dir,name),'utf8').trim()
function csv(name) {
  const [header,...lines]=read(name).split('\n')
  const fields=header.split(',')
  assert.equal(new Set(fields).size,fields.length)
  return lines.map(line=>{
    const cells=line.split(',')
    assert.equal(cells.length,fields.length,line)
    return Object.fromEntries(fields.map((key,i)=>[key,cells[i] && Number.isFinite(+cells[i]) ? +cells[i] : cells[i]]))
  })
}

const [,a,b,c,d]=read('manifest.txt').match(/^revision=[a-f0-9]{40} client=(\d+),(\d+) server=(\d+),(\d+) policy=other workers=2 rounds=3 warm=2 seconds=4$/m)??[]
assert.equal(new Set([a,b,c,d].map(Number)).size,4)
const trials=csv('pressure.csv'), probes=csv('poll.csv')
const study=['level','edge','short','pair-level','pair-edge','pair-short']
const profiles=['stock','tokio','cpp',...study]
assert.equal(trials.length,6*profiles.length)
assert.equal(probes.length,6*study.length)

const lines=['# Stateful WebSocket updates with two workers','',
  'Three fresh processes per row. Each value is the median after normalizing each trial. Stock is the normal Native AOT speed binary. The last six profiles use a separate diagnostic build with poll and GC counters. Both use server GC, the wheel and full ready batches.','',
  'Saturation refills one slot at a time. The 315K/s schedule refills groups of 16 and counts replies verified by four seconds. CPU cost includes draining every dispatched request. The first p99 starts at dispatch. The schedule p99 includes late dispatch. Passes count individual scheduled runs over 300K verified/s with server CPU under 4.5 µs/update and schedule p99 under 500 µs.','',
  '| Offer | Profile | k/s | Range | Server cores | CPU µs | System µs | Client cores | Client µs | p99 µs | Schedule p99 ms | Passes |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const stats=['','## Work per 1,000 verified updates','',
  'Wait counts entries to the native poller. Worker polls include inbox-only visits and monitor waits. Events are delivered after merging. Forwarded includes merged notifications. Blocks count would-block I/O returns.','',
  '| Offer | Profile | Wait | Worker polls | Events | Blocks | Forwarded | Merged | Monitor waits |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|']
const usage=['','## Memory, fairness and context switches','',
  'RSS is sampled after active traffic. Fairness is the least active session’s count divided by the most active one’s, excluding four idle sessions. Switches are voluntary per 1,000 verified updates.','',
  '| Offer | Profile | RSS MiB | Fairness % | Server switches | Client switches |',
  '|---|---|---:|---:|---:|---:|']
const row=cells=>'| '+cells.join(' | ')+' |'
for (const rate of [0,315000]) for (const profile of profiles) {
  const group=trials.filter(t=>t.profile===profile && t.rate===rate)
  assert.deepEqual(group.map(t=>t.run),[1,2,3])
  const counters=probes.filter(t=>t.profile===profile && t.rate===rate)
  assert.deepEqual(counters.map(t=>t.run),study.includes(profile)?[1,2,3]:[])
  let passes=0
  for (const t of group) {
    assert.equal(t.engine,['cpp','tokio'].includes(profile)?'match-'+profile:'match-aot-speed-wheel')
    assert.deepEqual([t.clients,t.expired,t.idle_ms,t.ordering,t.masks,t.completions,t.workers,t.senders,t.window,t.refill,t.pacing],
      [4096,4,3000,'shuffle','buffer','fifo',2,2,16,rate?16:1,rate?'pooled-batch':'unpaced'])
    assert(t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates && t.seconds>=4)
    assert(t.p99_us>0 && t.p999_us>=t.p99_us && t.rss_after_MiB>0)
    if (rate) {
      assert.equal(t.updates,rate*4)
      assert(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates)
      assert(t.dispatch_by_end-t.verified_by_end<=32)
      assert(t.scheduled_p99_us>=t.p99_us && t.scheduled_p99_us>=t.dispatch_p99_us)
      t.scheduled=t.scheduled_p99_us/1000
      if (t.verified_by_end>4*300000 && t.cpu_us_update<4.5 && t.scheduled_p99_us<500) passes++
    }
    const scale=1e6/t.updates
    assert(Math.abs(t.cpu_us_update-t.cpu_s*scale)<1e-6 && Math.abs(t.server_cores*t.seconds-t.cpu_s)<1e-6)
    assert(Math.abs(t.client_us_update-t.client_cores*t.seconds*scale)<1e-6)
    assert(Math.abs(t.updates/t.seconds-t.updates_s)<1e-5)
    t.speed=rate?t.verified_by_end/4000:t.updates_s/1000
    t.system=t.cpu_us_update-t.server_user_s*scale
    assert(t.system>0 && t.system<t.cpu_us_update)
    t.fair=100*t.least/t.most
    t.serverSwitch=t.server_voluntary*scale/1000
    t.clientSwitch=t.client_voluntary*scale/1000
    if (!counters.length) continue
    const p=counters[t.run-1]
    for (const [key,v] of Object.entries(p)) if (key!=='profile') assert(Number.isSafeInteger(v)&&v>=0,key)
    assert.equal(p.read_B,22*t.updates)
    assert.equal(p.written_B,18*t.updates)
    assert(p.control_B>=4096 && p.turns>=t.updates && p.calls>0 && p.calls<=p.polls && p.merged<=p.forwarded)
    if (!profile.startsWith('pair-')) assert.deepEqual([p.calls,p.forwarded,p.merged,p.sleeps],[p.polls,0,0,0])
    for (const key of ['calls','polls','events','blocks','forwarded','merged','sleeps']) t[key]=p[key]*scale/1000
  }
  const values=k=>group.map(t=>t[k]).sort((x,y)=>x-y)
  const med=(k,places=2)=>{
    const list=values(k)
    assert(list.every(Number.isFinite),k)
    return list[1].toFixed(places)
  }
  const range=values('speed')
  const offer=rate?'315K/s':'Saturated'
  lines.push(row([offer,profile,med('speed'),range[0].toFixed(2)+'–'+range[2].toFixed(2),med('server_cores'),
    med('cpu_us_update'),med('system'),med('client_cores'),med('client_us_update'),med('p99_us',0),
    rate?med('scheduled',2):'—',rate?passes+'/3':'—']))
  usage.push(row([offer,profile,med('rss_after_MiB'),med('fair'),med('serverSwitch',1),med('clientSwitch',1)]))
  if (counters.length) stats.push(row([offer,profile,...['calls','polls','events','blocks','forwarded','merged','sleeps'].map(k=>med(k,1))]))
}
const sum=k=>probes.reduce((s,t)=>s+t[k],0)
const gc=['','## Diagnostic GC counters','',
  'Totals across '+probes.length+' measured windows and '+sum('written_B')/18+' replies. Each positive control recorded at least '+Math.min(...probes.map(t=>t.control_B))+' bytes outside its measured interval.','',
  '| Allocated bytes | Gen 0 | Gen 1 | Gen 2 | Pause ticks |',
  '|---:|---:|---:|---:|---:|',row(['allocated_B','gen0','gen1','gen2','pause_ticks'].map(sum)),'',
  '[Placement and binary hashes](manifest.txt) · [All trials](pressure.csv) · [Poll and allocation deltas](poll.csv)','']
const kernel=[]
if (['trace.csv','traced.csv','tracer.txt'].some(name=>existsSync(join(dir,name)))) {
  const tracer=read('tracer.txt')
  const hash=createHash('sha256').update(readFileSync(join(dir,'manifest.txt'))).digest('hex')
  assert(tracer.endsWith(hash+'  -'))
  assert(tracer.split('\n')[0].endsWith(' client='+a+','+b+' server='+c+','+d))
  const trace=csv('trace.csv'), traced=csv('traced.csv')
  assert.deepEqual(traced.map(t=>t.profile),profiles)
  assert.deepEqual([...new Set(trace.map(t=>t.profile))],profiles)
  kernel.push('## Server strace with continuous refills','',
    'Separate 1.5-second attachments. One per server. Only completed calls with decoded results count. Tracing affects coalescing, parking and throughput. Columns after the raw send count are calls per 1,000 completed 18-byte sends.','',
    '| Profile | Sends | 22 B receives | Empty receives | Epoll waits | Epoll ctl | Futex | Yield |',
    '|---|---:|---:|---:|---:|---:|---:|---:|')
  for (const t of traced) {
    assert.deepEqual([t.engine,t.rate,t.clients,t.expired,t.idle_ms,t.ordering,t.workers,t.senders,t.window,t.refill,t.pacing],
      [trials.find(o=>o.profile===t.profile).engine,0,4096,4,3000,'shuffle',2,2,16,1,'unpaced'])
    const slice=trace.filter(s=>s.profile===t.profile)
    assert(slice.every(s=>Number.isSafeInteger(s.count)&&s.count>0))
    const count=(call,result)=>slice.filter(s=>s.call===call&&(result===undefined||s.result===result)).reduce((n,s)=>n+s.count,0)
    const send=count('sendto',18), recv=count('recvfrom',22)
    const waits=count('epoll_wait')+count('epoll_pwait')+count('epoll_pwait2')
    assert(send>1000 && recv>1000 && waits>0)
    kernel.push(row([t.profile,send,...[recv,count('recvfrom','EAGAIN'),waits,count('epoll_ctl'),count('futex'),count('sched_yield')]
      .map(n=>(1000*n/send).toFixed(1))]))
  }
  kernel.push('','[Trace configuration](tracer.txt) · [Call counts](trace.csv) · [Diagnostic runs](traced.csv)','')
}
writeFileSync(join(dir,'summary.md'),[...lines,...stats,...usage,...gc,...kernel].join('\n'))
