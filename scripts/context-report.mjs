// Validate the isolated callback trials recorded alongside the TCP comparison.
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const manifest=read('manifest.txt')
assert.match(manifest,/study=context /)
const calls=read('calls.txt')
assert.match(calls,/^cpu=\d+ tiering=off rounds=10 warm=64 passes=512 idle_ms=3000$/m)
const expected=['baseline','candidate']
for(const profile of expected) {
  assert.ok(calls.includes(profile+'/src/Rill/IProtocol.cs'))
  assert.ok(calls.includes('jit-'+profile+'/Rill.Benchmarks.dll'))
  assert.ok(calls.includes('aot-'+profile+'/Rill.Benchmarks'))
}
const [header,...rows]=read('context.csv').split('\n')
assert.equal(header,'mode,profile,run,sessions,passes,frequency,ticks,ns_per_turn,allocated_B')
assert.equal(rows.length,40)
const output=['# Timed C# WebSocket callbacks','',
  'One pinned thread cycles through 4,096 sessions. Each process warms up for 64 passes and measures 512 passes. Every call consumes a masked update, refreshes the deadline, checks the reply and completes the pending write. The probe excludes sockets, polling, timer delivery and scheduling. The two builds alternate order.','',
  '| Compiler | Before ns/turn | Candidate ns/turn | Median paired change | Faster pairs | Managed bytes |',
  '|---|---:|---:|---:|---:|---:|']
function median(a){
  const sorted=a.slice().sort((x,y)=>x-y)
  return ((sorted[4]+sorted[5])/2).toFixed(2)
}
for(const mode of ['jit','aot']){
  const samples={baseline:[],candidate:[]}, deltas=[]
  for(let run=1;run<=10;run++){
    for(let i=0;i<2;i++){
      const profile=expected[(run-1+i)%2]
      const fields=rows.shift().split(',')
      assert.equal(fields.length,9)
      assert.deepEqual(fields.slice(0,6),[mode,profile,String(run),'4096','512','1000000000'])
      const [, , , , , ,ticks,ns,bytes]=fields.map(Number)
      assert.equal(bytes,0)
      assert.ok(Number.isSafeInteger(ticks) && ticks>0 && Math.abs(ns-ticks/(4096*512))<1e-6)
      samples[profile].push(ns)
    }
    deltas.push(100*(samples.candidate.at(-1)/samples.baseline.at(-1)-1))
  }
  output.push('| '+[mode==='jit'?'JIT, tiering off':'Native AOT',median(samples.baseline),median(samples.candidate),
    median(deltas)+'%',deltas.filter(x=>x<0).length+'/10',0].join(' | ')+' |')
}
output.push('','Durations are medians. The change is the median of the ten within-pair percentage changes. [Raw runs](context.csv) · [Build hashes and matched TCP server calls](calls.txt)')
writeFileSync(join(dir,'context.md'),output.join('\n')+'\n')
