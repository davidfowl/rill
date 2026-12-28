// Regenerate the archived diagnostic, including any nonzero readings.
// compare-jit-allocations.sh and ordinary CI independently require zero.
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=file=>readFileSync(join(dir,file),'utf8').trim().split('\n')
const manifest=read('manifest.txt')
assert.match(manifest[0],/^revision=[0-9a-f]{40} gc=server clients=8 workers=2 rounds=4$/)
assert.ok(manifest.some(s=>s.startsWith('Microsoft.NETCore.App 11.')))
const [header,...samples]=read('allocations.csv')
assert.equal(header,'readout,tiered,run,work,workers,clients,rounds,operations,read_B,written_B,worker0_B,worker1_B,control0_B,control1_B')
const trace=read('intervals.txt')
const modes=['timer1','worker1','timer0','worker0']
const workloads={
  http: [128,1024,41984,1073827840],
  redis:[4096,524288,11534336,37224448],
  ws:   [8192,65536,1441792,1179648]
}
const summaries=new Map(modes.map(k=>[k,{full:0,empty:0,short:0,gcs:0,positive:0}]))
const events=[]
for(let run=1;run<=4;run++)for(const k of [0,1,3,2]){
  const mode=modes[(run-1+k)%4], stats=summaries.get(mode)
  assert.equal(trace.shift(),'run='+run+' mode='+mode)
  for(const [work,counts] of Object.entries(workloads)){
    const [method,tiered,trial,operation,...rest]=samples.shift().split(',')
    assert.deepEqual([method,tiered,trial,operation],[mode.slice(0,-1),mode.at(-1),String(run),work])
    assert.equal(rest.length,10)
    assert.ok(rest.every(x=>/^\d+$/.test(x)))
    const data=rest.map(Number)
    assert.deepEqual(data.slice(0,6),[2,8,...counts])
    assert.ok(data[8]>=4096 && data[9]>=4096)
    stats.positive+=2
    assert.match(trace.shift(),new RegExp('^Allocation diagnostics for '+work+' on [.]NET 11[.]'))
    assert.equal(trace.shift(),'interval,rounds,worker0_B,worker1_B,gen0,gen1,gen2')
    for(let index=-1;index<=8;index++){
      const [tag,...record]=trace.shift().split(',')
      assert.equal(tag,index===-1?'original':String(index))
      assert.equal(record.length,6)
      assert.ok(record.every(x=>/^\d+$/.test(x) && Number.isSafeInteger(+x)))
      const [rounds,a,b,...gc]=record.map(Number)
      assert.equal(rounds,index===-1?counts[0]:index===0?0:counts[0]/8)
      if(index===-1)assert.deepEqual([a,b],data.slice(6,8))
      if(gc.some(n=>n>0))stats.gcs++
      if(a+b>0){
        stats[index===-1?'full':index===0?'empty':'short']++
        events.push('| '+[run,mode,work,tag,rounds,a,b].join(' | ')+' |')
      }
    }
  }
}
assert.equal(trace.length,0)
assert.equal(samples.length,0)
const lines=['# .NET 11 JIT worker allocation checks','',
  'Each mode starts four fresh processes. Each runs HTTP, Redis and WebSocket in that order with eight active connections and Server GC. Timer reads the counter from a scheduled callback. Worker reads between turns. The digit gives the DOTNET_TieredCompilation setting.','',
  'Counts below are intervals with a nonzero reading on either worker. Each mode has 12 full intervals, 12 empty controls and 96 shorter intervals. The last column counts successful deliberate allocations on individual workers.','',
  '| Mode | Full | Empty | Short | Intervals with GC | Positive controls |','|---|---:|---:|---:|---:|---:|']
for(const [mode,s] of summaries)lines.push('| '+[mode,s.full,s.empty,s.short,s.gcs,s.positive+'/24'].join(' | ')+' |')
if(events.length)lines.push('','## Nonzero intervals','','| Run | Mode | Sample | Interval | Rounds | Worker 0 bytes | Worker 1 bytes |','|---:|---|---|---|---:|---:|---:|',...events)
writeFileSync(join(dir,'summary.md'),lines.join('\n')+'\n')
