// Report ordinary verified writes separately from ptrace and perf.
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=file=>readFileSync(join(dir,file),'utf8').trim()
const manifest=read('manifest.txt').split('\n')
const config=/^revision=[a-f0-9]{40} cpus=([\d,]+) workers=4 clients=8 rounds=8 warm=2 seconds=4 policy=SCHED_BATCH$/.exec(manifest[0])
assert.ok(config)
const cpus=config[1].split(',')
assert.equal(cpus.length,4)
assert.equal(new Set(cpus).size,4)
assert.equal(manifest[1],'gc=server compiler=NativeAOT handshake=nettle page=4096')
assert.ok(manifest.some(s=>s.startsWith('Microsoft.NETCore.App 11.')))
const perf=manifest.some(s=>s.startsWith('perf version '))
function csv(file){
  const [head,...lines]=read(file+'.csv').split('\n')
  const columns=head.split(',')
  return lines.map(line=>{
    const fields=line.split(',')
    assert.equal(fields.length,columns.length)
    return Object.fromEntries(columns.map((key,i)=>{
      const s=fields[i]
      return [key,s===''?null:key!=='placement' && Number.isFinite(+s)?+s:s]
    }))
  })
}
const data=csv('network'), diagnostics=csv('diagnostics'), calls=csv('trace'), cpu=csv('cpu'), leaves=csv('leaves')
const sources=['array','line','8','16','32','88','cpp','tokio']
const named={array:'Rill array',line:'Rill 64-byte alignment',cpp:'C++ epoll',tokio:'Tokio'}
const title=name=>named[name]??'Rill offset '+name
const peer=name=>name==='cpp'||name==='tokio'
const near=(a,b)=>Math.abs(a-b)<.001
assert.equal(data.length,64)
assert.deepEqual(calls.map(t=>t.placement),sources)
assert.deepEqual(diagnostics.map(t=>t.placement),sources)
const pairs=new Set()
for(let i=0;i<data.length;i++){
  const t=data[i]
  assert.equal(t.run,Math.floor(i/8)+1)
  if(i%8)pairs.add(data[i-1].placement+'/'+t.placement)
}
assert.equal(pairs.size,56)
function check(t,seconds){
  const name=t.placement
  assert.ok(sources.includes(name))
  assert.equal(t.runtime,peer(name)?'match-'+name:'match-aot-speed-wheel')
  if(peer(name))assert.equal(t.offset,null)
  else {
    assert.ok(Number.isInteger(t.offset) && t.offset>=0 && t.offset<4096)
    if(name==='line')assert.equal(t.offset%64,0)
    else if(name!=='array')assert.equal(t.offset,+name)
  }
  assert.ok(t.work==='http' && t.workers===4 && t.clients===8 && t.layout==='paired' && t.warm_s===2 && t.seconds>=seconds-.001)
  assert.ok(t.p99_us>0 && t.p999_us>=t.p99_us && t.slowest_client_ops>0 &&
    t.slowest_client_ops*8<=t.operations && t.operations<=t.fastest_client_ops*8 && t.rss_end_MiB>0)
  assert.ok(near(t.body_gbps,t.ops_s*1048576*8e-9) && near(t.ops_s*t.seconds,t.operations))
  assert.ok(t.cpu_s>=t.server_user_s && t.server_user_s>0 && t.client_cpu_s>=t.client_user_s && t.client_user_s>0)
  assert.ok(near(t.cpu_us_op*t.operations/1e6,t.cpu_s) && near(t.client_us_op*t.operations/1e6,t.client_cpu_s))
}
for(const t of data)check(t,4)
for(const t of diagnostics)check(t,perf?8:4)
const rows=['# Ordinary HTTP sends','',
  'Eight rounds per source. Each source runs once at each position and follows each other source once within rounds. The same four logical CPUs host the server and eight verifying clients. Throughput counts the 1 MiB body. CPU is µs per verified response. Each trial follows two seconds of warm-up.','',
  'The table reports medians and the rate range over four-second trials. The last two columns compare each source with the ordinary Rill array within each round. A positive throughput change means a faster transfer. Negative system CPU means less server kernel time per response.','']
function table(header){
  rows.push('| '+header.join(' | ')+' |','|---|'+header.slice(1).map(()=>'---:|').join(''))
}
function row(...values){rows.push('| '+values.join(' | ')+' |')}
const group=name=>data.filter(t=>t.placement===name)
const base=group('array')
const kernel=t=>1e6*(t.cpu_s-t.server_user_s)/t.operations
table(['Source','Gbit/s','Range','Over 80','Server µs','System µs','Client µs','p99 µs','Progress','RSS MiB','Rate change','System change'])
for(const name of sources){
  const a=group(name)
  assert.deepEqual(a.map(t=>t.run),[1,2,3,4,5,6,7,8])
  assert.equal(new Set(a.map(t=>data.indexOf(t)%8)).size,8)
  const median=(fn,p=2)=>{
    const v=a.map(fn).sort((x,y)=>x-y)
    assert.ok(v.every(Number.isFinite))
    return ((v[3]+v[4])/2).toFixed(p)
  }
  const relative=fn=>name==='array'?'—':median((t,i)=>100*(fn(t)/fn(base[i])-1))+'%'
  const rates=a.map(t=>t.body_gbps)
  row(title(name),median(t=>t.body_gbps),Math.min(...rates).toFixed(2)+'–'+Math.max(...rates).toFixed(2),
    rates.filter(v=>v>80).length+'/8',median(t=>t.cpu_us_op),median(kernel),median(t=>t.client_us_op),
    median(t=>t.p99_us,0),median(t=>100*t.slowest_client_ops/t.fastest_client_ops,1)+'%',median(t=>t.rss_end_MiB),
    relative(t=>t.body_gbps),relative(kernel))
}
rows.push('','## Separate socket diagnostics','',
  'Offsets are the start of the entire response modulo 4,096. The tracer samples sendto on all server threads for 0.8 seconds. All captured calls must use MSG_NOSIGNAL. An initial send requests all 1,048,660 bytes. A continuation requests a smaller remainder. Tracing changes timing.','')
table(['Source','Traced offset','Initial','Full initial','Continuation','Partial','Failed'])
for(const [i,t] of calls.entries()){
  const name=t.placement
  assert.ok(Object.values(t).slice(1).every(x=>Number.isSafeInteger(x)&&x>=0))
  assert.ok(t.initial>100 && t.full<=t.initial && t.full+t.partial+t.failed>=t.initial &&
    t.full+t.partial+t.failed<=t.initial+t.continuations && t.offset<4096)
  if(!peer(name))assert.equal(t.offset,diagnostics[i].offset)
  row(title(name),t.offset,t.initial,t.full,t.continuations,t.partial,t.failed)
}
if(perf){
  rows.push('','## CPU samples','',
    'Each process was sampled at 997 Hz for three seconds before tracing. Shares use all CPU samples for that process. Sendto requires a matching kernel stack frame. The last column shows the most frequent kernel instruction symbol in the server.','')
  table(['Source','Server samples','Kernel','Sendto','Client samples','Client kernel','Top server kernel symbol'])
  for(const t of [...cpu,...leaves]){
    assert.ok(sources.includes(t.placement) && t.work==='http' && ['server','client'].includes(t.process))
    assert.ok(['user','kernel','unknown'].includes(t.domain) && t.samples>0 && Number.isSafeInteger(t.samples))
  }
  for(const name of sources){
    const count=(side,select=()=>true)=>cpu.filter(t=>t.placement===name&&t.process===side&&select(t)).reduce((n,t)=>n+t.samples,0)
    const server=count('server'), client=count('client')
    assert.ok(server>200 && client>200)
    const top=leaves.filter(t=>t.placement===name&&t.process==='server'&&t.domain==='kernel').sort((a,b)=>b.samples-a.samples)[0]
    const share=(n,all)=>(100*n/all).toFixed(1)+'%'
    const system=t=>t.domain==='kernel'
    row(title(name),server,share(count('server',system),server),share(count('server',t=>system(t)&&t.category==='sendto'),server),
      client,share(count('client',system),client),top?'`'+top.symbol+'` ('+share(top.samples,server)+')':'—')
  }
}else{
  assert.equal(cpu.length+leaves.length,0)
  rows.push('','No perf samples on this host.')
}
writeFileSync(join(dir,'summary.md'),rows.join('\n')+'\n')
