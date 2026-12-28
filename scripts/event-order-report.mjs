import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,near,median,table} from './trial-tables.mjs'
import {rill,config,target,checkTrial,checkTasks,kernel,rate,latency,switches} from './reply-checks.mjs'

const dir=process.argv[2], {revision,cpu}=config(dir,false)
const manifest=lines(dir,'manifest.txt')
const old='2f97073cd6f8190096075e3c3e3565e3fc821874'
const spans=manifest.includes('pointer='+old)
const builds=spans?['pointer','span']:['forward','reverse']
const [a,b]=builds
const pressure=read(dir,'pressure'), tasks=read(dir,'tasks'), network=read(dir,'network')
const modes=['rolling','split','http','three','tail','shared','redis','two']
const net=t=>['http','redis'].includes(t.mode)
const key=t=>[t.profile,t.mode,t.run].join('/')
const expected=[]
for(let run=1;run<=4;run++) for(let i=0;i<8;i++) {
  const j=(i+3*run-3)%8
  for(let k=0;k<2;k++) expected.push({profile:builds[(j+run-1+k)%2],mode:modes[j],run})
}
assert.deepEqual(network.map(key),expected.filter(net).map(key))
assert.deepEqual(pressure.map(key),expected.filter(t=>!net(t)).map(key))
assert.deepEqual(tasks.map(key),pressure.filter(t=>t.workers===1).flatMap(t=>[key(t),key(t)]))
for(const t of pressure) {
  assert.equal(t.engine,rill)
  checkTrial(t,t.mode==='rolling'?'single':t.mode==='tail'?'tail':'fifo')
  if(t.workers===1) checkTasks(tasks.filter(x=>key(t)===key(x)),cpu)
}
for(const t of network) {
  const http=t.mode==='http'
  assert.equal(t.runtime,rill)
  assert.equal(t.work,t.mode)
  assert.equal(t.layout,'paired')
  assert.equal(t.primer,0)
  assert.equal(t.clients,http?8:24)
  assert.ok(t.workers===4 && t.warm_s===2 && t.seconds>=4 && t.slowest_client_ops>0 &&
    t.operations>=t.slowest_client_ops*t.clients && t.operations<=t.fastest_client_ops*t.clients &&
    t.cpu_s>0 && t.client_cpu_s>0 && t.rss_end_MiB>0 && t.p99_us>=t.p50_us)
  if(!http) assert.equal(t.operations%16,0)
  near(t.ops_s,t.operations/t.seconds)
  near(t.body_gbps,t.ops_s*(http?1048576:64)*8e-9)
  near(t.cpu_us_op,t.cpu_s*1e6/t.operations)
  near(t.client_us_op,t.client_cpu_s*1e6/t.operations)
  near(t.cpu_cores,t.cpu_s/t.seconds)
  near(t.client_cores,t.client_cpu_s/t.seconds)
}
const out=[spans?'# Spans at the native boundary':'# Publication within an epoll batch','',
  '[Measured revision](https://github.com/davidfowl/rill/commit/'+revision+') · [Builds](manifest.txt) · [WebSocket](pressure.csv) · [Task snapshots](tasks.csv) · [HTTP and Redis](network.csv)','',
  spans?'The pointer build uses [the earlier revision](https://github.com/davidfowl/rill/commit/'+old+'). Both versions use the original forward scheduler.':'The reverse build changes only how the worker visits the events returned from one poll. Neither build reorders work already queued.','',
  'Four alternating pairs per workload. Each row reports medians. CPU includes user and system time. All 4,092 active sessions progressed and four silent sessions expired in every WebSocket trial.','',
  '## Saturation on one server CPU','',
  'Two senders have 24 slots each. Three senders have 16 each. Rolling refills one slot after each reply. The other cases refill whole groups. Tail checks the final position first. Switches count all voluntary client switches per thousand replies. Progress divides minimum by maximum session count.','']
const rows=(mode,profile)=>(net({mode})?network:pressure).filter(t=>t.mode===mode&&t.profile===profile)
function each(list,emit) {
  for(const m of list) for(const p of builds) {
    const group=rows(m,p)
    assert.deepEqual(group.map(t=>t.run),[1,2,3,4])
    emit(m,p,(f,n=2)=>median(group,f).toFixed(n),group)
  }
}
let row=table(out,'Read','Server','k/s','Server µs','Kernel µs','Client µs','Switches/1K','Reply p99 µs','Progress')
each(['rolling','two','three','tail'],(m,p,v)=>row(m,p,v(rate),v(t=>t.cpu_us_update),v(kernel),
  v(t=>t.client_us_update),v(switches,1),v(latency,0),v(t=>100*t.least/t.most,1)+'%'))
out.push('','## Scheduled FIFO at 315K updates/s','',
  'Split uses two sender CPUs and two server CPUs. Shared pairs four workers with four senders. Rate counts replies verified by cutoff. A pass requires over 300K/s, less than 4.5 µs server CPU and scheduled p99 under 500 µs together. All latency columns are µs.','')
row=table(out,'Layout','Server','k/s','Server µs','Client µs','Dispatch p99','Reply p99','Scheduled p99','Passes')
each(['split','shared'],(m,p,v,g)=>row(m,p,v(rate,3),v(t=>t.cpu_us_update),v(t=>t.client_us_update),
  v(t=>t.dispatch_p99_us,0),v(t=>t.p99_us,0),v(latency,0),g.filter(target).length+'/4'))
out.push('','## Ordinary 1 MiB HTTP and pipelined Redis','',
  'Rates are body Gbit/s or millions of verified GETs/s. Four workers share CPUs with the client. CPU is µs per response or GET. Redis latency covers a group of 16.','')
const netRate=t=>t.mode==='http'?t.body_gbps:t.ops_s/1e6
row=table(out,'Workload','Server','Rate','Server CPU','Client CPU','p99 µs','Rate passes')
each(['http','redis'],(m,p,v,g)=>row(m,p,v(netRate,3),v(t=>t.cpu_us_op,3),v(t=>t.client_us_op,3),
  v(t=>t.p99_us,0),g.filter(t=>netRate(t)>(m==='http'?80:4)).length+'/4'))
out.push('','## Strict improvements in four pairs','',
  'Counts compare '+b+' with '+a+' in the same round. Scheduled rate uses the four-second cutoff.','')
row=table(out,'Workload','Higher rate','Lower server CPU','Lower client CPU','Lower p99')
for(const m of modes) {
  const before=rows(m,a), after=rows(m,b)
  const better=f=>after.filter((t,i)=>f(t)<f(before[i])).length
  row(m,better(t=>-(net(t)?netRate(t):rate(t))),better(t=>t.cpu_us_update??t.cpu_us_op),
    better(t=>t.client_us_update??t.client_us_op),better(latency))
}
if (spans) {
  out.push('','## Native AOT and separate allocation controls','',
    'Sizes are bytes from the Native AOT symbols. An absent symbol can be inlined. Allocation counts use separate JIT processes with two Server GC workers, eight clients and a positive control per worker.','')
  row=table(out,'Build','Executable','recv','send','Epoll.Wait','Epoll.WaitNative','HTTP B','Redis B','WS B')
  for(const p of builds) {
    const sizes=new Map(lines(dir,p+'.sizes').map(l=>{
      const [addr,size,name]=l.split(' ')
      assert.ok(/^[a-f0-9]+$/.test(addr)&&/^[a-f0-9]+$/.test(size)&&parseInt(size,16)>0)
      return [name,parseInt(size,16)]
    }))
    const asm=lines(dir,p+'.asm')
    assert.ok(sizes.size>=3 && [...sizes.keys()].every(s=>asm.includes(s)))
    const file=manifest.find(l=>l.startsWith(p+'/artifacts/peers/aot-speed/RillAot '))
    const bytes=Number(file?.split(' ')[1])
    assert.ok(bytes>0)
    const alloc=lines(dir,p+'.alloc').map(l=>l.split(','))
    assert.deepEqual(alloc.map(l=>l[1]),['http','redis','ws'])
    const total=alloc.map(l=>{
      assert.equal(l.length,12)
      assert.ok(+l[0]===1 && +l[2]===2 && +l[3]===8 && +l[5]>0 && +l[6]>0 && +l[7]>0 &&
        +l[10]>=4096 && +l[11]>=4096 && +l[8]>=0 && +l[9]>=0)
      return +l[8]+ +l[9]
    })
    const size=name=>sizes.get('Rill_Rill_'+name)??'—'
    row('['+p+']('+p+'.asm)',bytes,size('Native__recv'),size('Native__send'),size('Poller_Epoll__Wait'),size('Poller_Epoll__WaitNative'),...total)
  }
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
