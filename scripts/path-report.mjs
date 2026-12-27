// Fail closed if a trial or a scheduled probe is missing.
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2] ?? 'artifacts/paths'
function read(name) {
  const [head,...lines]=readFileSync(join(dir,name+'.csv'),'utf8').trim().split(/\r?\n/)
  const keys=head.split(',')
  return lines.map(line=>{
    const vals=line.split(',')
    assert.equal(keys.length,vals.length,line)
    return Object.fromEntries(keys.map((k,i)=>{
      if (k==='runtime'||k==='work') return [k,vals[i]]
      assert(vals[i] && Number.isFinite(+vals[i]),line)
      return [k,+vals[i]]
    }))
  })
}
const trials=read('network')
const mixed=read('mixed')
const rounds=Number(process.argv[3] ?? Math.max(...trials.map(r=>r.run)))
const runs=Array.from({length:rounds},(_,i)=>i+1)
const paths={rill:'Rill · buffer',bulk:'Rill · buffer · bulk',shared:'Rill · shared','shared-bulk':'Rill · shared · bulk',tokio:'Tokio · buffer','tokio-shared':'Tokio · shared'}
const controls={rill:'Rill',tokio:'Tokio'}
if(trials.some(r=>r.runtime==='previous')) controls.previous='Rill 0.4'
assert(rounds>0)
assert.equal(trials.length,(6+2*Object.keys(controls).length)*rounds)
assert.equal(mixed.length,6*rounds)
const median=list=>{
  const x=[...list].sort((a,b)=>a-b)
  return (x[(x.length-1)>>1]+x[x.length>>1])/2
}
const f=(n,d=2)=>n.toFixed(d)
const sections=[]
const warmup=trials[0].warm_s
const md=['# Rill and Tokio on native TCP','',
  rounds+' trials per case on Linux x64 with two workers. Each fresh server warms up for '+warmup+' seconds. Rill uses Server GC and the Balanced scheduler. Values are medians except for ranges and total late responses.','',
  'Buffer sends ordinary immutable bytes. Shared uses Linux memfd and sendfile on both runtimes. The Rill default quantum is 64 KiB. Bulk sets it to 512 KiB. At low queue depth each turn can use four times the quantum.','']
const titles={http:'1 MiB HTTP object',mixed:'Downloads with 1,000 small requests/s',redis:'Pipelines of 16 GETs',ws:'1,024 stateful WebSockets'}
for (const work of Object.keys(titles)) {
  const load=work==='mixed'?mixed:trials.filter(r=>r.work===work)
  const names=work==='http'||work==='mixed'?paths:controls
  const duration=Math.floor(load[0].seconds)
  assert(duration>0 && load.length===Object.keys(names).length*rounds)
  const rate=work==='redis'?'M GET/s':work==='ws'?'updates/s':'Gbit/s'
  const header=work==='mixed'
    ? ['Implementation',rate,'Range','CPU cores','Object p99 ms','Probe RTT p99 ms','Scheduled p99 ms','Scheduled p99.9 ms','Probes ≥50 ms']
    : ['Implementation',rate,'Range','CPU µs/op','p99 ms','p99.9 ms','End RSS MiB','Responses ≥50 ms']
  const rows=[]
  for(const [id,label] of Object.entries(names)) {
    const group=load.filter(t=>t.runtime===id)
    assert.deepEqual(group.map(t=>t.run),runs)
    const rates=group.map(t=>{
      assert(t.workers===2 && Math.floor(t.seconds)===duration && t.cpu_s>0 && t.rss_end_MiB>0)
      if(work==='mixed') {
        assert.equal(t.probes,1000*duration)
        assert(t.downloads>0 && t.slowest>0 && t.fastest>=t.slowest)
        assert(t.probe_rtt_p99_us<=t.probe_p99_us && t.probe_p99_us<=t.probe_p999_us && t.probe_p999_us<=t.probe_max_us)
        assert(Math.abs(t.downloads*1048576*8e-9/t.seconds-t.body_gbps)<1e-6)
        t.cpu_cores=t.cpu_s/t.seconds
        return t.body_gbps
      }
      assert.equal(t.warm_s,warmup)
      assert(t.p50_us<=t.p99_us && t.p99_us<=t.p999_us && t.p999_us<=t.max_us)
      assert(t.operations>0 && t.slowest_client_ops>0 && t.slowest_client_ops<=t.fastest_client_ops)
      assert(Math.abs(t.operations*t.cpu_us_op-t.cpu_s*1e6)<1e-5)
      assert.equal(t.clients,{http:8,redis:24,ws:1024}[work])
      if(work==='ws') assert.equal(t.operations,2560*duration)
      if(work==='redis') assert.equal(t.operations%16,0)
      return work==='http'?t.body_gbps:t.ops_s/(work==='redis'?1e6:1)
    })
    const med=k=>median(group.map(t=>t[k]))
    const ms=k=>f(med(k)/1000,3)
    const cells=[label,f(median(rates)),f(Math.min(...rates))+'–'+f(Math.max(...rates))]
    if(work==='mixed') cells.push(f(med('cpu_cores'),3),ms('download_p99_us'),ms('probe_rtt_p99_us'),ms('probe_p99_us'),ms('probe_p999_us'))
    else cells.push(f(med('cpu_us_op'),3),ms('p99_us'),ms('p999_us'),f(med('rss_end_MiB')))
    cells.push(group.reduce((a,t)=>a+t.miss_50ms,0))
    rows.push(cells)
  }
  sections.push({title:titles[work],header,rows,duration})
  md.push('## '+titles[work],'',duration+' measured seconds per trial.','',
    '| '+header.join(' | ')+' |','|---|'+'---:|'.repeat(header.length-1),
    ...rows.map(cells=>'| '+cells.join(' | ')+' |'),'')
}
md.push('In the mixed workload eight clients continuously download and verify the full response while four more request a two-byte body every four milliseconds, staggered by one millisecond. Scheduled latency includes client wake-up and any backlog. RTT starts right before sending. CPU cores include both types of work.','',
  'Cache latency covers each 16-command pipeline. WebSocket load is paced at 2,560 updates/s with 128 active clients and 896 dormant ones. The client rechecks every session. All clients share the host CPU quota with the server. These results measure implementations on one machine, including runtime and kernel costs.')
writeFileSync(join(dir,'summary.md'),md.join('\n')+'\n')
console.log(md.join('\n'))
