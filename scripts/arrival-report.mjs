// Rebuild and validate an archived or local run.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/arrivals'
const read=name=>readFileSync(join(dir,name),'utf8')
writeFileSync(join(dir,'summary.md'),report({'manifest.txt':read('manifest.txt'),'pressure.csv':read('pressure.csv')}))

function report(files) {
  const assert=(ok,reason)=>{ if(!ok) throw Error('Invalid arrival experiment, '+reason) }
  const spec=files['manifest.txt'].split('\n')[0]
  const settings=/^revision=[0-9a-f]{40} study=(six|client) client=(\d+),(\d+) server=(\d+),(\d+) rounds=3 warm=2 seconds=4 policy=SCHED_OTHER$/.exec(spec)
  assert(settings && new Set(settings.slice(2).map(Number)).size===4,'CPU masks')
  const profiles=settings[1]==='six'?['rill','cpp','tokio','libuv','netty','kestrel']:['rill']
  const names={rill:'Rill',cpp:'C++ epoll',tokio:'Tokio',libuv:'libuv',netty:'Netty',kestrel:'Kestrel'}
  const modes=['saturation','fixed','batch','pooled','pooled-batch','reserve']
  const [header,...lines]=files['pressure.csv'].trim().split('\n')
  const fields=header.split(',')
  const rows=lines.map(l=>{
    const v=l.split(',')
    assert(v.length===fields.length,'field count')
    return Object.fromEntries(fields.map((k,i)=>[k,v[i]===''?null:isFinite(+v[i])?+v[i]:v[i]]))
  })
  assert(rows.length===modes.length*3*profiles.length,'missing trials')
  const near=(a,b)=>Math.abs(a-b)<.001
  function group(mode,id) {
    const data=rows.filter(t=>t.scenario===mode && t.profile===id)
    const sat=mode==='saturation', rate=sat?0:mode==='reserve'?360000:300000
    const pacing=sat?'unpaced':mode==='reserve'?'pooled-batch':mode
    assert(data.length===3 && data.every((t,i)=>t.run===i+1),mode+' '+id+' rounds')
    for(const t of data) {
      assert(t.engine===(id==='rill'?'match-aot-speed-wheel':'match-'+id) &&
        t.senders===2 && t.workers===2 && t.ordering==='shuffle' && t.completions==='fifo' &&
        t.window===16 && t.refill===(pacing.endsWith('batch')?8:1) && t.masks==='buffer' &&
        t.pacing===pacing && t.rate===rate && t.read_probes===0,'configuration')
      assert(t.clients===4096 && t.expired===4 && t.idle_ms===3000 &&
        t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates,'progress')
      assert(t.seconds>=3.999 && t.updates_s>0 && near(t.seconds*t.updates_s,t.updates) &&
        t.client_user_s>0 && t.server_user_s>0 && t.cpu_s>=t.server_user_s &&
        near(t.cpu_us_update*t.updates/1e6,t.cpu_s) && near(t.seconds*t.server_cores,t.cpu_s) &&
        near(t.client_us_update*t.updates/1e6,t.seconds*t.client_cores) &&
        t.client_cores>0 && t.p99_us>0 && t.p999_us>=t.p99_us,'CPU or time')
      if(sat) {
        assert(t.verified_by_end===null && t.scheduled_p99_us===null,'saturation')
        continue
      }
      if (mode==='fixed' || mode==='batch')
        assert(t.most-t.least<=1,'uneven progress on fixed partitions')
      assert(t.updates===rate*4 && t.dispatch_by_end<=t.updates && t.verified_by_end>0 &&
        t.dispatch_by_end>=t.verified_by_end && t.dispatch_by_end-t.verified_by_end<=32 &&
        t.scheduled_p99_us>=Math.max(t.p99_us,t.dispatch_p99_us) &&
        t.dispatch_miss_500us>=0 && t.dispatch_miss_500us<=t.scheduled_miss_500us &&
        t.scheduled_miss_500us<=t.updates &&
        t.late_dispatch_s+1e-9>=t.dispatch_miss_500us*.0005 &&
        t.late_dispatch_s+t.late_after_dispatch_s+1e-9>=t.scheduled_miss_500us*.0005,'arrival accounting')
    }
    return data
  }
  const out=['# Pacing verified WebSocket updates','',
    'Three fresh processes per row, two seconds of warm-up and four seconds of measurement. Two pinned senders and two server workers have disjoint two-CPU masks. Each sender can have up to 16 updates outstanding. Four of 4,096 sessions expire. Every surviving session must make progress.','',
    'Each cell is a median unless marked as a range or count. Progress is the least active session’s update count divided by the most active session’s count. Client CPU includes waiting on the arrival clock. Server CPU includes all process threads.','']
  function stat(data,key,places=2,range=false) {
    const xs=data.map(t=>typeof key==='function'?key(t):t[key]).sort((a,b)=>a-b)
    assert(xs.every(Number.isFinite),'invalid '+key)
    return range?xs[0].toFixed(places)+'–'+xs[2].toFixed(places):xs[1].toFixed(places)
  }
  const row=(...v)=>out.push('| '+v.join(' | ')+' |')
  const table=(...v)=>{ row(...v);row('---',...v.slice(1).map(()=>'---:')) }
  out.push('## Saturation','',
    'Passes require over 300K verified updates/s, under 4.5 µs server CPU per update and dispatch-to-verification p99 below 500 µs together.','')
  table('Server','Verified k/s','Range','Client cores','Server cores','Server µs','Send p99 µs','Progress','Passes')
  for(const id of profiles) {
    const a=group('saturation',id)
    row(names[id],stat(a,t=>t.updates_s/1000),stat(a,t=>t.updates_s/1000,2,true),stat(a,'client_cores'),
      stat(a,'server_cores'),stat(a,'cpu_us_update'),stat(a,'p99_us',0),stat(a,t=>100*t.least/t.most,1)+'%',
      a.filter(t=>t.updates_s>300000 && t.cpu_us_update<4.5 && t.p99_us<500).length+'/3')
  }
  out.push('','## Scheduled arrivals','',
    'Verified k/s counts checked replies before the four-second cutoff. CPU and latency include the final drain. Dispatch p99 covers time from scheduled arrival to the start of encoding. Send p99 covers encoding through verification. Scheduled p99 includes both. The last column counts runs under 500 µs from scheduled arrival.','',
    'Fixed and pooled send one at a time. Batch and pooled-batch refill eight positions together when the last request in that group is due. Fixed and batch assign every other arrival to each sender. Pooled modes assign the next arrival or group to whichever sender claims it. Reserve repeats pooled-batch at 20% higher load.','')
  for (const mode of modes.slice(1)) {
    out.push('### '+mode+' at '+(mode==='reserve'?'360K':'300K')+'/s','')
    table('Server','Verified k/s','Client cores','Server cores','Server µs','Progress','Dispatch p99 µs','Send p99 µs',
      'Scheduled p99 µs','Scheduled range µs','Late at dispatch','Late at verification','Under 500 µs')
    for(const id of profiles) {
      const a=group(mode,id)
      row(names[id],stat(a,t=>t.verified_by_end/4000,3),stat(a,'client_cores'),stat(a,'server_cores'),
        stat(a,'cpu_us_update'),stat(a,t=>100*t.least/t.most,1)+'%',stat(a,'dispatch_p99_us',0),stat(a,'p99_us',0),
        stat(a,'scheduled_p99_us',0),stat(a,'scheduled_p99_us',0,true),stat(a,t=>100*t.dispatch_miss_500us/t.updates,3)+'%',
        stat(a,t=>100*t.scheduled_miss_500us/t.updates,3)+'%',a.filter(t=>t.scheduled_p99_us<500).length+'/3')
    }
    out.push('')
  }
  return out.join('\n')
}
