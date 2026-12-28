// Use one observation per fresh process. Pair only runs in the same round.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {lines, median, read, table} from './trial-tables.mjs'

const dir = process.argv[2]
const meta = lines(dir,'replay.txt')
assert.match(meta[0],/^baseline=1e6267720d03abde138b8839920233f3ded2fb91 cpu=\d+ rid=linux-(x64|arm64) gc=server tiered=0 rounds=6$/)
assert.ok(meta.some(x=>x.startsWith('Microsoft.NETCore.App 11.')))
for (const path of ['src/Rill/Scheduler.cs','jit/Rill.dll','aot/Rill']) {
  const hashes = ['linked','prefix'].map(name=>{
    const line=meta.find(x=>x.endsWith('  '+name+'/'+path))
    assert.match(line,/^[a-f0-9]{64}  /)
    return line.slice(0,64)
  })
  assert.notEqual(...hashes)
}

const rows = read(dir,'replay')
const batches = [1,2,4,8,16,64]
const out = ['# Owner dispatch replay','',
  'Median ns per turn for the same shuffled stream of 4,096 slots. Each process warms once, then measures five blocks of 1,048,576 turns per batch size. Each row uses the six process medians per implementation. Savings are paired within rounds. No networking or protocol service time is included.','']
const row = table(out,'Build','Batch','Linked ns','Prefix ns','Saved ns','Prefix faster')
for (const mode of ['jit','aot']) {
  const byBatch = new Map(batches.map(n=>[n,[]]))
  for (let round=1;round<=6;round++) {
    const pair = batches.map(()=>({}))
    for (const profile of round%2?['linked','prefix']:['prefix','linked']) {
      for (const [i,batch] of batches.entries()) {
        const t = rows.shift()
        assert.deepEqual([t.mode,t.round,t.profile,t.batch,t.turns],[mode,round,profile,batch,1048576])
        const ns = [t.ns1,t.ns2,t.ns3,t.ns4,t.ns5]
        assert.ok(ns.every(n=>Number.isSafeInteger(n) && n>0))
        pair[i][profile] = median(ns,n=>n)/t.turns
      }
    }
    for (const [i,batch] of batches.entries()) byBatch.get(batch).push(pair[i])
  }
  for (const [batch,pairs] of byBatch) {
    const show = f=>median(pairs,f).toFixed(2)
    row(mode==='jit'?'JIT':'Native AOT',batch,show(t=>t.linked),show(t=>t.prefix),
      show(t=>t.linked-t.prefix),pairs.filter(t=>t.prefix<t.linked).length+'/6')
  }
}
assert.equal(rows.length,0)
writeFileSync(join(dir,'replay.md'),out.join('\n')+'\n')
