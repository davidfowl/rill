// Static call sites in a specific Native AOT build. This does not measure
// dynamic execution counts. GNU nm and objdump, Linux x64.
import {execFileSync} from 'node:child_process'
import assert from 'node:assert/strict'
const exec = (tool,...args)=>execFileSync(tool,args,{encoding:'utf8',maxBuffer:8*1024*1024})
console.log('profile,method,code_bytes,call_sites,protocol_checks')
for (const profile of ['aot','aot-speed']) {
  const path = 'artifacts/peers/'+profile+'/RillAot'
  const symbols = new Map()
  for (const line of exec('nm','-S',path+'.dbg').split('\n')) {
    const match = /^([0-9a-f]+) ([0-9a-f]+) [Tt] (\S+)$/.exec(line)
    if (match) symbols.set(parseInt(match[1],16),{size:parseInt(match[2],16),name:match[3]})
  }
  for (const method of ['Loop','Service','OnRead']) {
    const matches = Array.from(symbols).filter(([,s])=>!s.name.startsWith('__') &&
      s.name.includes('MatchedProtocol') && s.name.endsWith('__'+method))
    assert.equal(matches.length,1,profile+' '+method)
    const [start,{size}] = matches[0]
    const asm = exec('objdump','-d','--no-show-raw-insn','--start-address='+start,
      '--stop-address='+(start+size),path)
    const calls = Array.from(asm.matchAll(/\bcallq?\s+(\S+)/g),m=>m[1])
    assert.ok(calls.length>0)
    const checks = calls.filter(x=>symbols.get(parseInt(x,16))?.name.endsWith('__get_Protocols'))
    console.log([profile,method,size,calls.length,checks.length].join(','))
  }
}
