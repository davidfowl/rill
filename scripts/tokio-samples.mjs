// Summarize process-scoped Linux traces without publishing addresses.
import {appendFileSync,readFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'
const [mode,out,name,rate,...files] = process.argv.slice(2)
const append = (file,fields) => appendFileSync(join(out,file),fields.join(',')+'\n')
const add = (map,key) => map.set(key,(map.get(key)??0)+1)
const ranked = map => [...map].sort((a,b)=>b[1]-a[1] || a[0].localeCompare(b[0]))
if (mode==='trace') {
  const map = new Map()
  for (const path of files) for (const line of readFileSync(path,'utf8').split('\n')) {
    const match = /^(\w+)\(.*\)\s+= (-?\d+)(?: (\w+))?/.exec(line)
    if (!match) continue
    const [,call,n,error] = match
    const key = +n<0 ? (error??'error') : /^(recvfrom|sendto|read|write|epoll_wait|epoll_pwait2|epoll_pwait)$/.test(call)?n:'ok'
    add(map,call+','+key)
  }
  assert(map.get('sendto,18')>1000 && map.get('recvfrom,22')>1000)
  for (const [key,n] of ranked(map)) append('trace.csv',[name,key,n])
} else {
  assert.equal(mode,'stacks')
  const [file,parent,child]=files
  const totals=new Map(), leaves=new Map()
  const raw=readFileSync(file,'utf8')
  for (const block of raw.trim().split(/\n\s*\n/)) {
    const [line,...frames]=block.trim().split('\n')
    const pid=/^(\d+)(?:\s+|\/)/.exec(line)?.[1]
    const who=pid===parent?'client':pid===child?'server':null
    if (!who || !frames.length) continue
    const symbols=frames.map(row=>/^\s*[\da-fA-F]+\s+(.+)\s+\(([^()]*)\)\s*$/.exec(row)).filter(Boolean)
    const [,symbol,image]=symbols[0]??['','unknown','unknown']
    const leaf=symbol.replace(/\+0x[a-f0-9]+$/i,'').replaceAll(',','_').replace(/^(?:0x)?[0-9a-f]{7,}$/i,'unknown').slice(0,150)
    const kernel=/kernel|vmlinux|\.ko\b/.test(image)
    const domain=kernel?'kernel':/unknown/.test(image)?'unknown':'user'
    const sys=symbols.map(m=>m[1]).find(s=>/^(?:__\w+_sys_|__sys_|sys_)(recvfrom|sendto|epoll_\w+|futex|write|read|sched_yield)\b/.test(s))
    const call=sys?.replace(/^.*sys_/,'').split('+')[0]
    let group=domain
    if (kernel) group=call??'other'
    else if (domain==='user') {
      if (/librill_wire/.test(image)) group='wire'
      else if (/libc\.so/.test(image)) group='libc'
      else if (/RillAot|tokio-matched/.test(image)) group='server binary'
      else group='other'
    }
    const prefix=who+','+domain+','
    add(totals,prefix+group)
    if (!leaves.has(prefix)) leaves.set(prefix,new Map())
    add(leaves.get(prefix),leaf)
  }
  if (!totals.size) {
    console.warn('Unrecognized stack format',raw.slice(0,380).replace(/\b[0-9a-f]{6,}\b/gi,'address'))
  }
  for (const [key,n] of ranked(totals)) append('cpu.csv',[name,rate,key,n])
  for (const [prefix,counts] of leaves) {
    for (const [symbol,n] of ranked(counts).slice(0,20))
      append('leaves.csv',[name,rate,prefix+symbol,n])
  }
}
