// Refuse missing runs, mismatched schedules and incomplete attribution.
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/senders'
const read=file=>readFileSync(join(dir,file),'utf8').trim().split('\n')
function table(file) {
  const [header,...lines]=read(file+'.csv')
  const keys=header.split(',')
  return lines.map(line=>{
    const values=line.split(',')
    assert.equal(values.length,keys.length,file)
    return Object.fromEntries(keys.map((k,i)=>[k,!values[i] ? null : Number.isFinite(+values[i]) ? +values[i] : values[i]]))
  })
}
const manifest=read('manifest.txt')
const rounds=Number(/^rounds=(\d+) /.exec(manifest[0])[1])
const policy=manifest.find(s=>s.startsWith('policy=')).slice(7)
assert.ok(rounds>0)
const rows=table('pressure'), diagnostics=table('diagnostic'), trace=table('phases')
const rill='match-aot-speed-wheel'
const names={[rill]:'Rill','match-tokio':'Tokio','match-cpp':'C++'}
const modes=['fixed','full','batch','sleep','low-fixed','low-sleep']
const stages=['Start','Pace','Send','Verify','Other','Accumulated']
assert.equal(rows.length,10*rounds)
assert.equal(diagnostics.length,modes.length)
assert.equal(trace.length,modes.length*4*stages.length)
const sum=(a,k)=>a.reduce((s,r)=>s+r[k],0)
const med=a=>{
  const b=[...a].sort((x,y)=>x-y)
  return (b[Math.floor(b.length/2)]+b[Math.floor((b.length-1)/2)])/2
}
const output=['# WebSocket sender schedules','',
  'One listener, four worker and sender pairs under '+policy+'. Every server runs the same compiled WebSocket parser. Rill runs the speed-optimized Native AOT build with wheel deadlines and reuse of drained reply arrays. All 4,096 sockets start active. Four go silent and must expire.','',
  '## Ordinary client','',
  'Each entry is the median of '+rounds+' four-second runs. Rates count replies verified strictly inside the interval. Latency and CPU include all catch-up work. RSS is the process sample after the last timed reply.','',
  '| Case | Server | Offered k/s | Verified k/s | Send p99 µs | Scheduled p99 ms (range) | Late at dispatch | Late at verification | Client cores | Server cores | Client µs/update | Server µs/update | RSS MiB | Steal % |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const row=(...cells)=>output.push('| '+cells.join(' | ')+' |')
const pct=(n,d)=>(100*n/d).toFixed(2)+'%'
function check(t,seconds) {
  const fixed=t.case.endsWith('fixed')
  assert.equal(t.pacing,fixed || t.case==='full' ? 'fixed' : t.case.replace('low-',''))
  assert.equal(t.rate,t.case.startsWith('low-') ? 200000 : 300000)
  assert.equal(t.updates,t.rate*seconds)
  assert.ok(t.seconds>=seconds-.001 && Math.abs(t.updates_s*t.seconds-t.updates)<.01)
  assert.ok(t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.least>0 && t.most-t.least<=1)
  assert.ok(t.least*4092<=t.updates && t.most*4092>=t.updates)
  assert.ok(t.window===(fixed ? 16 : 12) && t.refill===(fixed ? 1 : 12))
  assert.ok(t.workers===4 && t.senders===4 && t.ordering==='paired' && t.completions==='fifo')
  assert.ok(t.read_probes===0 && t.masks==='buffer' && t.client_cores>0 && t.server_cores>0)
  assert.ok(t.p99_us>0 && t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
  assert.ok(t.verified_by_end>0 && t.dispatch_by_end>=t.verified_by_end && t.dispatch_by_end<=t.updates)
  assert.ok(t.dispatch_by_end-t.verified_by_end<=4*t.window)
  assert.ok(t.dispatch_miss_500us<=t.scheduled_miss_500us && t.scheduled_miss_500us<=t.updates)
  assert.ok(t.cpu_s>=t.server_user_s && t.rss_after_MiB>0 && t.client_user_s>0)
}
for (const mode of modes) {
  for (const engine of ['fixed','sleep'].includes(mode) ? Object.keys(names) : [rill]) {
    const a=rows.filter(t=>t.case===mode && t.engine===engine)
    assert.deepEqual(a.map(t=>t.run),Array.from({length:rounds},(_,i)=>i+1))
    for (const t of a) check(t,4)
    const value=(k,d=2,divisor=1)=>(med(a.map(t=>t[k]))/divisor).toFixed(d)
    const miss=k=>pct(med(a.map(t=>t[k])),a[0].updates)
    const p=a.map(t=>t.scheduled_p99_us/1000)
    row(mode,names[engine],a[0].rate/1000,value('verified_by_end',2,4000),value('p99_us',0),
      med(p).toFixed(3)+' ('+Math.min(...p).toFixed(3)+'–'+Math.max(...p).toFixed(3)+')',
      miss('dispatch_miss_500us'),miss('scheduled_miss_500us'),value('client_cores'),value('server_cores'),
      value('client_us_update'),value('cpu_us_update'),value('rss_after_MiB'),
      a.every(t=>t.vm_steal_pct!=null) ? value('vm_steal_pct') : '—')
  }
}

output.push('','## Diagnostic client','',
  'One separate eight-second Rill trial per case. A run starts when one sender goes from on time to at least 500 µs late at dispatch. It ends when that sender gets below 500 µs again. The longest interval before the first miss labels the whole run. Buildup means every interval was below the threshold. The labels include descheduling and do not identify a root cause.','',
  '| Case | Late starts | Runs | Longest run | First gap in send | In verify | In pacing | Startup or other | Buildup | Scheduled p99 ms |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
const passive=[]
for (const mode of modes) {
  const d=diagnostics.find(t=>t.case===mode)
  assert.ok(d && d.engine===rill && d.run===0)
  check(d,8)
  const events=trace.filter(t=>t.case===mode)
  assert.equal(sum(events,'late'),d.dispatch_miss_500us)
  for (let lane=0;lane<4;lane++) {
    const laneRows=events.filter(t=>t.lane===lane)
    assert.deepEqual(laneRows.map(t=>t.phase),stages)
    assert.ok(sum(laneRows,'late')<=d.updates/4)
    const elapsed=sum(laneRows,'ticks')/laneRows[0].frequency
    assert.ok(elapsed>=7.999 && elapsed<=d.seconds+.001)
    for (const e of laneRows) {
      assert.ok(e.frequency===laneRows[0].frequency && e.ticks>=e.long_ticks)
      assert.ok(e.max_ticks<=e.ticks && e.long_ticks>=e.long_count*e.frequency/2000)
      assert.ok(e.late>=e.longest_run && e.late<=e.longest_run*e.onsets && e.onsets<=e.late)
      if (e.phase!=='Accumulated') assert.ok(e.long_count>=e.onsets)
    }
  }
  const starts=(...where)=>sum(events.filter(e=>where.includes(e.phase)),'onsets')
  row(mode,d.dispatch_miss_500us,sum(events,'onsets'),Math.max(...events.map(e=>e.longest_run)),
    starts('Send'),starts('Verify'),starts('Pace'),starts('Start','Other'),starts('Accumulated'),
    (d.scheduled_p99_us/1000).toFixed(3))
  const threads=table(mode+'-threads')
  const tcp=Object.fromEntries(table(mode+'-tcp').map(t=>[t.counter,t.delta]))
  const times=pattern=>{
    const a=threads.filter(t=>pattern.test(t.thread))
    assert.equal(a.length,4)
    // Each of the four contributors has its own assigned CPU.
    const percent=k=>pct(sum(a,k),sum(a,'elapsed_ms'))
    return [percent('on_cpu_ms'),percent('run_queue_ms')]
  }
  assert.ok(tcp.RetransSegs>=0)
  passive.push([mode,...times(/^Generator [0-3]$/),...times(/^Rill [0-3]$/),tcp.RetransSegs,
    d.throttled_ms?.toFixed(1) ?? '—',d.vm_steal_pct?.toFixed(2) ?? '—'])
}
output.push('','### Linux scheduler samples','',
  'The middle six seconds of each diagnostic trial. Each percentage is summed thread time divided by four times the sample duration. Runnable time can overlap another thread’s CPU time. TCP retransmissions include the network namespace. Throttling and guest steal cover the full timed trial.','',
  '| Case | Client on CPU | Client runnable, waiting | Worker on CPU | Worker runnable, waiting | Retransmissions | Cgroup throttled ms | Guest steal % |',
  '|---|---:|---:|---:|---:|---:|---:|---:|')
for (const values of passive) row(...values)
writeFileSync(join(dir,'summary.md'),output.join('\n')+'\n')
