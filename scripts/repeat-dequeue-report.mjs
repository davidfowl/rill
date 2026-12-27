// Validate the paired WebSocket repeat against the original two builds.
import { readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const [header,...lines]=readFileSync(join(dir,'repeat.csv'),'utf8').trim().split('\n')
const fields=header.split(',')
const data=lines.map(line=>{
  const v=line.split(',')
  assert.equal(v.length,fields.length)
  return Object.fromEntries(fields.map((k,i)=>[k,v[i]===''?null:isFinite(+v[i])?+v[i]:v[i]]))
})
assert.equal(data.length,32)
let index=0
for(let run=1;run<=8;run++){
  for(const rate of Math.floor((run-1)/2)%2?[300000,0]:[0,300000]){
    const forward=(run+rate/300000)%2===1
    for(const profile of forward?['baseline','candidate']:['candidate','baseline']){
      const t=data[index++]
      assert.ok(t.profile===profile && t.engine==='match-aot-speed-wheel' && t.run===run && t.rate===rate)
      assert.ok(t.workers===4 && t.senders===4 && t.window===16 && t.refill===1 && t.clients===4096 &&
        t.masks==='buffer' && t.ordering==='paired' && t.completions==='fifo' && t.read_probes===0 &&
        t.idle_ms===3000 && t.expired===4 && t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates)
      assert.ok(t.seconds>=3.999 && Math.abs(t.updates_s*t.seconds-t.updates)<.001 &&
        t.server_user_s>0 && t.cpu_s>=t.server_user_s && t.client_us_update>0 &&
        Math.abs(t.cpu_us_update*t.updates/1e6-t.cpu_s)<.001 && t.p999_us>=t.p99_us && t.p99_us>0)
      if(rate===0) assert.ok(t.pacing==='unpaced' && t.scheduled_p99_us===null)
      else assert.ok(t.pacing==='fixed' && t.updates===1200000 && t.verified_by_end>0 &&
        t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end-t.verified_by_end<=64 &&
        t.dispatch_by_end<=t.updates && t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us) &&
        t.scheduled_miss_500us<=t.updates && t.scheduled_miss_500us>=t.dispatch_miss_500us)
    }
  }
}
const out=['# Repeating the x64 dequeue comparison','',
  'Eight rounds per load, two fresh servers per round. Order alternates across rounds and loads. Each cell is a median. Wins count strict improvements by the candidate within rounds. Negative paired change favors the candidate for CPU and latency.','']
function median(a) {
  const b=a.slice().sort((x,y)=>x-y)
  return (b[3]+b[4])/2
}
for(const rate of [0,300000]){
  const group=name=>data.filter(t=>t.profile===name && t.rate===rate)
  const a=group('baseline'),b=group('candidate')
  out.push(rate?'## 300K scheduled arrivals/s':'## Saturation','',
    '| Measurement | Original | Candidate | Wins | Median paired change |','|---|---:|---:|---:|---:|')
  function row(label,f,larger=false){
    const x=a.map(f),y=b.map(f)
    const deltas=x.map((v,i)=>100*(y[i]/v-1))
    const wins=deltas.filter(d=>larger?d>0:d<0).length
    assert.ok(deltas.every(Number.isFinite))
    out.push('| '+[label,median(x).toFixed(3),median(y).toFixed(3),wins+'/8',median(deltas).toFixed(2)+'%'].join(' | ')+' |')
  }
  row(rate?'Verified by cutoff, k/s':'Verified k/s',t=>rate?t.verified_by_end/4000:t.updates_s/1000,true)
  row('Server µs/update',t=>t.cpu_us_update)
  row('Server user µs/update',t=>t.server_user_s*1e6/t.updates)
  row('Client µs/update',t=>t.client_us_update)
  row('Send p99 µs',t=>t.p99_us)
  if(rate){
    row('Dispatch p99 ms',t=>t.dispatch_p99_us/1000)
    row('Scheduled p99 ms',t=>t.scheduled_p99_us/1000)
  }
  out.push('')
}
writeFileSync(join(dir,'repeat.md'),out.join('\n'))
