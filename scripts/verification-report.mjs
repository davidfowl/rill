// Validate all measurements, including the drain, before reporting medians.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const header=read('manifest.txt').split('\n')[0]
const config=/^revision=[0-9a-f]{40} client=([\d,]+) server=([\d,]+) workers=([24]) rounds=3 warm=2 seconds=4$/.exec(header)
assert.ok(config)
const [client,server]=config.slice(1,3).map(list=>list.split(',').map(Number))
const workers=Number(config[3]), ownership=workers===4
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
const profiles=['rill','cpp','tokio','libuv','netty','kestrel']
const names=['Rill','C++ epoll','Tokio','libuv','Netty','Kestrel']
const scenarios=ownership?{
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
assert.equal(pressure.length,ownership?54:78)
assert.equal(split.length,ownership?0:24)
const near=(x,y)=>Math.abs(x-y)<0.001
const same=(x,t)=>x.scenario===t.scenario && x.profile===t.profile && x.run===t.run
for(const t of pressure){
  const [count,rate,pacing,window,refill]=scenarios[t.scenario]
  assert.ok(profiles.slice(0,count).includes(t.profile))
  assert.equal(t.engine,t.profile==='rill'?'match-aot-speed-wheel':'match-'+t.profile)
  assert.ok(t.workers===workers && t.senders===(pacing==='split'?1:workers) &&
    t.pacing===pacing && t.rate===rate && t.window===window && t.refill===refill &&
    t.masks==='buffer' && t.completions==='fifo' && t.ordering===(t.scenario.startsWith('paired')?'paired':'shuffle') && t.read_probes===0)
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
if(ownership) placement()
else verification()
writeFileSync(join(dir,'summary.md'),rows.join('\n')+'\n')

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
