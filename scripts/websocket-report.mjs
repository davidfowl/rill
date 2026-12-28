import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=file=>readFileSync(join(dir,file),'utf8').trim()
const manifest=read('manifest.txt').split('\n')
assert.match(manifest[0],/^baseline=[0-9a-f]{40} candidate=[0-9a-f]{40} client=\d+,\d+ server=\d+,\d+$/)
assert.equal(new Set(manifest[0].split('client=')[1].split(/,| server=/)).size,4)
assert.equal(manifest[1],'compiler=NativeAOT gc=server wheel=1 finish=1 rounds=4 warm=2 seconds=4')
function csv(file){
  const [header,...lines]=read(file).split('\n')
  const keys=header.split(',')
  return lines.map(l=>{
    const cells=l.split(',')
    assert.equal(cells.length,keys.length)
    return Object.fromEntries(keys.map((k,i)=>[k,cells[i]!=='' && Number.isFinite(+cells[i])?+cells[i]:cells[i]]))
  })
}
const pressure=csv('pressure.csv'),resident=csv('resident.csv')
assert.equal(pressure.length,16)
assert.equal(resident.length,24)
function median(a,f,d=2){
  const sorted=a.map(f).sort((a,b)=>a-b)
  assert.ok(sorted.every(Number.isFinite))
  return ((sorted[1]+sorted[2])/2).toFixed(d)
}
function group(rows,profile,select){
  const a=rows.filter(r=>r.profile===profile && select(r))
  assert.deepEqual(a.map(t=>t.run),[1,2,3,4])
  return a
}
const results=[]
for(const profile of ['baseline','candidate']){
  const sat=group(pressure,profile,t=>t.rate===0)
  const paced=group(pressure,profile,t=>t.rate===300000)
  for(const t of [...sat,...paced]){
    assert.ok(t.engine==='aot' && t.workers===2 && t.senders===2 && t.clients===4096 &&
      t.expired===4 && t.idle_ms===3000 && t.masks==='buffer' && t.ordering==='shuffle' &&
      t.completions==='fifo' && t.window===16 && t.least>0 &&
      t.least*4092<=t.updates && t.most*4092>=t.updates)
    assert.ok(t.seconds>=3.999 && Math.abs(t.updates_s*t.seconds-t.updates)<0.001 &&
      Math.abs(t.cpu_s*1e6/t.updates-t.cpu_us_update)<0.001 && t.cpu_s>=t.server_user_s &&
      t.client_cores>0 && t.server_user_s>0 && t.p99_us>0 && t.p999_us>=t.p99_us)
    if(t.rate===0) assert.ok(t.pacing==='unpaced' && t.refill===1)
    else assert.ok(t.pacing==='pooled-batch' && t.refill===8 && t.updates===1200000 &&
      t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us) &&
      t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
      t.dispatch_by_end-t.verified_by_end<=32)
  }
  let idle
  for(const n of [1,1024,4096]){
    idle=group(resident,profile,t=>t.connections===n)
    for(const t of idle) assert.ok(t.runtime==='aot' && t.workers===2 && t.idle_ms===300000 &&
      t.rss_KiB>=t.pss_KiB && t.pss_KiB>=t.private_KiB && t.private_KiB>0)
  }
  results.push([profile,median(sat,t=>t.updates_s/1000),median(sat,t=>t.cpu_us_update),
    median(sat,t=>t.server_user_s*1e6/t.updates),median(sat,t=>t.client_us_update),
    median(sat,t=>t.p99_us,0),median(sat,t=>100*t.least/t.most,1)+'%',
    median(paced,t=>t.verified_by_end/4000,3),median(paced,t=>t.scheduled_p99_us,0),
    median(idle,t=>t.rss_KiB/1024)])
}
const lines=['# C# WebSocket counter comparison','',
  'Four rounds with alternating order, two server workers and two client senders on separate CPU pairs. Each number is a median. Saturation measures from dispatch, including masking and verification. The separate 300K/s trial measures from scheduled arrival and counts verified replies before the four-second cutoff. Idle RSS covers the entire server process at 4,096 connections.','',
  '| Build | Saturated k/s | Server µs/update | Server user µs/update | Client µs/update | Send p99 µs | Progress | Paced k/s | Scheduled p99 µs | Idle MiB |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|',
  ...results.map(r=>'| '+r.join(' | ')+' |')]
writeFileSync(join(dir,'summary.md'),lines.join('\n')+'\n')
