// Read the actual Native AOT server. Use its .dbg symbols to identify
// direct calls. Objdump's nearest exported symbol can be unrelated.
import {execFileSync} from 'node:child_process'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const command=(name,...args)=>execFileSync(name,args,{encoding:'utf8',maxBuffer:32*1024*1024})
for (const build of ['binder','direct','bridge']) {
  const exe=join(process.argv[2],build,'artifacts/peers/aot-speed/RillAot')
  const symbols=new Map(), routines=new Map()
  for (const line of command('nm','-S',exe+'.dbg').split('\n')) {
    const fields=/^([0-9a-f]+) ([0-9a-f]+) [Tt] (.+)$/.exec(line)
    if(!fields)continue
    const [,start,size,name]=fields
    const address=parseInt(start,16)
    if(!symbols.has(address)||name.startsWith('Rhp'))symbols.set(address,name)
    if(/^(Rill_Rill_Native__(rill_)?|rill_)(recv|send)$/.test(name))
      routines.set(name,[address,parseInt(size,16)])
  }
  const imports=command('nm','-D',exe)
  for(const call of ['recv','send']){
    const linked=imports.includes(' U '+call+'@')
    assert.equal(linked,build!=='binder',build+' '+call)
    const names=build==='bridge'?['Rill_Rill_Native__rill_'+call,'rill_'+call]:['Rill_Rill_Native__'+call]
    for(const name of names){
      const [address,size]=routines.get(name)
      console.log('; '+build+' '+name+' '+size+' bytes')
      const asm=command('objdump','-d','--no-show-raw-insn','--start-address='+address,'--stop-address='+(address+size),exe)
      for(const line of asm.split('\n')){
        const m=/^\s*([0-9a-f]+):\s+(.+)$/.exec(line)
        if(!m)continue
        const instruction=m[2].replace(/\s+/g,' ').trim()
        const clean=instruction.replace(/([\da-f]+) <([^>]+)>/,(_,target,label)=>{
          const resolved=symbols.get(parseInt(target,16))
          if(resolved)return target+' <'+resolved+'>'
          return label.endsWith('@plt')?target+' <'+label+'>':target
        })
        console.log(m[1]+': '+clean)
      }
    }
  }
}
