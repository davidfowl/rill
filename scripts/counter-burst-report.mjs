import {existsSync,readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const row=cells=>'| '+cells.join(' | ')+' |'
function sdk(file) {
  const version=read(file).match(/^\d+\.\d+\.\d+$/m)?.[0]
  assert(version,'Missing .NET SDK')
  return version
}
if (existsSync(join(dir,'callback.csv'))) {
  const rows=csv('callback.csv')
  assert.equal(rows.length,36)
  const orders=new Map()
  for (let run=1;run<=12;run++) {
    const order=rows.filter(t=>t.run===run).map(t=>t.profile).join()
    orders.set(order,(orders.get(order)??0)+1)
  }
  assert.equal(orders.size,6)
  for (const count of orders.values()) assert.equal(count,2)
  const lines=['# Single-update callback cost with .NET SDK '+sdk('callbacks.txt'),'',
    'Native AOT. Twelve rounds on one CPU, with all six launch orders repeated twice. Each interval processes 512 passes through 4,096 connections. Includes reply verification, timer renewal and write completion. Excludes sockets. Candidate is the initial batching change and tuned is the revised decoder.','',
    '| Build | Median ns | Range | Thread allocations B |',
    '|---|---:|---:|---:|']
  for (const profile of ['baseline','candidate','tuned']) {
    const selected=rows.filter(t=>t.profile===profile)
    assert.deepEqual(selected.map(t=>t.run),Array.from({length:12},(_,i)=>i+1))
    for (const t of selected) {
      assert.deepEqual([t.sessions,t.passes,t.allocated_B],[4096,512,0])
      assert(t.ticks>0 && t.frequency>0 && Math.abs(t.ns_update-t.ticks*1e9/t.frequency/(4096*512))<1e-7)
    }
    const v=selected.map(t=>t.ns_update).sort((a,b)=>a-b)
    lines.push(row([profile,((v[5]+v[6])/2).toFixed(2),v[0].toFixed(2)+'–'+v[11].toFixed(2),0]))
  }
  lines.push('','[Inputs and binary hashes](callbacks.txt) · [All rounds](callback.csv)','')
  writeFileSync(join(dir,'callbacks.md'),lines.join('\n'))
  process.exit(0)
}
function csv(name) {
  const [header,...lines]=read(name).split('\n')
  const fields=header.split(',')
  return lines.map(line=>{
    const parts=line.split(',')
    assert.equal(parts.length,fields.length,line)
    return Object.fromEntries(fields.map((k,i)=>[k,parts[i]&&Number.isFinite(+parts[i])?+parts[i]:parts[i]]))
  })
}
const [,a,b,c,d]=read('manifest.txt').match(/^baseline=[0-9a-f]{40} candidate=[0-9a-f]{40} client=(\d+),(\d+) server=(\d+),(\d+) rounds=4$/m)??[]
assert.equal(new Set([a,b,c,d].map(Number)).size,4)
const burst=csv('burst.csv'), pressure=csv('pressure.csv')
const profiles=['baseline','candidate']
assert.equal(burst.length,24)
assert.equal(pressure.length,16)
const out=['# C# WebSocket counter over TCP with .NET SDK '+sdk('manifest.txt'),'',
  'Four alternating pairs per workload on the same Linux guest. Each side uses 4,096 upgraded sessions, two Native AOT workers, server GC and the hierarchical wheel. All updates use fresh masks. Each median averages the two middle observations.','',
  '## Buffered updates','',
  'One sender uses 16 sockets at a time and cycles through all sessions. Depth counts updates sent together on each socket. Latency starts before encoding that burst and ends after verifying its last reply. CPU costs are per update. RSS is sampled after active traffic.','',
  '| Depth | Build | k/s | Range | Server µs | Sender µs | Burst p99 µs | RSS MiB | Faster pairs |',
  '|---:|---|---:|---:|---:|---:|---:|---:|---:|']
const sum=(list,key)=>list.reduce((s,t)=>s+t[key],0)
function compare(rows,work,keys) {
  const groups=profiles.map(p=>rows.filter(t=>t.profile===p))
  for (const list of groups) assert.deepEqual(list.map(t=>t.run),[1,2,3,4])
  for (const [index,list] of groups.entries()) {
    const wins=list.filter((t,i)=>t.speed>groups[1-index][i].speed).length
    const cells=[work,profiles[index]]
    for (const key of ['speed',...keys]) {
      const values=list.map(t=>t[key]).sort((x,y)=>x-y)
      assert(values.every(Number.isFinite),key)
      cells.push(key==='delay' && work==='Continuous'?'—':((values[1]+values[2])/2).toFixed(key==='p99_us'?1:2))
      if (key==='speed') cells.push(values[0].toFixed(2)+'–'+values[3].toFixed(2))
    }
    out.push(row([...cells,wins+'/4']))
  }
}
for (const t of burst) {
  assert(t.seconds>=3 && t.updates>=4096*t.depth && t.updates%(16*t.depth)===0)
  assert(t.cpu_us>0 && t.client_us>0 && t.p99_us>=t.p50_us && t.p999_us>=t.p99_us && t.max_us>=t.p999_us)
  assert(Math.abs(t.updates/t.seconds-t.updates_s)<1e-5)
  for (const k of ['allocated_B','gen0','gen1','gen2','pause_ticks','rss_B','control_B'])
    assert(Number.isSafeInteger(t[k]) && t[k]>=0,k)
  assert(t.control_B>=4096 && t.rss_B>0)
  t.speed=t.updates_s/1000
  t.rss=t.rss_B/1048576
}
for (const depth of [1,4,7]) compare(burst.filter(t=>t.depth===depth),depth,['cpu_us','client_us','p99_us','rss'])
out.push('','## Server GC during burst trials','',
  'Totals from process-wide snapshots bracketing the measured intervals. No upgrades or connection shutdowns inside the intervals. The last column checks the smallest positive allocation control outside timing.','',
  '| Build | Updates | Allocated B | Gen 0 | Gen 1 | Gen 2 | Pause ticks | Control B |',
  '|---|---:|---:|---:|---:|---:|---:|---:|')
for (const profile of profiles) {
  const list=burst.filter(t=>t.profile===profile)
  out.push(row([profile,...['updates','allocated_B','gen0','gen1','gen2','pause_ticks'].map(k=>sum(list,k)),Math.min(...list.map(t=>t.control_B))]))
}
out.push('','## One outstanding update per active connection','',
  'Two senders. Four required idle expirations. Continuous runs refill one slot at a time. The 315K/s schedule refills groups of 16 different sockets. Scheduled throughput counts only replies verified by the four-second cutoff. CPU includes the tail. The schedule p99 includes waiting to send.','',
  '| Offer | Build | k/s | Range | Server µs | Sender µs | Reply p99 µs | Schedule p99 ms | Faster pairs |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|')
for (const t of pressure) {
  assert.deepEqual([t.engine,t.clients,t.workers,t.senders,t.idle_ms,t.expired,t.window,t.refill,t.ordering,t.masks,t.completions,t.pacing],
    ['aot',4096,2,2,3000,4,16,t.rate?16:1,'shuffle','buffer','fifo',t.rate?'pooled-batch':'unpaced'])
  assert(t.least>0 && t.seconds>=4 && t.cpu_us_update>0 && t.client_us_update>0)
  assert(Math.abs(t.cpu_us_update-t.cpu_s*1e6/t.updates)<1e-6)
  assert(Math.abs(t.updates/t.seconds-t.updates_s)<1e-5)
  t.speed=t.rate?t.verified_by_end/4000:t.updates_s/1000
  if (t.rate) {
    assert.equal(t.updates,4*t.rate)
    assert(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates)
    assert(t.scheduled_p99_us>=t.p99_us && t.scheduled_p99_us>=t.dispatch_p99_us)
  }
  t.delay=t.rate?t.scheduled_p99_us/1000:0
}
for (const rate of [0,315000]) compare(pressure.filter(t=>t.rate===rate),rate?'315K/s':'Continuous',
  ['cpu_us_update','client_us_update','p99_us','delay'])
if (existsSync(join(dir,'trace.csv'))||existsSync(join(dir,'traced.csv'))) {
  const trace=csv('trace.csv'), diagnostic=csv('traced.csv')
  assert.deepEqual(diagnostic.map(t=>[t.profile,t.run,t.depth]),profiles.map(p=>[p,0,7]))
  out.push('','## Separate strace windows at depth seven','',
    'One 1.5-second sample per server. Successful sendto calls only. The interval can split a burst. Tracing changes scheduling and these runs are excluded above.','',
    '| Build | Sends | 18 B sends | 126 B sends | Bytes sent | Sends per seven replies |',
    '|---|---:|---:|---:|---:|---:|')
  for (const profile of profiles) {
    const sends=trace.filter(t=>t.profile===profile && t.call==='sendto')
    const bytes=sends.reduce((s,t)=>s+t.count*t.bytes,0)
    assert(bytes>12600)
    out.push(row([profile,sum(sends,'count'),...([18,126].map(n=>sum(sends.filter(t=>t.bytes===n),'count'))),
      bytes,(126*sum(sends,'count')/bytes).toFixed(3)]))
  }
  out.push('','[System calls](trace.csv) · [Traced runs](traced.csv)')
}
out.push('','[Placement and hashes](manifest.txt) · [All burst runs](burst.csv) · [All one-credit runs](pressure.csv)','')
writeFileSync(join(dir,'summary.md'),out.join('\n'))
