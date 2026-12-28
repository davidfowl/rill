// Regenerate one complete comparison. Refuse missing, duplicated, reordered
// or inconsistent records, including a truncated final drain.
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim().split(/\r?\n/)
const manifest=read('manifest.txt')
const config=/^revision=([a-f0-9]{40}) cpus=([\d,]+) rounds=3 warm=2 seconds=4 policy=SCHED_BATCH$/.exec(manifest[0])
assert.ok(config)
const cpus=config[2].split(',').map(Number)
assert.ok(cpus.length===4 && cpus.every(Number.isSafeInteger) && new Set(cpus).size===4)
assert.equal(manifest[1],'workers=4 senders=4 sessions=4096 offer=315000 group=16 slack_ns=1 extra_ns=1000')
assert.equal(manifest[2],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
assert.ok(manifest.some(l=>l.startsWith('Microsoft.NETCore.App 11.')))
const binaries=['librill_wire.so','aot-speed/RillAot','cpp-matched','tokio-matched','uv-matched',
  'libnetty_wire.so','MatchedPeer.class','Rill.KestrelPeer.dll','Rill.Benchmarks.dll','http.bin','redis.bin']
for(const binary of binaries)
  assert.equal(manifest.filter(l=>/^[a-f0-9]{64}  /.test(l) && l.endsWith('/'+binary)).length,1,binary)

const engines=['match-aot-speed-wheel','match-tokio','match-cpp','match-libuv','match-netty','match-kestrel']
const names=['Rill','Tokio','C++ epoll','libuv','Netty','Kestrel']
const modes=['scheduled','http','loaded','redis','saturated','idle']
const scheduled=m=>m==='scheduled'||m==='loaded'
const pressure=m=>scheduled(m)||m==='saturated'
const key=t=>[t.deployment,t.mode,t.engine,t.run].join('/')
const sum=(a,k)=>a.reduce((n,t)=>n+t[k],0)
const near=(a,b)=>assert.ok(Math.abs(a-b)<1e-6*Math.max(1,Math.abs(b)),a+' differs from '+b)
const natural=x=>Number.isSafeInteger(x)&&x>=0
function csv(file){
  const [head,...lines]=read(file+'.csv')
  const fields=head.split(',').map(s=>s==='runtime'?'engine':s)
  assert.equal(new Set(fields).size,fields.length)
  return lines.map((line,i)=>{
    const values=line.split(',')
    assert.equal(values.length,fields.length,file+' row '+(i+1))
    const t={}
    for(const [k,name] of fields.entries()){
      const value=values[k]
      if(['deployment','mode','engine','work','layout','masks','ordering','completions','pacing'].includes(name)) t[name]=value
      else if(value!==''){
        t[name]=Number(value)
        assert.ok(Number.isFinite(t[name]) && t[name]>=0,file+' '+name)
      }
    }
    return t
  })
}

// File order is part of the experiment. Interleave a different single
// listener after each pair of replica deployments and rotate the workloads.
const trials=[]
for(let run=1;run<=3;run++){
  for(let i=0;i<6;i++){
    const mode=modes[(i+2*run-2)%6]
    for(const [n,pos] of [0,1,5,2,4,3].entries()){
      trials.push({deployment:'replicas',mode,run,engine:engines[(pos+4*run-4+i)%6]})
      if(n%2) trials.push({deployment:'single',mode,run,engine:engines[(Math.floor(n/2)+run-1+i)%3]})
    }
  }
}
const setup=csv('setup'), lanes=csv('lanes'), ws=csv('pressure'), net=csv('network'), memory=csv('resident')
assert.equal(new Set(trials.map(key)).size,162)
const byMode=predicate=>trials.filter(t=>predicate(t.mode)).map(key)
assert.deepEqual(setup.map(key),trials.map(key))
assert.deepEqual(net.map(key),byMode(m=>m==='http'||m==='redis'))
assert.deepEqual(ws.map(key),byMode(pressure))
assert.deepEqual(lanes.map(key),byMode(scheduled).flatMap(k=>Array(4).fill(k)))
assert.deepEqual(memory.map(key),byMode(m=>m==='idle').flatMap(k=>Array(3).fill(k)))
for(const t of setup){
  const replicas=t.deployment==='replicas'
  assert.equal(t.replicas,replicas?4:0)
  assert.equal(t.primer,scheduled(t.mode)?39375:0)
  if(replicas && pressure(t.mode))assert.ok(t.admission_us>0)
  else assert.equal(t.admission_us,undefined)
}
for(const [i,t] of memory.entries()){
  assert.equal(t.connections,[1,1024,4096][i%3])
  assert.ok(t.workers===4 && t.idle_ms===300000 && t.working_set_KiB>0 && t.pss_KiB>0 &&
    t.pss_KiB<=t.rss_KiB && t.private_KiB>0 && t.private_KiB<=t.rss_KiB && t.anonymous_KiB<=t.rss_KiB)
}
for(const t of [...ws,...net]){
  assert.ok(t.seconds>=4 && t.workers===4 && t.cpu_s>0 && t.server_user_s<=t.cpu_s+0.02 &&
    t.client_user_s<=t.seconds*t.client_cores+0.02 && t.client_cores>0 &&
    t.p50_us<=t.p99_us && t.p99_us<=t.p999_us && t.p99_us>0)
  near(pressure(t.mode)?t.server_cores:t.cpu_cores,t.cpu_s/t.seconds)
}
for(const t of net){
  const http=t.mode==='http'
  assert.equal(t.work,t.mode)
  assert.equal(t.layout,t.deployment==='replicas'?'replicas':'paired')
  assert.equal(t.clients,http?8:24)
  assert.ok(t.warm_s===2 && t.slowest_client_ops>=1 && t.fastest_client_ops>=t.slowest_client_ops &&
    t.operations>=t.slowest_client_ops*t.clients && t.operations<=t.fastest_client_ops*t.clients &&
    t.operations%(http?1:16)===0 && t.rss_ready_MiB>0 && t.rss_end_MiB>0)
  near(t.ops_s,t.operations/t.seconds)
  near(t.body_gbps,t.ops_s*(http?1048576:64)*8e-9)
  near(t.cpu_us_op,t.cpu_s*1e6/t.operations)
  near(t.client_cpu_s,t.client_cores*t.seconds)
  near(t.client_us_op,t.client_cpu_s*1e6/t.operations)
}
for(const t of ws){
  const paced=scheduled(t.mode)
  assert.ok(t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.least>=1 && t.most>=t.least &&
    t.updates>=4092*t.least && t.updates<=4092*t.most && t.rss_after_MiB>0)
  assert.ok(t.senders===4 && t.window===16 && t.refill===(paced?16:1) &&
    t.ordering==='paired' && t.completions==='fifo' && t.masks==='buffer')
  assert.equal(t.pacing,paced?'pooled-sleep':'unpaced')
  assert.equal(t.rate,paced?315000:0)
  near(t.updates_s,t.updates/t.seconds)
  near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
  near(t.client_us_update,t.client_cores*t.seconds*1e6/t.updates)
  if(!paced)continue
  assert.equal(t.updates,1260000)
  assert.ok(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
    t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us) && t.dispatch_miss_500us<=t.scheduled_miss_500us &&
    t.scheduled_miss_500us<=t.updates && t.late_dispatch_s+t.late_after_dispatch_s+1e-8>=t.scheduled_miss_500us*0.0005)
  const group=lanes.filter(l=>key(l)===key(t))
  assert.deepEqual(group.map(l=>l.lane).sort(),[0,1,2,3])
  for(const l of group){
    assert.ok(Object.values(l).slice(3).every(natural) && l.updates>0 && l.cpu_ns>0 &&
      l.dispatched<=l.updates && l.verified<=l.dispatched && l.dispatched-l.verified<=16 &&
      l.prior_slack_ns>0 && l.slack_ns===1 && l.dispatch_misses<=l.scheduled_misses &&
      l.scheduled_misses<=l.updates && l.scheduled_p99_us>=Math.max(l.dispatch_p99_us,l.p99_us))
    assert.equal(l.extra_ns,t.mode==='loaded'?1000:0)
    assert.ok(l.work_ns>=l.extra_ns*l.updates && l.work_ns<=l.cpu_ns)
    if(!l.extra_ns)assert.equal(l.work_ns,0)
  }
  assert.equal(sum(group,'updates'),t.updates)
  assert.equal(sum(group,'verified'),t.verified_by_end)
  assert.equal(sum(group,'dispatched'),t.dispatch_by_end)
  assert.equal(sum(group,'dispatch_misses'),t.dispatch_miss_500us)
  assert.equal(sum(group,'scheduled_misses'),t.scheduled_miss_500us)
  assert.equal(t.least,Math.floor(Math.min(...group.map(l=>l.updates))/1023))
  assert.equal(t.most,Math.ceil(Math.max(...group.map(l=>l.updates))/1023))
  assert.ok(sum(group,'cpu_ns')/1e9<=t.client_cores*t.seconds+0.025)
  t.extra_us=sum(group,'work_ns')/t.updates/1000
}

// Every lookup below selects three fresh processes or groups of processes.
// Evaluate the simultaneous gates per trial, before aggregating.
const ok=t=>t.verified_by_end>1200000 && t.cpu_us_update<4.5 && t.scheduled_p99_us<500
const out=[]
function table(cols){
  out.push('| '+cols.join(' | ')+' |','|---|'+'---:|'.repeat(cols.length-1))
}
const row=(...values)=>out.push('| '+values.join(' | ')+' |')
const label=t=>(t.deployment==='single'?'1 × ':'4 × ')+names[engines.indexOf(t.engine)]
const median=(a,f,d=2)=>{
  assert.equal(a.length,3)
  const sorted=a.map(f).sort((x,y)=>x-y)
  assert.ok(sorted.every(Number.isFinite))
  return sorted[1].toFixed(d)
}
const passes=(a,f)=>a.filter(f).length+'/3'
const groups=trials.filter(t=>t.mode==='scheduled'&&t.run===1)
  .sort((a,b)=>b.deployment.localeCompare(a.deployment)||engines.indexOf(a.engine)-engines.indexOf(b.engine))
function select(g,m){
  const raw=m==='idle'?memory.filter(t=>t.connections===4096):pressure(m)?ws:net
  const a=raw.filter(t=>t.deployment===g.deployment&&t.engine===g.engine&&t.mode===m)
  assert.deepEqual(a.map(t=>t.run),[1,2,3])
  return a
}
out.push('# One listener and four independent listeners','',
  '[Measured revision](https://github.com/davidfowl/rill/commit/'+config[1]+') · [Host and binaries](manifest.txt) · [Trial order](setup.csv)','',
  'Three trials per cell. Values are medians. Every row uses four logical CPUs and the same client. Each single-process server pins four event loops. Each four-process deployment uses a separate listener and one worker on each CPU. Each client thread runs on the CPU of its corresponding worker. Compare transports within a deployment.','','## Verified WebSocket replies','',
  'At saturation the client refills one of 16 FIFO slots per sender. The two paced tests offer 315,000 updates/s in groups of up to 16. Throughput counts replies verified by the four-second cutoff. Scheduled latency and CPU include draining every offered request. Loaded trials add at least one microsecond of client thread CPU per update after the group is due. [Process counters](pressure.csv) · [Individual senders](lanes.csv)','',
  'A pass requires over 300K/s verified by cutoff, less than 4.5 µs of server CPU per update and scheduled p99 under 500 µs together. The last column requires both the normal and loaded trial in the same round to pass.','')
table(['Server','Saturated k/s','Paced k/s','Server µs','Scheduled p99 µs','Passes','Loaded k/s','Loaded server µs','Loaded p99 µs','Loaded passes','Both'])
for(const g of groups){
  const sat=select(g,'saturated'), base=select(g,'scheduled'), loaded=select(g,'loaded')
  const stats=a=>[median(a,t=>t.verified_by_end/4000,3),median(a,t=>t.cpu_us_update),
    median(a,t=>t.scheduled_p99_us,0),passes(a,ok)]
  row(label(g),median(sat,t=>t.updates_s/1000),...stats(base),...stats(loaded),passes(base,t=>ok(t)&&ok(loaded[t.run-1])))
}
out.push('','## Where time goes','',
  'Server and client CPU are microseconds per verified update. Kernel CPU uses process CPU less user CPU. Dispatch p99 measures lateness before encoding. Reply p99 starts at encoding. The last two columns show the share of updates already at least 500 µs late at dispatch and the share that missed by verification. Percentiles are collected independently.','')
table(['Server','Load','Server CPU','Kernel CPU','Client CPU','Extra work','Dispatch p99 µs','Reply p99 µs','Late at dispatch','Late at reply'])
for(const g of groups)for(const m of ['scheduled','loaded']){
  const a=select(g,m)
  row(label(g),m,median(a,t=>t.cpu_us_update),median(a,t=>(t.cpu_s-t.server_user_s)*1e6/t.updates),
    median(a,t=>t.client_us_update),median(a,t=>t.extra_us,3),median(a,t=>t.dispatch_p99_us,0),median(a,t=>t.p99_us,0),
    median(a,t=>100*t.dispatch_miss_500us/t.updates)+'%',median(a,t=>100*t.scheduled_miss_500us/t.updates)+'%')
}
out.push('','## Continuous traffic and fairness','',
  'All 4,092 active sessions must make progress. Four silent connections must expire. Progress is the least active session’s verified count divided by the busiest one. At saturation latency starts when encoding begins. The final two columns cover the scheduled trials.','')
table(['Server','Server µs','Client µs','Server cores','Client cores','Reply p99 µs','Progress','Paced progress','Loaded progress'])
for(const g of groups){
  const sat=select(g,'saturated')
  const progress=a=>median(a,t=>100*t.least/t.most,1)+'%'
  row(label(g),median(sat,t=>t.cpu_us_update),median(sat,t=>t.client_us_update),median(sat,t=>t.server_cores),
    median(sat,t=>t.client_cores),median(sat,t=>t.p99_us,0),progress(sat),progress(select(g,'scheduled')),progress(select(g,'loaded')))
}
out.push('','## HTTP and Redis','',
  'HTTP counts verified 1 MiB bodies on eight connections. Redis counts verified GETs across 24 connections, with 16 requests per pipeline. CPU is per body or per GET. Redis p99 covers the complete pipeline. Passes count rates strictly over 80 Gbit/s or 4M GETs/s. [Network counters](network.csv)','')
table(['Server','HTTP Gbit/s','Passes','Server µs','Client µs','p99 µs','Redis M GET/s','Passes','Server µs','Client µs','p99 µs'])
for(const g of groups){
  const stats=(a,f,limit,d)=>[median(a,f,d),passes(a,t=>f(t)>limit),median(a,t=>t.cpu_us_op,3),
    median(a,t=>t.client_us_op,3),median(a,t=>t.p99_us,0)]
  row(label(g),...stats(select(g,'http'),t=>t.body_gbps,80,2),...stats(select(g,'redis'),t=>t.ops_s/1e6,4,3))
}
out.push('','## Idle memory with five-minute timers','',
  'The client upgrades 4,096 connections and verifies an update on each. The table sums all server processes in MiB. RSS counts each shared mapping in each process. PSS apportions those pages. The 7 MiB gate uses aggregate RSS. [Memory samples](resident.csv)','')
table(['Server','RSS MiB','PSS MiB','Private MiB','Anonymous MiB','Under 7 MiB'])
for(const g of groups){
  const a=select(g,'idle')
  row(label(g),...['rss','pss','private','anonymous'].map(k=>median(a,t=>t[k+'_KiB']/1024)),passes(a,t=>t.rss_KiB<7*1024))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
