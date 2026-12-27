// Check the client clock against independently counted starts and replies.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
const dir=process.argv[2] ?? 'artifacts/rates'
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const check=(ok,why)=>{if(!ok) throw Error('Invalid rate sweep, '+why)}
const csv=name=>{
  const [head,...lines]=read(name+'.csv').split('\n')
  const k=head.split(',')
  return lines.map(l=>{
    const a=l.split(',')
    check(k.length===a.length,'row size')
    return Object.fromEntries(k.map((v,i)=>[v,a[i]===''?null:Number.isFinite(+a[i])?+a[i]:a[i]]))
  })
}
const [first,second]=read('manifest.txt').split('\n')
const spec=/^revision=[a-f0-9]{40} layout=(rates|rates-paired) cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4 policy=SCHED_(BATCH|OTHER)$/.exec(first)
check(spec && new Set(spec[2].split(',').map(Number)).size===4,'manifest')
const paired=spec[1]==='rates-paired',cpus=spec[2].split(',')
const workers=paired?4:2,window=paired?8:16,refill=paired?1:8
const client=paired?spec[2]:cpus.slice(0,2).join(','),server=paired?spec[2]:cpus.slice(2).join(',')
check(spec[3]===(paired?'BATCH':'OTHER') &&
  second==='client='+client+' server='+server+' workers='+workers+' senders='+workers+' window='+window+' refill='+refill,'placement')
const names={rill:'Rill',cpp:'C++ epoll',tokio:'Tokio',libuv:'libuv',netty:'Netty',kestrel:'Kestrel'}
const profiles=Object.keys(names).slice(0,paired?3:6)
const steps=['r120','r180','r240','r300','r360','cold','plain']
const rows=csv('pressure'), samples=csv('timeline')
check(rows.length===profiles.length*steps.length*3 && samples.length===profiles.length*6*3*workers*2,'trial count')
const near=(a,b)=>Math.abs(a-b)<.001
function group(profile,scenario){
  const a=rows.filter(t=>t.profile===profile && t.scenario===scenario)
  check(a.length===3 && a.every((t,i)=>t.run===i+1),profile+' '+scenario+' rounds')
  const rate=scenario.startsWith('r')?Number(scenario.slice(1))*1000:300000
  for(const t of a){
    check(t.engine===(profile==='rill'?'match-aot-speed-wheel':'match-'+profile) && t.rate===rate &&
      t.primed===(scenario==='cold'?0:rate/8) && t.clients===4096 && t.expired===4 && t.idle_ms===3000 &&
      t.workers===workers && t.senders===workers && t.window===window && t.refill===refill && t.masks==='buffer' &&
      t.ordering===(paired?'paired':'shuffle') && t.pacing===(paired?'fixed':'pooled-batch') &&
      t.completions==='fifo' && t.read_probes===0 && t.early_reads===0 && t.early_empty===0,'settings')
    check(t.updates===rate*4 && t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates &&
      (!paired || t.most-t.least<=1),'per-session progress')
    check(t.client_cores>0 && t.client_user_s>0 && t.server_user_s>0 && t.cpu_s>=t.server_user_s &&
      t.seconds>=3.999 && near(t.seconds*t.updates_s,t.updates) && near(t.cpu_s,t.seconds*t.server_cores) &&
      near(t.cpu_s,t.cpu_us_update*t.updates/1e6) && near(t.client_cores*t.seconds,t.client_us_update*t.updates/1e6),'CPU or clock')
    check([t.dispatch_by_end,t.verified_by_end,t.dispatch_miss_500us,t.scheduled_miss_500us].every(Number.isSafeInteger)
      && t.verified_by_end>0 && t.dispatch_by_end>=t.verified_by_end && t.dispatch_by_end<=t.updates &&
      t.dispatch_by_end-t.verified_by_end<=32 && t.scheduled_miss_500us<=t.updates &&
      t.scheduled_miss_500us>=t.dispatch_miss_500us && t.dispatch_miss_500us>=0 &&
      t.p99_us>0 && t.p999_us>=t.p99_us && t.dispatch_p99_us>=0 &&
      t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us) &&
      t.late_dispatch_s+1e-9>=t.dispatch_miss_500us*.0005 &&
      t.late_dispatch_s+t.late_after_dispatch_s+1e-9>=t.scheduled_miss_500us*.0005,'arrival accounting')
    const lanes=samples.filter(s=>s.run===t.run && s.profile===profile && s.scenario===scenario)
    if(scenario==='plain'){check(lanes.length===0,'unexpected timeline');continue}
    check(lanes.length===2*workers,'missing lane')
    const sent=Array(16).fill(0), verified=Array(16).fill(0)
    t.first=0
    for(let lane=0;lane<workers;lane++){
      const find=kind=>lanes.find(s=>s.lane===lane && s.kind===kind)
      const x=find('sent'),y=find('verified')
      check(x && y && Number.isSafeInteger(x.first_lag_ns) && x.first_lag_ns>=0 &&
        x.first_lag_ns===y.first_lag_ns,'lane identity')
      t.first=Math.max(t.first,x.first_lag_ns/1000)
      let lastX=0,lastY=0
      for(let i=0;i<16;i++){
        const key='ms'+((i+1)*250),u=x[key],v=y[key]
        check(Number.isSafeInteger(u) && Number.isSafeInteger(v) && u>=lastX && v>=lastY &&
          u>=v && u-v<=window,'lane progress or window')
        sent[i]+=u
        verified[i]+=v
        lastX=u
        lastY=v
      }
    }
    check(sent[15]===t.dispatch_by_end && verified[15]===t.verified_by_end,'cutoff')
    const waiting=sent.map((x,i)=>rate*(i+1)/4-x)
    check(waiting.every(n=>n>=0),'early arrival')
    t.peak=Math.max(...waiting)
    t.stalled=waiting.filter(n=>n>=rate/2000).length
    t.waiting=waiting[15]
    t.inflight=sent[15]-verified[15]
  }
  return a
}
const median=(rows,f,d=0)=>rows.map(f).sort((x,y)=>x-y)[1].toFixed(d)
const out=['# Delivery under a scheduled WebSocket load','',
  paired?'Four workers and four senders share four CPUs with SCHED_BATCH. A sender visits the sockets of its paired worker. Each has eight FIFO slots with single refills and fixed arrival ordinals.':
  'Two pinned senders and two server workers use disjoint CPU pairs with SCHED_OTHER. Each sender has 16 FIFO slots and claims groups of eight arrivals after the initial fill. Sockets are globally shuffled.','',
  'Each number is the median of three fresh processes, except pass counts. Warm-up takes two nominal seconds with the last 125 ms paced. Measurements cover four seconds plus the drain. Verified k/s counts replies checked by four seconds. Four of 4,096 sessions must expire. Progress compares the least and most active sessions.','',
  '## Rate sweep','',
  'Dispatch p99 measures the delay before encoding. Send p99 includes encoding through verification. Scheduled p99 includes both. Passes count trials with scheduled p99 below 500 µs.','']
const row=(...cells)=>out.push('| '+cells.join(' | ')+' |')
function header(...cells){row(...cells);row('---',...cells.slice(1).map(()=>'---:'))}
header('Server','Offer k/s','Verified k/s','Client cores','Server cores','Server µs/update','Progress','Dispatch p99 µs','Send p99 µs','Scheduled p99 µs','Late by 500 µs','Passes')
const all=new Map()
for(const id of profiles) for(const step of steps){
  const a=group(id,step)
  all.set(id+step,a)
  if(!step.startsWith('r')) continue
  row(names[id],a[0].rate/1000,median(a,t=>t.verified_by_end/4000,3),median(a,t=>t.client_cores,2),
    median(a,t=>t.server_cores,2),median(a,t=>t.cpu_us_update,2),median(a,t=>100*t.least/t.most,1)+'%',
    median(a,t=>t.dispatch_p99_us),median(a,t=>t.p99_us),median(a,t=>t.scheduled_p99_us),
    median(a,t=>100*t.scheduled_miss_500us/t.updates,3)+'%',a.filter(t=>t.scheduled_p99_us<500).length+'/3')
}
out.push('','## Backlog snapshots','',
  'Each of 16 quarter-second boundaries counts arrivals due before that instant. Waiting means due but encoding has not started. Peak is the maximum of those samples. Busy counts samples with at least 500 µs of arrivals waiting at the offered rate. Final waiting and in flight are measured at four seconds. In flight counts dispatched updates still awaiting verification. The sampled peak can miss shorter stalls.','')
header('Server','Offer k/s','Peak waiting','Busy / 16','Final waiting','Final in flight')
for(const id of profiles) for(const step of steps.slice(0,5)){
  const a=all.get(id+step)
  row(names[id],a[0].rate/1000,median(a,t=>t.peak),median(a,t=>t.stalled),median(a,t=>t.waiting),median(a,t=>t.inflight))
}
out.push('','## Controls at 300K/s','',
  'Cold uses the original unpaced warm-up. Paced exercises the measured path during the last 125 ms. Plain uses the same paced warm-up with timeline collection compiled out. First delay is the largest initial dispatch delay across senders, including waiting for the first group.','')
header('Server','Client','First delay µs','Verified k/s','Dispatch p99 µs','Scheduled p99 µs','Client cores','Server µs/update','Passes')
for(const id of profiles) for(const step of ['cold','r300','plain']){
  const a=all.get(id+step)
  row(names[id],step==='r300'?'paced':step,step==='plain'?'—':median(a,t=>t.first,1),median(a,t=>t.verified_by_end/4000,3),
    median(a,t=>t.dispatch_p99_us),median(a,t=>t.scheduled_p99_us),median(a,t=>t.client_cores,2),
    median(a,t=>t.cpu_us_update,2),a.filter(t=>t.scheduled_p99_us<500).length+'/3')
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
