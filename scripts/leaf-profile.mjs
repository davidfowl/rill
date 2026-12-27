// Convert a diagnostic run to symbol counts. Never emit virtual addresses.
import {readFileSync} from 'node:fs'
import {execFileSync} from 'node:child_process'
import {basename} from 'node:path'

const [path,label,run,...binaries]=process.argv.slice(2)
const symbols=new Map()
for (const file of binaries) {
  const nm=execFileSync('nm',['-n','--defined-only',file],{encoding:'utf8',maxBuffer:32*1024*1024})
  const rows=[]
  for (const line of nm.split('\n')) {
    const m=line.match(/^([a-f0-9]+) [tTwW] (.+)$/)
    if (m) rows.push([parseInt(m[1],16),m[2]])
  }
  if (rows.length===0) throw Error('No symbols in '+file)
  symbols.set(basename(file),rows)
}
function symbol(image,pc,external) {
  const methods=symbols.get(image)
  if (!methods) return external
  let a=0,b=methods.length
  while (a<b) {
    const mid=(a+b)>>>1
    if(methods[mid][0]<=pc) a=mid+1
    else b=mid
  }
  return a ? methods[a-1][1] : 'unknown'
}
const lines=readFileSync(path,'utf8').split(/\r?\n/)
const window=lines.find(l=>l.startsWith('WINDOW '))?.split(' ').slice(1).map(BigInt)
if(!window || window[2]!==1000000000n || window[1]<=window[0]) throw Error('Expected Linux monotonic ns')
const counts=new Map()
for (const line of lines) {
  if (!line.startsWith('PC ')) continue
  const [,time,image,offset,external]=line.split(' ')
  if (BigInt(time)<window[0] || BigInt(time)>=window[1]) continue
  const name=symbol(image,parseInt(offset,16),external).replaceAll(',','_')
  const key=image+','+name
  counts.set(key,(counts.get(key)??0)+1)
}
if (counts.size<2) throw Error('Too few symbols')
for (const [key,hits] of [...counts].sort((a,b)=>b[1]-a[1]))
  console.log([label,run,hits,key].join(','))
