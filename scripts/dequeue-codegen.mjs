// Linux x64 Native AOT. Pass the hosts directory and its results directory.
// Resolve statically linked calls against each executable's own debug file.
import {execFileSync} from 'node:child_process'
import {readFileSync} from 'node:fs'
import {createHash} from 'node:crypto'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const [stage,dir]=process.argv.slice(2)
const manifest=readFileSync(join(dir,'manifest.txt'),'utf8')
assert.match(manifest,/study=(dequeue|readwait) /)
const readwait=manifest.includes('study=readwait ')
const include=readwait ? /^Shard\.(Loop|Publish|PublishOwned)$/ : /^Shard\.(Loop|Take|Pop|PopShared|UnlinkFirst)$/
assert.match(manifest,/rid=linux-x64 /)
const run=(program,...args)=>execFileSync(program,args,{encoding:'utf8',maxBuffer:16*1024*1024})
const method=/^([0-9a-f]+) ([0-9a-f]+) t Rill_Rill_Server_2_(Shard|Slots)<RillAot_MatchedProtocol__RillAot_MatchedState>__(\w+)$/gm
for(const profile of ['baseline','candidate']){
  const path=profile+'/artifacts/peers/aot-speed/RillAot', exe=join(stage,path)
  const hash=createHash('sha256').update(readFileSync(exe)).digest('hex')
  assert.ok(manifest.includes(hash+'  '+path))
  console.log(profile+' '+hash)
  const symbols=new Map()
  for(const [,address,size,type,name] of run('nm','-S',exe+'.dbg').matchAll(method)){
    symbols.set(parseInt(address,16),{name:type+'.'+name,size:parseInt(size,16)})
  }
  // Use the call to Service as a common boundary. Dequeue precedes it
  // and publication follows it. Include cold code in the helper bodies.
  for(const [start,{name,size}] of symbols){
    if(!include.test(name)) continue
    const asm=run('objdump','-d','-Mintel','--no-show-raw-insn','--start-address='+start,
      '--stop-address='+(start+size),exe)
    const body=[]
    for(const [,location,op,rest] of asm.matchAll(/^\s*([0-9a-f]+):\s+(\w+)[ \t]*(.*)$/gm)){
      let args=rest.split(' <')[0].split('#')[0].trim()
      if(/^(j\w+|call)$/.test(op) && /^[0-9a-f]+$/.test(args)){
        const dest=parseInt(args,16)
        args=symbols.get(dest)?.name ?? (dest>=start && dest<start+size?'+'+(dest-start):'external')
      }
      body.push('  +'+(parseInt(location,16)-start)+' '+op+(args?' '+args:''))
    }
    let first=0, last=body.length
    if(name==='Shard.Loop'){
      const service=body.findIndex(l=>l.endsWith('call Shard.Service'))
      if(readwait){
        const publish=body.findIndex(l=>l.endsWith('call Shard.Publish'))
        assert.ok(service>=0 && publish>service,'Inspect the changed publication path')
        first=service
        last=publish+2
      } else {
        const pop=body.findIndex(l=>l.endsWith('call Shard.Pop') || l.endsWith('call Shard.PopShared'))
        assert.ok(pop>=0 && service>pop,'Inspect changed compiler output before selecting the loop range')
        first=Math.max(0,pop-25)
        last=service+1
      }
    }
    console.log(name+' ('+size+' bytes)\n'+body.slice(first,last).join('\n'))
  }
}
