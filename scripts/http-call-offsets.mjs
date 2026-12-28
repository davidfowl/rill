// Summarize raw strace arguments without publishing buffers or addresses.
import {readFileSync} from 'node:fs'
import assert from 'node:assert/strict'

const [name, ...paths]=process.argv.slice(2)
const offsets=new Set()
let first=0, full=0, follow=0, partial=0, failed=0
for(const file of paths)for(const line of readFileSync(file,'utf8').split('\n')){
  if(!line.startsWith('sendto(') || line.includes('detached') || line.includes('unfinished'))continue
  const match=/^sendto\(\w+, (0x[\da-f]+), (\w+), (\w+), (?:0|NULL), 0\)\s+= (-?\w+)/.exec(line)
  // An in-progress call can be truncated when strace detaches.
  if(!match && !line.includes(' = '))continue
  assert.ok(match,'Unrecognized sendto result')
  const count=Number(match[2]), flags=Number(match[3]), n=Number(match[4])
  assert.equal(flags,0x4000)
  assert.ok(count>0 && count<=1048660)
  if(count===1048660){
    first++
    offsets.add(Number(BigInt(match[1])&4095n))
  }else follow++
  if(n<0)failed++
  else if(n<count)partial++
  else if(n===1048660)full++
  assert.ok(n<=count)
}
assert.equal(offsets.size,1,'Expected one immutable HTTP source')
assert.ok(first>100)
console.log([name,...offsets,first,full,follow,partial,failed].join(','))
