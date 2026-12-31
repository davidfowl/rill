// Temporary. One request and nothing else, as in interop.mjs: node alone.mjs rill|node. Only
// once it has stalled does this do anything more, one step at a time.
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import { createInterface } from 'node:readline'
import { connect } from 'node:net'
import dc from 'node:diagnostics_channel'
const t0=Date.now(), log=[], say=(...a)=>log.push(String(Date.now()-t0).padStart(6)+' '+a.join(' '))
for(const n of ['undici:client:beforeConnect','undici:client:connected','undici:client:connectError','undici:client:sendHeaders','undici:request:headers']) dc.subscribe(n,()=>say(n))
const kind=process.argv[2]
const child=kind==='rill'
  ? spawn('dotnet',['benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll','serve','http','Balanced','2','0'],{stdio:['pipe','pipe','inherit'],env:{...process.env,DOTNET_gcServer:'1'}})
  : spawn(process.execPath,['-e',"const s=require('http').createServer((q,r)=>{console.error('plain server got a request');r.end('ok')});s.listen(0,'127.0.0.1',()=>console.log(s.address().port));process.stdin.on('end',()=>process.exit(0)).resume()"],{stdio:['pipe','pipe','inherit']})
let finished=false, stalled=false
const wait=ms=>new Promise(r=>setTimeout(r,ms))
const look=setTimeout(async()=>{
  stalled=true; say('STALL, a timer fired'); await wait(200); say('200 ms later, finished:',finished)
  if(!finished){ await wait(3000); say('3 s later, finished:',finished) }
  if(!finished){ const s=connect(port,'127.0.0.1',()=>{say('raw connected');s.write('GET /probe HTTP/1.1\r\nHost: x\r\n\r\n')}); s.on('error',e=>say(String(e))); s.once('data',d=>{say('raw got',d.length);s.destroy()}); await wait(1000); say('after a raw request, finished:',finished) }
  if(!finished){ const w=WebAssembly.compile(new Uint8Array([0,97,115,109,1,0,0,0])).then(()=>say('empty WebAssembly compiled')); await wait(1000); say('after compiling, finished:',finished) }
  if(!finished){ await new Promise(r=>{ const p=spawn('C:\\Program Files (x86)\\Windows Kits\\10\\Debuggers\\x64\\cdb.exe',['-pv','-p',String(process.pid),'-c','.lines -d;~*k 40;q']); let t=''; p.stdout.on('data',d=>t+=d); p.on('error',r); p.on('close',()=>{ stacks=t; r() }) }); say('after the debugger, finished:',finished) }
},4000)
let port, stacks=''
const kill=setTimeout(()=>child.kill(),90000)
const exited=once(child,'exit')
port=(await createInterface({input:child.stdout})[Symbol.asyncIterator]().next()).value; say('server listens')
await fetch('http://127.0.0.1:'+port+'/probe').then(r=>{say('status',r.status);return r.text()}).then(t=>say('body',t),e=>say('FAILED',e,e.cause))
finished=true; say('finished'); clearTimeout(look)
if(stalled) await wait(6000)
child.stdin.end(); await exited; clearTimeout(kill)
console.log(log.join('\n')); console.log('RESULT',kind,stalled?'STALLED':'fine',log.find(l=>/finished$/.test(l)))
if(stacks) console.log(stacks.split('\n').filter(l=>!/NatVis|^\s*$/.test(l)).slice(0,450).join('\n'))
process.exit(0)
