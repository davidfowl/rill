import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=file=>readFileSync(join(dir,file),'utf8').trim()
const manifest=read('manifest.txt').split('\n')
assert.match(manifest[0],/^baseline=[0-9a-f]{40} candidate=[0-9a-f]{40} cpus=\d+,\d+,\d+,\d+$/)
assert.equal(new Set(manifest[0].split('cpus=')[1].split(',')).size,4)
assert.equal(manifest[1],'compiler=NativeAOT gc=server wheel=1 finish=1 rounds=4 warm=2 seconds=4')
function csv(file,count){
  const [header,...rows]=read(file+'.csv').split('\n')
  const keys=header.split(',')
  assert.equal(rows.length,count,file)
  return rows.map(row=>{
    const fields=row.split(',')
    assert.equal(fields.length,keys.length,row)
    return Object.fromEntries(keys.map((k,i)=>[k,fields[i]!=='' && Number.isFinite(+fields[i])?+fields[i]:fields[i]]))
  })
}
const extended=read('callback.csv').includes(',ping0,')
const callbacks=csv('callback',extended?336:216),pressure=csv('pressure',24),idle=csv('resident',24),gc=csv('gc',48)
const profiles=['baseline','candidate']
function trials(rows,profile,select,count=4){
  const selected=rows.filter(r=>r.profile===profile && select(r))
  assert.deepEqual(selected.map(r=>r.run),Array.from({length:count},(_,i)=>i+1))
  return selected
}
function median(rows,metric,digits=2){
  const a=rows.map(metric).sort((a,b)=>a-b)
  assert.ok(a.length && a.every(Number.isFinite))
  return ((a[Math.floor((a.length-1)/2)]+a[Math.floor(a.length/2)])/2).toFixed(digits)
}
const sum=(rows,f)=>rows.reduce((a,r)=>a+f(r),0)
const table=(header,rows)=>['| '+header.join(' | ')+' |','|---'+'|---:'.repeat(header.length-1)+'|',
  ...rows.map(row=>'| '+row.join(' | ')+' |'),'']
const probe=[]
for(const mode of ['jit','aot']){
  const short=extended?['ping0','ping8','ping','ping125','binary16','text16']:['ping']
  for(const work of ['state',...short,'binary125','text125','binary4096','ascii4096','utf8','fragmented','deflate']){
    const pair=profiles.map(p=>trials(callbacks,p,t=>t.mode===mode && t.work===work,6))
    for(const t of pair.flat()) assert.ok(t.frequency>0 && t.ticks>0 && t.rounds===pair[0][0].rounds &&
      t.allocated_B>=0 && Math.abs(t.ns_message*t.rounds-t.ticks*1e9/t.frequency)<0.01)
    const [old,next]=pair.map(rows=>median(rows,t=>t.ns_message))
    const wins=pair[1].filter((r,i)=>r.ns_message<pair[0][i].ns_message).length
    probe.push([mode,work,old,next,((next/old-1)*100).toFixed(1)+'%',wins+'/6',
      ...pair.map(rows=>sum(rows,t=>t.allocated_B))])
  }
}
const speed=[],memory=[],managed=[]
for(const p of profiles){
  const [sat,pace,diag]=['saturated','paced','diagnostic'].map(w=>trials(pressure,p,t=>t.work===w))
  for(const t of [...sat,...pace,...diag]){
    assert.ok(t.engine==='aot' && t.workers===4 && t.senders===4 && t.clients===4096 &&
      t.expired===4 && t.idle_ms===3000 && t.masks==='buffer' && t.ordering==='paired' &&
      t.completions==='fifo' && t.window===16 && t.least>0 &&
      t.least*4092<=t.updates && t.most*4092>=t.updates)
    assert.ok(t.seconds>=3.999 && Math.abs(t.updates_s*t.seconds-t.updates)<0.001 &&
      Math.abs(t.cpu_s*1e6/t.updates-t.cpu_us_update)<0.001 && t.cpu_s+0.02>=t.server_user_s &&
      t.client_cores>0 && t.server_user_s>0 && t.p99_us>0 && t.p999_us>=t.p99_us)
    if(t.work==='paced') assert.ok(t.rate===315000 && t.pacing==='pooled-batch' && t.refill===16 &&
      t.updates===1260000 && t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us) &&
      t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
      t.dispatch_by_end-t.verified_by_end<=64)
    else assert.ok(t.rate===0 && t.pacing==='unpaced' && t.refill===1)
  }
  const wins=metric=>sat.filter((r,i)=>metric(r)>metric(trials(pressure,
    p==='baseline'?'candidate':'baseline',t=>t.work==='saturated')[i])).length
  speed.push([p,median(sat,t=>t.updates_s/1000),wins(t=>t.updates_s)+'/4',
    median(sat,t=>t.cpu_us_update),median(sat,t=>t.server_user_s*1e6/t.updates),
    median(sat,t=>(t.cpu_s-t.server_user_s)*1e6/t.updates),median(sat,t=>t.client_us_update),
    median(sat,t=>t.p99_us,1),median(sat,t=>t.p999_us,1),
    median(pace,t=>t.verified_by_end/4000,3),median(pace,t=>t.scheduled_p99_us,1)])
  for(const n of [1,1024,4096]){
    const rows=trials(idle,p,t=>t.connections===n)
    for(const t of rows) assert.ok(t.runtime==='aot' && t.workers===4 && t.idle_ms===300000 &&
      t.rss_KiB>=t.pss_KiB && t.pss_KiB>=t.private_KiB && t.private_KiB>0)
    memory.push([p,n,...['rss','pss','private','anonymous','crypto_mapping'].map(k=>median(rows,t=>t[k+'_KiB']/1024,3))])
  }
  let prev
  for(const phase of ['init','blank','ready','admitted','warm','verified']){
    const rows=trials(gc,p,t=>t.phase===phase)
    for(const t of rows) assert.ok(t.control_B>=4096 && t.heap_B>0 && t.rss_B>0 && t.peak_working_set_B>0)
    if(prev){
      const counters=['allocated_B','gen0','gen1','gen2','pause_ticks']
      const total=counters.map(k=>{
        const diff=rows.map((t,i)=>t[k]-prev[i][k])
        assert.ok(diff.every(v=>Number.isInteger(v) && v>=0))
        return sum(diff,t=>t)
      })
      const operations=phase==='verified'?sum(diag,r=>r.updates):phase==='admitted'?4096*4:0
      managed.push([p,phase,operations||'–',total[0],operations?(total[0]/operations).toFixed(4):'–',
        total.slice(1,4).join('/'),total[4]/10,median(rows,r=>r.heap_B/1024,1),median(rows,r=>r.rss_B/1048576,3)])
    }
    prev=rows
  }
}
const lines=['# C# WebSocket costs','',
  'Both servers use the same NativeAOT host, Server GC, hierarchical wheel and four CPUs shared with the generator. Median of four alternating pairs. CPU and send latency are from saturation. The last two columns use a separate 315k/s schedule and count verifications by the deadline.','',
  ...table(['Build','k/s','Throughput wins','Server µs','User µs','System µs','Client µs','p99 µs','p99.9 µs','Paced k/s','Scheduled p99 µs'],speed),
  '## Idle process memory','',
  'Median Linux smaps totals in MiB with five-minute idle deadlines. Crypto is a subset of RSS.','',
  ...table(['Build','Sessions','RSS','PSS','Private','Anonymous','Crypto'],memory),
  '## Server GC diagnostics','',
  'The four diagnostic runs use a separate server process per run. Counters are summed changes since the previous checkpoint. Admission includes upgrades and first replies. The final interval covers the timed updates and verified tail. Heap estimates and RSS are medians at the end of each interval. No forced collections.','',
  ...table(['Build','End','Count','Allocated B','B/count','Gen 0/1/2','Pause µs','Heap KiB','RSS MiB'],managed),
  'The first two intervals have no traffic. After the final reading a 4 KiB array registered '+Math.min(...gc.map(t=>t.control_B))+' to '+Math.max(...gc.map(t=>t.control_B))+' allocated bytes.','',
  '## Isolated callback cost','',
  'Median ns per verified message over six pairs, including reply checks, write completion and deadline renewal. Negative change means less time. Allocation columns sum timed bytes on the calling thread. No TCP or poller in these rows.','',
  ...table(['Compiler','Case','Baseline ns','Candidate ns','Change','Candidate wins','Baseline B','Candidate B'],probe)]
writeFileSync(join(dir,'summary.md'),lines.join('\n'))
