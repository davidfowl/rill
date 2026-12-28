import {existsSync,readFileSync,writeFileSync} from 'node:fs'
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
for(const name of ['echo','reverse']){
  if(!existsSync(join(dir,name+'.csv'))) continue
  const runs=csv(name,40),points=csv(name+'-gc',240)
  const results=[]
  for(const work of ['ping','binary','ascii','utf8','deflate']){
    for(const p of profiles){
      const rows=trials(runs,p,t=>t.work===work)
      for(const r of rows){
        assert.ok(r.seconds>=1.999 && r.messages>0 && r.messages%16===0 &&
          Math.abs(r.messages_s*r.seconds-r.messages)<0.01 && r.server_us>0 && r.client_us>0 &&
          r.p50_us>0 && r.p99_us>=r.p50_us && r.p999_us>=r.p99_us && r.max_us>=r.p999_us)
        assert.ok(r.wire_payload_B===(work==='ping'?16:work==='deflate'?rows[0].wire_payload_B:4096))
      }
      const times=['init','blank','ready','admitted','warm','verified'].map(phase=>
        trials(points,p,t=>t.work===work && t.phase===phase))
      for(const t of times.flat()) assert.ok(t.control_B>=4096 && t.heap_B>0 && t.rss_B>0)
      const total=(k,end=5,start=end-1)=>{
        const diff=times[end].map((t,i)=>t[k]-times[start][i][k])
        assert.ok(diff.every(n=>Number.isInteger(n) && n>=0))
        return sum(diff,t=>t)
      }
      results.push([work,p,median(rows,r=>r.messages_s/1000),median(rows,r=>r.server_us),
        median(rows,r=>r.client_us),median(rows,r=>r.p99_us,1),median(times[5],r=>r.rss_B/1048576,3),
        sum(rows,r=>r.messages),total('allocated_B',2,1),total('allocated_B',4,2),total('allocated_B'),
        ['gen0','gen1','gen2'].map(k=>total(k)).join('/'),total('pause_ticks')/10])
    }
  }
  lines.push(name==='echo'?'## TCP echo':'## TCP echo with CPU pairs swapped','',
    'Four alternating pairs. One sender and one server worker on separate CPU pairs, 16 persistent connections and a single outstanding request per connection. All replies are verified. Latency starts before frame encoding. CPU and RSS are process measurements. Message, allocation and GC counts sum four runs. Setup includes admission and warm-up. The last three columns cover steady traffic only.','',
    ...table(['Case','Build','k/s','Server µs','Client µs','p99 µs','RSS MiB','Messages','Blank B','Setup B','Timed B','Gen 0/1/2','Pause µs'],results))
}
if(existsSync(join(dir,'lifetime.csv'))){
  const records=csv('lifetime',24),results=[]
  for(const work of ['ascii','deflate']){
    for(const p of profiles){
      const rows=records.filter(t=>t.profile===p&&t.work===work)
      assert.deepEqual(rows.map(t=>t.phase),['init','blank','ready','first','fourth','closed'])
      const [,blank,ready,first,fourth,closed]=rows
      assert.equal(blank.allocated_B,ready.allocated_B)
      for(const t of rows) assert.ok(t.control_B>=4096 && t.cpu_ticks===ready.cpu_ticks &&
        t.rss_B>0 && t.heap_B>0 && t.cpu_ticks>0)
      const delta=k=>closed[k]-ready[k]
      results.push([work,p,(closed.cpu_ticks/10/16384).toFixed(1),
        (delta('allocated_B')/16384).toFixed(1),
        ...[first,fourth,closed].map(t=>(t.rss_B/1048576).toFixed(2)),
        (closed.heap_B/1048576).toFixed(2),['gen0','gen1','gen2'].map(delta).join('/'),delta('pause_ticks')/10000])
    }
  }
  lines.push('## Connection churn','',
    'One process per row. Four cohorts of 4,096 new echo connections, each upgraded, sent one 4 KiB text message, verified and closed. Server CPU and managed allocations per connection include close. RSS and managed heap estimates are in MiB. No forced GC.','',
    ...table(['Case','Build','CPU µs','Allocated B','First RSS','Fourth RSS','Closed RSS','Closed heap','Gen 0/1/2','Pause ms'],results))
}
if(existsSync(join(dir,'churn.csv'))){
  const rows=csv('churn',36),results=[]
  const phases=['ready','first','fourth','eighth','sixteenth','closed']
  for(const p of ['private','shared']){
    const observations=phases.map(phase=>trials(rows,p,t=>t.phase===phase,3))
    const first=observations[0],last=observations.at(-1)
    for(let i=0;i<3;i++){
      let prior=first[i]
      for(const phase of observations){
        const t=phase[i]
        assert.ok(t.cpu_ticks===prior.cpu_ticks && t.cpu_ticks>0 && t.heap_B>0 && t.rss_B>0 && t.control_B>=4096)
        assert.ok(t.peak_working_set_B>0)
        for(const k of ['allocated_B','gen0','gen1','gen2','pause_ticks'])
          assert.ok(t[k]>=prior[k])
        prior=t
      }
    }
    const delta=(k,scale=1,digits=0)=>median(last,t=>(t[k]-first[t.run-1][k])/scale,digits)
    results.push([p,median(last,t=>t.cpu_ticks/10/65536,1),delta('allocated_B',65536,1),
      ...observations.slice(1).map(rs=>median(rs,t=>t.rss_B/1048576,2)),
      median(last,t=>Math.max(...observations.map(rs=>rs[t.run-1].peak_working_set_B))/1048576,2),
      ['gen0','gen1','gen2'].map(k=>delta(k)).join('/'),delta('pause_ticks',10000,2)])
  }
  lines.push('## Compressed connection churn','',
    'This separate comparison isolates the input buffer change. Private uses one staging buffer per stream. Shared uses one per thread. Each stream has a private inflater in both versions. Three alternating pairs, each with 16 cohorts of 4,096 connections. See [churn host and binaries](churn.txt) for the hardware used in this run. Medians across processes. CPU and allocation per lifetime. RSS at the four live checkpoints, RSS after close and the highest reported peak working set are in MiB. Collections and pause time cover each run.','',
    ...table(['Buffer','CPU µs','Allocated B','1','4','8','16','Closed','Peak','Gen 0/1/2','Pause ms'],results))
}
writeFileSync(join(dir,'summary.md'),lines.join('\n'))
