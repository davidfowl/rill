import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,median,table} from './trial-tables.mjs'

const dir=process.argv[2], data=read(dir,'calls')
const m=lines(dir,'manifest.txt')
const cfg=/^revision=([0-9a-f]{40}) pointer=([0-9a-f]{40}) cpu=(\d+) rounds=8 gc=server tiered=0$/.exec(m[0])
assert.ok(cfg && cfg[1]!==cfg[2] && m.some(s=>s.startsWith('Microsoft.NETCore.App 11.')))
const modes=['empty','send0','peek','tcp']
let index=0
for(let run=1;run<=8;run++) for(const profile of run%2?['pointer','span']:['span','pointer']) {
  for (const mode of modes) {
    const t=data[index++]
    assert.deepEqual([t.profile,t.run,t.mode],[profile,run,mode])
    assert.equal(t.operations,mode==='tcp'?16384:131072)
    assert.equal(t.frequency,1000000000)
    assert.equal(t.allocated,0)
    assert.ok(t.ticks>0)
    t.ns=t.ticks/t.operations
  }
}
assert.equal(index,data.length)
const out=['# Socket interop with the optimizing JIT','',
  '[Pointer source](https://github.com/davidfowl/rill/commit/'+cfg[2]+') · [Span source](https://github.com/davidfowl/rill/commit/'+cfg[1]+') · [Builds](manifest.txt) · [Raw timings](calls.csv)','',
  'Each process pins both loopback endpoints to CPU '+cfg[3]+'. Eight alternating pairs use Server GC and disabled tiering. All measurement intervals recorded zero managed bytes on the calling thread. Each complete exchange verifies 22 request bytes and 18 reply bytes.','']
const row=table(out,'Operation','Pointer ns','Span ns','Faster with span')
const names=['Empty receive','Empty send','Peek','Verified TCP exchange']
for(const [i,mode] of modes.entries()) {
  const select=p=>data.filter(t=>t.mode===mode&&t.profile===p)
  const a=select('pointer'), b=select('span')
  row(names[i],median(a,t=>t.ns).toFixed(2),median(b,t=>t.ns).toFixed(2),b.filter((t,j)=>t.ns<a[j].ns).length+'/8')
}
out.push('','Assembly comes from separate untimed processes. The code sizes below cover the managed Write wrapper only.','')
for(const name of ['pointer','span']) {
  const listing=lines(dir,name+'.asm')
  const bytes=/Total bytes of code (\d+)/.exec(listing.at(-1))
  assert.ok(bytes && listing.some(l=>l.includes('Rill.Native:Write(')))
  out.push('- ['+name+']('+name+'.asm) '+bytes[1]+' bytes')
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
