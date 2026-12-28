// Check both message behavior and closing handshakes. The pinned suite
// contains three informational cases. All other cases must pass.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]
const suite=process.argv[3]??'all'
assert.ok(['core','deflate12','deflate13','all'].includes(suite))
// Use only IDs from the first pinned run. Results always come from this run.
const manifest=readFileSync(new URL('../benchmarks/results/websocket/cases.csv',import.meta.url),'utf8')
  .trim().split(/\r?\n/).slice(1).map(line=>line.split(',')[0])
assert.equal(new Set(manifest).size,517)
function partition(id){
  return id.startsWith('12.')?'deflate12':id.startsWith('13.')?'deflate13':'core'
}
const expected=manifest.filter(id=>suite==='all'||partition(id)===suite)
const cases=JSON.parse(readFileSync(join(dir,'index.json'),'utf8')).Rill
const info=new Set(['7.1.6','7.13.1','7.13.2'])
const failed=[], totals=new Map()
const rows=['case,behavior,close,remote_close_code']
const ids=Object.keys(cases).sort((a,b)=>a.localeCompare(b,'en',{numeric:true}))
for(const id of ids){
  const {behavior,behaviorClose,remoteCloseCode}=cases[id]
  assert.match(id,/^\d+(\.\d+)+$/)
  const group=id.split('.')[0]
  const counts=totals.get(group) ?? {passed:0,info:0,failed:0}
  if(info.has(id) && behavior==='INFORMATIONAL' && behaviorClose==='INFORMATIONAL') counts.info++
  else if(behavior==='OK' && behaviorClose==='OK') counts.passed++
  else {
    failed.push(id+' '+behavior+' '+behaviorClose)
    counts.failed++
  }
  totals.set(group,counts)
  rows.push([id,behavior,behaviorClose,remoteCloseCode].join(','))
}
writeFileSync(join(dir,'cases.csv'),rows.join('\n')+'\n')
for(const [group,{passed,info,failed}] of totals)
  console.log('Group '+group+' — '+passed+' passed, '+info+' informational, '+failed+' failed')
console.log(ids.length+' cases checked')
if(failed.length) console.error(failed.slice(0,20).join('\n'))
assert.deepEqual(ids,expected,'Unexpected case set in '+suite)
assert.equal(failed.length,0,'Unexpected case results, see cases.csv')
for(const id of info) if(expected.includes(id)) assert.equal(cases[id]?.behavior,'INFORMATIONAL')
