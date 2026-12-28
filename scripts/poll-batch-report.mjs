import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const [header,...lines]=read('wait.csv').split('\n')
assert.equal(header,'profile,run,capacity,active,iterations,ns1,ns2,ns3,ns4,ns5,ns6,ns7,ns8,ns9')
assert.equal(lines.length,132)
const manifest=read('manifest.txt')
assert.match(manifest,/study=(waitbatch|scratch) /)
const jit=manifest.includes('compiler=JIT')
const code=read('wait-code.txt')
if(jit) {
  assert.match(manifest,/tiered=0 gc=server/)
  assert.equal((code.match(/Assembly listing for method Rill.Poller.Epoll:Wait\(/g)||[]).length,2)
  assert.equal((code.match(/; Total bytes of code \d+/g)||[]).length,2)
}
for(const profile of ['baseline','candidate']){
  if(!jit) assert.ok(code.includes(profile+' Rill_Rill_Poller_Epoll__Wait\n'))
  assert.ok(code.includes('probe-'+profile+'/Rill.Benchmarks'))
}
function median(ns){
  const a=ns.slice().sort((x,y)=>x-y)
  return (a[Math.floor((a.length-1)/2)]+a[Math.floor(a.length/2)])/2
}
const samples=new Map()
for(const line of lines){
  const [profile,...cells]=line.split(',')
  const [run,capacity,active,iterations,...ns]=cells.map(Number)
  assert.ok(profile==='candidate' || profile==='baseline')
  assert.ok(Number.isInteger(run) && run>=1 && run<=6 && [8,64,128].includes(capacity) &&
    [0,1,8,64].includes(active) && active<=capacity && iterations===(active===64?1024:8192))
  assert.ok(ns.length===9 && ns.every(x=>Number.isSafeInteger(x) && x>0))
  const key=[profile,run,capacity,active].join('/')
  assert.ok(!samples.has(key))
  samples.set(key,median(ns)/iterations)
}
const out=['# Linux epoll wait in '+(jit?'the .NET 11 JIT with tiering disabled':'Native AOT'),'',
  'Six process pairs with alternating order on one pinned CPU. Each process reports nine timed blocks for each cell. The table uses the median block per process, then the median across processes. Every wait has a zero timeout and the same 64 registered TCP sockets. The readable sockets keep their byte pending.','',
  '| Capacity | Ready | Before ns/wait | After ns/wait | Change | Faster pairs |',
  '|---:|---:|---:|---:|---:|---:|']
for(const capacity of [8,64,128])for(const active of [0,1,8,64]){
  if(active>capacity) continue
  const series=profile=>[1,2,3,4,5,6].map(run=>samples.get([profile,run,capacity,active].join('/')))
  const a=series('baseline'), b=series('candidate')
  assert.ok([...a,...b].every(Number.isFinite))
  out.push('| '+[capacity,active,median(a).toFixed(1),median(b).toFixed(1),
    (100*(median(b)/median(a)-1)).toFixed(1)+'%',b.filter((x,i)=>x<a[i]).length+'/6'].join(' | ')+' |')
}
writeFileSync(join(dir,'wait.md'),out.join('\n')+'\n')
