// Validate all measurements, including the drain, before reporting medians.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const [header,study]=read('manifest.txt').split('\n')
const config=/^revision=[0-9a-f]{40} client=([\d,]+) server=([\d,]+) workers=([24]) rounds=3 warm=2 seconds=4$/.exec(header)
assert.ok(config)
const [client,server]=config.slice(1,3).map(list=>list.split(',').map(Number))
const workers=Number(config[3]), ownership=workers===4
const slack=study.startsWith('study=slack ')
const capacity=slack||study.startsWith('study=capacity ')
const bounded=capacity && read('manifest.txt').split('\n')[2].endsWith(' lost_claim=reserve')
const reserve=capacity||study.startsWith('study=reserve ')
if(slack){
  assert.ok(ownership)
  assert.equal(study,`study=slack paired=${client} policy=batch window=16 refill=16`)
  assert.equal(read('manifest.txt').split('\n')[2],'loaded_ns=1000 rate=315000 slack_ns=50000,1')
}else if(reserve){
  assert.ok(ownership)
  assert.equal(study,`study=${capacity?'capacity':'reserve'} paired=${client} disjoint_client=${client.slice(0,2)} disjoint_server=${client.slice(2)} policy=batch window=16 refill=16`)
  if(capacity)assert.equal(read('manifest.txt').split('\n')[2],'loaded_ns=1000 rate=315000'+(bounded?' lost_claim=reserve':''))
}
assert.equal(client.length,workers)
assert.equal(server.length,workers)
if(ownership) assert.deepEqual(client,server)
assert.equal(new Set([...client,...server]).size,4)
function csv(file){
  const [columns,...rows]=read(file).split('\n')
  const keys=columns.split(',')
  return rows.map(line=>{
    const values=line.split(',')
    assert.equal(values.length,keys.length)
    return Object.fromEntries(keys.map((key,i)=>[key,values[i]===''?null:Number.isFinite(+values[i])?+values[i]:values[i]]))
  })
}
const pressure=csv('pressure.csv'), split=ownership?[]:csv('split.csv')
const lanes=reserve?csv('lanes.csv'):[]
const work=capacity?csv('work.csv'):[]
const settings=slack?csv('slack.csv'):[]
const profiles=['rill','cpp','tokio','libuv','netty','kestrel']
const names=['Rill','C++ epoll','Tokio','libuv','Netty','Kestrel']
const scenarios=slack?{
  park315:[3,315000,'pooled-sleep',16,16], parkTight315:[3,315000,'pooled-sleep',16,16],
  parkLoaded315:[3,315000,'pooled-sleep',16,16], parkTightLoaded315:[3,315000,'pooled-sleep',16,16]
}:capacity?{
  park315:[3,315000,'pooled-sleep',16,16], parkLoaded315:[3,315000,'pooled-sleep',16,16],
  due315:[3,315000,'pooled-due',16,16], dueLoaded315:[3,315000,'pooled-due',16,16],
  separatePark315:[3,315000,'pooled-sleep',16,16], separateParkLoaded315:[3,315000,'pooled-sleep',16,16],
  separateDue315:[3,315000,'pooled-due',16,16], separateDueLoaded315:[3,315000,'pooled-due',16,16]
}:reserve?{
  fixed315:[3,315000,'batch',16,16],
  spin315:[3,315000,'pooled-batch',16,16], park315:[3,315000,'pooled-sleep',16,16],
  spin360:[3,360000,'pooled-batch',16,16], park360:[3,360000,'pooled-sleep',16,16],
  separate315:[6,315000,'pooled-batch',16,16], separate360:[6,360000,'pooled-batch',16,16]
}:ownership?{
  paired300:[3,300000,'fixed',16,1], shuffle300:[3,300000,'fixed',16,1],
  paired315:[3,315000,'fixed',16,1], shuffle315:[3,315000,'fixed',16,1],
  paired360:[3,360000,'fixed',16,1], shuffle360:[3,360000,'fixed',16,1]
}:{
  low:[1,120000,'split',256,1],
  split:[3,300000,'split',256,1],
  grouped:[1,300000,'split',256,16],
  burst:[3,360000,'split',256,1],
  batch:[6,315000,'pooled-batch',16,8],
  elastic:[6,315000,'pooled-elastic',256,8],
  reserve:[6,360000,'pooled-elastic',256,8]
}
assert.equal(pressure.length,Object.values(scenarios).reduce((n,[count])=>n+3*count,0))
assert.equal(split.length,ownership?0:24)
const near=(x,y)=>Math.abs(x-y)<0.001
const same=(x,t)=>x.scenario===t.scenario && x.profile===t.profile && x.run===t.run
for(const t of pressure){
  const [count,rate,pacing,window,refill]=scenarios[t.scenario]
  assert.ok(profiles.slice(0,count).includes(t.profile))
  assert.equal(t.engine,t.profile==='rill'?'match-aot-speed-wheel':'match-'+t.profile)
  const paired=reserve?!t.scenario.startsWith('separate'):t.scenario.startsWith('paired')
  const threads=reserve&&!paired?2:workers
  assert.ok(t.workers===threads && t.senders===(pacing==='split'?1:threads) &&
    t.pacing===pacing && t.rate===rate && t.window===window && t.refill===refill &&
    t.masks==='buffer' && t.completions==='fifo' && t.ordering===(paired?'paired':'shuffle') && t.read_probes===0)
  assert.ok(t.clients===4096 && t.idle_ms===3000 && t.expired===4 && t.least>0 &&
    t.least*4092<=t.updates && t.most*4092>=t.updates && t.seconds>=3.999 && t.updates===4*rate)
  assert.ok(near(t.updates_s*t.seconds,t.updates) && near(t.client_us_update*t.updates/1e6,t.client_cores*t.seconds) &&
    near(t.cpu_us_update*t.updates/1e6,t.cpu_s) && near(t.server_cores*t.seconds,t.cpu_s) &&
    t.client_user_s>0 && t.server_user_s>0 && t.cpu_s>=t.server_user_s)
  assert.ok(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
    t.dispatch_by_end-t.verified_by_end<=t.senders*window && t.p999_us>=t.p99_us && t.p99_us>0 &&
    t.scheduled_p99_us>=Math.max(t.p99_us,t.dispatch_p99_us) &&
    t.dispatch_miss_500us<=t.scheduled_miss_500us && t.scheduled_miss_500us<=t.updates &&
    t.late_dispatch_s+t.late_after_dispatch_s+1e-8>=t.scheduled_miss_500us*0.0005)
  if(pacing==='pooled-elastic') assert.ok(t.early_reads>0 && t.fallbacks<=t.early_empty)
  if(reserve) {
    const a=lanes.filter(l=>same(l,t))
    assert.deepEqual(a.map(l=>l.lane),Array.from({length:threads},(_,i)=>i))
    for(const l of a) {
      assert.ok(Object.values(l).slice(2).every(v=>Number.isSafeInteger(v)&&v>=0))
      assert.ok(l.updates>0 && l.updates>=l.dispatch_by_end && l.dispatch_by_end>=l.verified_by_end &&
        l.dispatch_by_end-l.verified_by_end<=window && l.cpu_ns>0 && l.cpu_ns<=t.seconds*1e9+1e6 &&
        l.scheduled_p99_us>=Math.max(l.p99_us,l.dispatch_p99_us) && l.dispatch_max_us>=l.dispatch_p99_us &&
        l.scheduled_max_us>=Math.max(l.scheduled_p99_us,l.dispatch_max_us) &&
        l.dispatch_miss_500us<=l.scheduled_miss_500us && l.scheduled_miss_500us<=l.updates)
      // 4,092 active sessions split into equal partitions with round-robin service.
      if(pacing==='batch') assert.equal(l.updates,t.updates/threads)
    }
    const sum=k=>a.reduce((n,l)=>n+l[k],0)
    for(const k of ['updates','dispatch_by_end','verified_by_end','dispatch_miss_500us','scheduled_miss_500us'])
      assert.equal(sum(k),t[k])
    for(const k of ['dispatch_p99_us','p99_us','scheduled_p99_us'])
      assert.ok(Math.min(...a.map(l=>l[k]))<=t[k] && t[k]<=Math.max(...a.map(l=>l[k])))
    assert.equal(t.least,Math.floor(Math.min(...a.map(l=>l.updates))*threads/4092))
    assert.equal(t.most,Math.ceil(Math.max(...a.map(l=>l.updates))*threads/4092))
    t.senderSeconds=sum('cpu_ns')/1e9
    if(capacity){
      if(slack){
        const set=settings.filter(s=>same(s,t))
        assert.deepEqual(set.map(s=>s.lane),[0,1,2,3])
        for(const s of set){
          assert.ok(Number.isSafeInteger(s.inherited_ns) && s.inherited_ns>0)
          assert.equal(s.slack_ns,t.scenario.includes('Tight')?1:50000)
        }
      }
      assert.ok(Number.isSafeInteger(t.fallbacks) && t.fallbacks>=0 &&
        (bounded && pacing==='pooled-due' ? t.fallbacks<=Math.ceil(t.updates/15)+threads : t.fallbacks===0))
      const costs=work.filter(w=>same(w,t))
      t.extraNs=0
      assert.equal(costs.length,t.scenario.includes('Loaded')?threads:0)
      for(const [i,w] of costs.entries()){
        assert.ok(w.lane===i && w.updates===a[i].updates && w.ns===1000 &&
          Number.isSafeInteger(w.work_cpu_ns) && w.work_cpu_ns>=w.ns*w.updates && w.work_cpu_ns<=a[i].cpu_ns)
        t.extraNs+=w.work_cpu_ns
      }
    }
    t.worstLane=Math.max(...a.map(l=>l.scheduled_p99_us))
    // The parent's process counters can have a resolution of 10 ms.
    assert.ok(t.senderSeconds<=t.client_cores*t.seconds+0.025)
  }
  if(pacing!=='split') continue
  assert.ok(t.most-t.least<=1)
  const details=split.filter(x=>same(x,t))
  assert.equal(details.length,1)
  const s=details[0]
  assert.ok(Object.values(s).slice(2).every(v=>Number.isSafeInteger(v)&&v>=0))
  assert.ok(s.updates===t.updates && t.verified_by_end<=s.posted && s.posted<=t.dispatch_by_end &&
    s.peak>=refill && s.peak<=window && s.waits<=s.updates && s.wait_ns>=s.longest_wait_ns &&
    (s.waits===0 || s.peak===window) && s.writer_cpu_ns>0 && s.reader_cpu_ns>0 &&
    s.write_ns>0 && s.write_max_us>=s.write_p99_us && s.wait_ns+s.write_ns<=t.seconds*1e9 &&
    t.dispatch_p99_us<=s.return_p99_us && s.return_p99_us<=t.scheduled_p99_us && s.after_write_p99_us<=t.p99_us &&
    t.dispatch_miss_500us<=s.return_miss_500us && s.return_miss_500us<=t.scheduled_miss_500us)
  Object.assign(t,s)
}
assert.equal(lanes.length,reserve?pressure.reduce((n,t)=>n+t.senders,0):0)
if(capacity)assert.equal(work.length,lanes.length/2)
if(slack)assert.equal(settings.length,lanes.length)
const rows=[]
function table(labels){
  rows.push('| '+labels.join(' | ')+' |','|---|---|'+labels.slice(2).map(()=> '---:|').join(''))
}
function row(...cells){rows.push('| '+cells.join(' | ')+' |')}
function median(a,f,n=2){
  const values=a.map(f).sort((x,y)=>x-y)
  assert.ok(values.every(Number.isFinite))
  return values[1].toFixed(n)
}
const pass=t=>t.verified_by_end>1200000 && t.cpu_us_update<4.5 && t.scheduled_p99_us<500
function group(scenario,i){
  const a=pressure.filter(t=>t.scenario===scenario && t.profile===profiles[i])
  assert.deepEqual(a.map(t=>t.run),[1,2,3])
  return a
}
if(slack) timerSlack()
else if(capacity) clientWork()
else if(reserve) headroom()
else if(ownership) placement()
else verification()
writeFileSync(join(dir,'summary.md'),rows.join('\n')+'\n')

function timerSlack(){
  rows.push('# Linux sender timer slack','',
    'Three trials per row at 315K arrivals/s over 4,096 WebSockets. Each of four pinned sender threads sets its own timer slack before warm-up. All use the same reservation and sleep policy. Loaded cases add at least 1 µs of measured sender CPU per active update.','',
    'Rates count replies verified by four seconds. CPU per update and p99 times are in µs through the final drain. Each cell is a median except the range and pass count. Passes require over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs together.','')
  table(['Server','Slack, ns','Extra work','Verified k/s','Server CPU','Client CPU','Dispatch p99','Send p99','Scheduled p99','Scheduled range','Late %','Progress','Passes'])
  for(let i=0;i<3;i++)for(const mode of Object.keys(scenarios)){
    const a=group(mode,i), p=a.map(t=>t.scheduled_p99_us)
    const order=pressure.filter(t=>t.scenario===mode)
    assert.equal(new Set(a.map(t=>order.indexOf(t)%3)).size,3)
    row(names[i],mode.includes('Tight')?1:50000,median(a,t=>t.extraNs/t.updates/1000,3),
      median(a,t=>t.verified_by_end/4000,3),median(a,t=>t.cpu_us_update),median(a,t=>t.client_us_update),
      median(a,t=>t.dispatch_p99_us,0),median(a,t=>t.p99_us,0),median(a,t=>t.scheduled_p99_us,0),
      Math.min(...p)+'–'+Math.max(...p),median(a,t=>100*t.scheduled_miss_500us/t.updates),
      median(a,t=>100*t.least/t.most,1)+'%',a.filter(pass).length+'/3')
  }
}

function clientWork(){
  rows.push('# How much extra work can the client absorb?','',
    'Each row is the median of three trials at 315K arrivals/s. Park claims a group before sleeping. Due races for a group once its last arrival is due. '+(bounded?'After losing, it reserves the next group and waits for its deadline. Reservations count these fallbacks per trial.':'After losing, it competes again. This experimental version can starve a sender.')+' Loaded trials add at least 1 µs of measured client thread CPU per active update before dispatch. The work column includes clock overhead and overshoot.','',
    'Rates count replies verified by four seconds. Times are µs per update through drain. A pass requires over 300K/s, server CPU below 4.5 µs and scheduled p99 below 500 µs together. Progress compares the least and most updated active sessions.','')
  for(const separate of [false,true]){
    if(separate)rows.push('')
    rows.push(separate?'## Two senders and two workers on disjoint CPU pairs':'## Four pinned sender and worker pairs','')
    table(['Mode','Server','Verified k/s','Work','Client CPU','Server CPU','Dispatch p99','Send p99','Scheduled p99','Worst lane p99','Reservations','Progress','Passes'])
    for(const [scenario,[count]] of Object.entries(scenarios)){
      if(scenario.startsWith('separate')!==separate)continue
      for(let i=0;i<count;i++){
        const a=group(scenario,i)
        row(scenario,names[i],median(a,t=>t.verified_by_end/4000,3),median(a,t=>t.extraNs/t.updates/1000,3),
          median(a,t=>t.client_us_update),median(a,t=>t.cpu_us_update),median(a,t=>t.dispatch_p99_us,0),
          median(a,t=>t.p99_us,0),median(a,t=>t.scheduled_p99_us,0),median(a,t=>t.worstLane,0),
          median(a,t=>t.fallbacks,0),median(a,t=>100*t.least/t.most,1)+'%',a.filter(pass).length+'/3')
      }
    }
  }
}

function headroom(){
  rows.push('# WebSocket sender capacity','',
    'All rows are medians of three trials with 4,096 connections, four idle expirations and 16 slots per sender. The client drains the full group before refilling. Rates count verified replies before four seconds. CPU and latency include the drain. All p99s are in µs. Worst lane is the median of the largest sender p99 in each trial.','',
    'A pass requires over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial. The progress ratio compares the least and most updated active sessions. Sender cores count the sending threads alone. Client cores include the rest of their process.','')
  for(const separate of [false,true]){
    rows.push(separate?'## Disjoint CPU pairs, six servers':'## Four sender and worker pairs','',
      separate?'Two pinned senders use pooled arrivals with spinning and shuffled connections. The server has a separate pair of CPUs.':
      'Each sender talks to its local worker. Fixed assigns every fourth arrival. Spin and park pool consecutive arrival groups. Park sleeps when early. All other modes spin.','')
    table(['Offer and mode','Server','Verified k/s','Sender cores','Client cores','Server µs','User µs','Dispatch p99','Send p99','Scheduled p99','Worst lane','Misses','Progress','Passes'])
    for(const [scenario,[count]] of Object.entries(scenarios)){
      if(scenario.startsWith('separate')!==separate)continue
      for(let i=0;i<count;i++){
        const a=group(scenario,i)
        row(scenario,names[i],median(a,t=>t.verified_by_end/4000,3),median(a,t=>t.senderSeconds/t.seconds),
          median(a,t=>t.client_cores),median(a,t=>t.cpu_us_update),median(a,t=>1e6*t.server_user_s/t.updates),
          median(a,t=>t.dispatch_p99_us,0),median(a,t=>t.p99_us,0),median(a,t=>t.scheduled_p99_us,0),
          median(a,t=>t.worstLane,0),median(a,t=>100*t.scheduled_miss_500us/t.updates)+'%',
          median(a,t=>100*t.least/t.most,1)+'%',a.filter(pass).length+'/3')
      }
    }
    if(!separate) rows.push('')
  }
}

function placement(){
  rows.push('# Who sends an update to each worker?','',
    'Each of four CPUs hosts one pinned sender and one pinned worker under Linux SCHED_BATCH. In paired order each sender talks to its local worker. In shuffled order it visits connections across the four workers. Both use 16 slots per sender, single refills and a fixed arrival schedule with a paced primer. Each cell is the median of three runs.','',
    'Verified rates count replies checked before four seconds. The latency clock starts when each arrival is due. CPU includes the drain. A pass requires over 300K verified/s, under 4.5 µs of server CPU per update and under 500 µs scheduled p99 in the same run.','')
  table(['Offer k/s and order','Server','Verified k/s','Client µs','Server µs','User µs','Dispatch p99 µs','Send p99 µs','Scheduled p99 µs','Worst run p99 µs','Min/max progress','Passes'])
  for(const scenario of Object.keys(scenarios))for(let i=0;i<3;i++){
    const a=group(scenario,i)
    row(a[0].rate/1000+' '+a[0].ordering,names[i],median(a,t=>t.verified_by_end/4000,3),
      median(a,t=>t.client_us_update),median(a,t=>t.cpu_us_update),median(a,t=>1e6*t.server_user_s/t.updates),
      median(a,t=>t.dispatch_p99_us,0),median(a,t=>t.p99_us,0),median(a,t=>t.scheduled_p99_us,0),
      Math.max(...a.map(t=>t.scheduled_p99_us)),median(a,t=>100*t.least/t.most,1)+'%',a.filter(pass).length+'/3')
  }
}

function verification(){
  rows.push('# WebSocket dispatch and verification','',
    'Three runs per row. Four seconds of scheduled arrivals after two seconds of warm-up. Each run includes a 125 ms paced primer in the warm-up and checks every reply through drain. Client and server use separate CPU pairs. Times and rates are medians.','',
    '## Two senders with inline verification','',
    'Batch uses 16 slots per sender. Elastic starts with 16 and permits up to 256 by probing the head. All use groups of eight. Forced reads count refills that needed room after a failed probe. A dash marks the batch policy, which always uses blocking reads. Passes count runs over 300K verified/s by cutoff with server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same trial.','')
  table(['Offer k/s and mode','Server','Verified k/s','Client µs','Server µs','User µs','Forced reads','Dispatch p99 µs','Send p99 µs','Scheduled p99 µs','Min/max progress','Passes'])
  for(const scenario of ['batch','elastic','reserve'])for(let i=0;i<6;i++){
    const a=group(scenario,i)
    row(a[0].rate/1000+' '+(scenario==='batch'?'batch':'elastic'),names[i],median(a,t=>t.verified_by_end/4000,3),
      median(a,t=>t.client_us_update),median(a,t=>t.cpu_us_update),median(a,t=>1e6*t.server_user_s/t.updates),
      scenario==='batch'?'—':median(a,t=>t.fallbacks,0),median(a,t=>t.dispatch_p99_us,0),median(a,t=>t.p99_us,0),
      median(a,t=>t.scheduled_p99_us,0),median(a,t=>100*t.least/t.most,1)+'%',a.filter(pass).length+'/3')
  }
  rows.push('','## One writer and one verifier','',
    'The writer sends each update at or after its target. Publication groups control when the verifier sees the slots. The writer waits for credit only when 256 slots are outstanding. Posted counts completed writes by the cutoff. Write time includes encoding, masking, the send and any descheduling in that interval. Writer and reader CPU include spinning.','')
  table(['Offer k/s and group','Server','Posted k/s','Verified k/s','Writer CPU µs','Reader CPU µs','Server CPU µs','Encode and write µs','Waiting for space ms','Write return p99 µs','Scheduled p99 µs','No waits'])
  for(const scenario of ['low','split','grouped','burst'])for(let i=0;i<scenarios[scenario][0];i++){
    const a=group(scenario,i)
    row(a[0].rate/1000+' × '+a[0].refill,names[i],median(a,t=>t.posted/4000,3),median(a,t=>t.verified_by_end/4000,3),
        median(a,t=>t.writer_cpu_ns/t.updates/1000),median(a,t=>t.reader_cpu_ns/t.updates/1000),
        median(a,t=>t.cpu_us_update),median(a,t=>t.write_ns/t.updates/1000),median(a,t=>t.wait_ns/1e6),
        median(a,t=>t.return_p99_us,0),median(a,t=>t.scheduled_p99_us,0),a.filter(t=>t.waits===0).length+'/3')
  }
}
