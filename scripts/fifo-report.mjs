// Validate all trials before reporting. Timed comparisons never use the trace build.
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const dir=process.argv[2] ?? 'artifacts/fifo'
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const check=(condition,message)=>{ if (!condition) throw Error('Invalid FIFO experiment, '+message) }
function csv(name){
  const [head,...lines]=read(name+'.csv').split('\n')
  const keys=head.split(',')
  return lines.map(line=>{
    const v=line.split(',')
    check(v.length===keys.length,'field count')
    return Object.fromEntries(keys.map((k,i)=>[k,v[i]===''?null:Number.isFinite(+v[i])?+v[i]:v[i]]))
  })
}
const manifest=read('manifest.txt')
const spec=/^revision=[0-9a-f]{40} study=(six|client) client=(\d+),(\d+) server=(\d+),(\d+) rounds=3 warm=2 seconds=4 policy=SCHED_OTHER$/m.exec(manifest)
check(spec && new Set(spec.slice(2).map(Number)).size===4 && manifest.includes('artifacts/waits/bin/Rill.Benchmarks/'),'configuration')
const names={rill:'Rill',cpp:'C++ epoll',tokio:'Tokio',libuv:'libuv',netty:'Netty',kestrel:'Kestrel'}
const peers=spec[1]==='six'?Object.keys(names):['rill']
const pressure=csv('pressure'), phases=csv('phases'), gaps=csv('gaps')
const modes=['short','wide','elastic']
const categories=['Pace','Send','Verify','Other']
const select=(rows,id,run)=>rows.filter(t=>t.scenario===id && (!run || t.run===run))
const sum=(a,k)=>a.reduce((s,t)=>s+t[k],0)
const med=(a,f,digits=0)=>a.map(f).sort((x,y)=>x-y)[1].toFixed(digits)
const near=(a,b)=>Math.abs(a-b)<.001
check(pressure.length===3*(4*peers.length+6) && phases.length===108 && gaps.length===72,'missing rows')
for(const t of [...phases,...gaps]){
  for(const [key,value] of Object.entries(t)){
    if(key!=='scenario' && key!=='phase')
      check(Number.isSafeInteger(value) && value>=0,'invalid counter '+key)
  }
}

function trials(id,peer='rill'){
  const a=select(pressure,id).filter(t=>t.profile===peer)
  const engine=peer==='rill'?'match-aot-speed-wheel':'match-'+peer
  const sat=id==='saturation', elastic=id.endsWith('elastic')
  const rate=sat?0:id.startsWith('reserve-')?360000:300000
  check(a.length===3 && a.every((t,i)=>t.run===i+1),id+' '+peer+' rounds')
  for(const t of a){
    check(t.allocated_B===null && t.gen0===null && t.turns===null,'unexpected instrumentation')
    check(t.engine===engine && t.workers===2 && t.senders===2 && t.clients===4096 && t.expired===4 &&
      t.idle_ms===3000 && t.masks==='buffer' && t.ordering==='shuffle' && t.completions==='fifo' &&
      t.read_probes===0 && t.rate===rate && t.window===(sat || id.endsWith('short')?16:64) &&
      t.refill===(sat?1:8) && t.pacing===(sat?'unpaced':elastic?'pooled-elastic':'pooled-batch'),'settings')
    check(t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates && t.seconds>=3.999 &&
      t.p99_us>0 && t.p999_us>=t.p99_us && t.client_cores>0 && t.cpu_s>=t.server_user_s &&
      t.server_user_s>0 && near(t.seconds*t.updates_s,t.updates) && near(t.cpu_s,t.seconds*t.server_cores) &&
      near(t.cpu_us_update*t.updates/1e6,t.cpu_s) && near(t.client_us_update*t.updates/1e6,t.seconds*t.client_cores),'progress or CPU')
    if(sat){
      check(t.verified_by_end===null && t.scheduled_p99_us===null,'saturation')
      continue
    }
    check([t.dispatch_by_end,t.verified_by_end,t.dispatch_miss_500us,t.scheduled_miss_500us,
      t.early_reads,t.early_empty,t.fallbacks].every(Number.isSafeInteger),'paced counters')
    check(t.updates===rate*4 && t.dispatch_by_end<=t.updates && t.verified_by_end>0 &&
      t.dispatch_by_end>=t.verified_by_end && t.dispatch_by_end-t.verified_by_end<=2*t.window &&
      t.scheduled_p99_us>=Math.max(t.p99_us,t.dispatch_p99_us) && t.dispatch_miss_500us>=0 &&
      t.dispatch_miss_500us<=t.scheduled_miss_500us && t.scheduled_miss_500us<=t.updates &&
      t.late_dispatch_s+1e-9>=t.dispatch_miss_500us*.0005 &&
      t.late_dispatch_s+t.late_after_dispatch_s+1e-9>=t.scheduled_miss_500us*.0005,'arrival accounting')
    if(elastic) check(t.early_reads>0 && t.early_reads<=t.updates && t.fallbacks>=0 &&
      t.fallbacks<=t.early_empty && t.early_empty<=t.updates,'elastic probes')
    else check(t.early_reads===0 && t.early_empty===0 && t.fallbacks===0,'unexpected probe')
    if(!id.startsWith('trace-')) continue
    const p=select(phases,id,t.run), g=select(gaps,id,t.run)
    check(p.length===12 && g.length===8 && sum(p,'late')===t.dispatch_miss_500us,'trace reconciliation')
    for(const lane of [0,1]){
      const laneRows=p.filter(b=>b.lane===lane)
      check(sum(laneRows,'ticks')>0 && sum(laneRows,'ticks')<=t.seconds*1e9+1e6,'sender lifetime')
      for(const phase of ['Start',...categories,'Accumulated']){
        const matches=laneRows.filter(b=>b.phase===phase)
        const s=matches[0]
        check(matches.length===1 && s.frequency===1e9 && s.gaps*500000<=s.gap_ticks && s.gap_ticks<=s.ticks &&
          s.longest<=s.late && s.onsets<=s.late && s.onsets>=0 && (s.late===0)===(s.onsets===0),'phase')
        if(!categories.includes(phase)) continue
        const records=g.filter(b=>b.lane===lane && b.phase===phase)
        const r=records[0]
        check(records.length===1 && r.gaps===s.gaps && r.ns===s.gap_ticks && r.bracket_ns>=r.ns &&
          r.cpu_ns>=0 && r.runnable_ns>=0 && r.with_voluntary<=Math.min(r.gaps,r.voluntary) &&
          r.with_involuntary<=Math.min(r.gaps,r.involuntary),'gap counters')
      }
    }
  }
  return a
}

const out=['# How the WebSocket client handles a slow reply','',
  'Three fresh processes per row with two seconds of warm-up and four seconds of measurement. Two pinned senders and two server workers use disjoint CPU sets. Every trial verifies state and four idle expirations among 4,096 sockets. Reported rates and percentiles are medians.','',
  '## Saturation, uninstrumented','']
const row=(...cells)=>out.push('| '+cells.join(' | ')+' |')
function header(...cols){ row(...cols);row('---',...cols.slice(1).map(()=> '---:')) }
header('Server','Verified k/s','Client cores','Server cores','Server µs/update','Send p99 µs','Progress','Passes')
for(const peer of peers){
  const a=trials('saturation',peer)
  row(names[peer],med(a,t=>t.updates_s/1e3,2),med(a,t=>t.client_cores,2),med(a,t=>t.server_cores,2),
    med(a,t=>t.cpu_us_update,2),med(a,t=>t.p99_us),med(a,t=>t.least*100/t.most,1)+'%',
    a.filter(t=>t.updates_s>300000 && t.cpu_us_update<4.5 && t.p99_us<500).length+'/3')
}
out.push('','A pass requires over 300K updates/s with less than 4.5 µs server CPU per update and under 500 µs p99 from dispatch to verification together. Progress divides the least active session’s update count by the busiest one’s.','',
  '## Paced arrivals, uninstrumented','',
  'Short keeps 16 slots, wide keeps 64 and elastic starts with 16 and can grow to 64. Each sender claims groups of eight from a shared schedule. Verified k/s counts only responses checked before the cutoff. CPU and latency include catch-up and the final drain. Dispatch p99 measures delay before encoding. Send p99 covers encoding through verification. Scheduled p99 covers both. The last column counts trials with scheduled p99 below 500 µs.','')
function paced(ids,servers){
  header('Server','FIFO','Verified k/s','Client cores','Server µs/update','Progress','Dispatch p99 µs','Send p99 µs','Scheduled p99 µs','Range µs','Late at dispatch','Late at verification','Passes')
  for(const peer of servers) for(const id of ids){
    const a=trials(id,peer), vals=a.map(t=>t.scheduled_p99_us)
    row(names[peer],id,med(a,t=>t.verified_by_end/4000,3),med(a,t=>t.client_cores,2),med(a,t=>t.cpu_us_update,2),
      med(a,t=>t.least*100/t.most,1)+'%',med(a,t=>t.dispatch_p99_us),med(a,t=>t.p99_us),med(a,t=>t.scheduled_p99_us),
      Math.min(...vals)+'–'+Math.max(...vals),med(a,t=>t.dispatch_miss_500us*100/t.updates,3)+'%',
      med(a,t=>t.scheduled_miss_500us*100/t.updates,3)+'%',a.filter(t=>t.scheduled_p99_us<500).length+'/3')
  }
}
out.push('### 300K/s','')
paced(modes,peers)
out.push('','### 360K/s','')
paced(modes.map(m=>'reserve-'+m),['rill'])
out.push('','### Elastic FIFO at 300K/s','',
  'The client attempts one nonblocking read per head. A partial reply stays at the head. A forced drain makes room for the next group after a probe finds an incomplete reply at the cap. Counts below are medians per 1.2 million arrivals.','')
header('Server','Verified by probe','Incomplete probes','Forced drains')
for(const peer of peers){
  const a=trials('elastic',peer)
  row(names[peer],med(a,t=>t.early_reads),med(a,t=>t.early_empty),med(a,t=>t.fallbacks))
}
out.push('','## Diagnostic runs at 300K/s','',
  'The traced client samples Linux thread counters. These trials are separate from the comparisons above.','')
paced(modes.map(m=>'trace-'+m),['rill'])
out.push('','### Where did a run of late sends start?','',
  'Totals across all three diagnostic trials and both senders. The phase with the longest gap of at least 500 µs since the preceding dispatch labels each run of late sends. Accumulated covers runs without a single gap that long. Longest counts consecutive missed dispatch deadlines on one sender.','')
header('FIFO','Phase','Runs','Late sends','Longest')
for(const mode of modes) for(const phase of ['Start',...categories,'Accumulated']){
  const a=select(phases,'trace-'+mode).filter(t=>t.phase===phase)
  row(mode,phase,sum(a,'onsets'),sum(a,'late'),Math.max(...a.map(t=>t.longest)))
}
out.push('','### Thread counters around long intervals','',
  'Totals across both senders and three trials. Each gap is a phase lasting at least 500 µs. Counter samples also include adjacent work and the cost of taking samples. CPU and runnable time can overlap in accounting and do not partition the interval exactly. The final two columns count brackets with at least one switch of that kind. The categories can overlap.','')
header('FIFO','Phase','Gaps','Gap ms','Bracket ms','Thread CPU ms','Runnable ms','Voluntary','Involuntary')
for(const mode of modes) for(const phase of categories){
  const a=select(gaps,'trace-'+mode).filter(t=>t.phase===phase)
  row(mode,phase,sum(a,'gaps'),...['ns','bracket_ns','cpu_ns','runnable_ns'].map(k=>(sum(a,k)/1e6).toFixed(2)),
    sum(a,'with_voluntary'),sum(a,'with_involuntary'))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
