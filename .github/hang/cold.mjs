// Temporary. The first requests on a machine, made in several ways at once, with when each step happened.
import { spawn } from 'node:child_process'
import { createInterface } from 'node:readline'
import { createServer } from 'node:http'
import { connect } from 'node:net'
import { monitorEventLoopDelay } from 'node:perf_hooks'
import dc from 'node:diagnostics_channel'
const t0=Date.now(), say=(...a)=>console.log(String(Date.now()-t0).padStart(6),...a)
const loop=monitorEventLoopDelay({resolution:10}); loop.enable()
const done={}
for(const n of ['undici:client:beforeConnect','undici:client:connected','undici:client:connectError','undici:client:sendHeaders','undici:request:headers'])
  dc.subscribe(n,m=>say(n,m.connectParams?.host??m.request?.origin??''))
const time=(name,p)=>p.then(v=>say('DONE',name,v),e=>say('FAILED',name,String(e),String(e.cause??''))).then(()=>done[name]=Date.now()-t0)
const out=(c,a,ms=90000)=>new Promise(r=>{ let s=''; const p=spawn(c,a); p.on('error',e=>r(String(e))); p.stdout.on('data',d=>s+=d); p.stderr.on('data',d=>s+=d); const k=setTimeout(()=>p.kill(),ms); p.on('close',()=>{clearTimeout(k); r(s)}) })
const child=spawn('dotnet',['benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll','serve','http','Balanced','2','0'],{stdio:['pipe','pipe','inherit'],env:{...process.env,DOTNET_gcServer:'1'}})
const port=(await createInterface({input:child.stdout})[Symbol.asyncIterator]().next()).value
say('server listens on',port,'node',process.version)
const plain=createServer((q,r)=>r.end('ok')); await new Promise(r=>plain.listen(0,'127.0.0.1',r))
const other=plain.address().port
const raw=p=>new Promise((ok,no)=>{ const s=connect(p,'127.0.0.1',()=>{ say('raw connected',p); s.write('GET /probe HTTP/1.1\r\nHost: x\r\n\r\n') }); s.once('data',d=>{ok(d.length+' bytes');s.destroy()}); s.once('error',no) })
const work=[ time('fetch from Rill',fetch('http://127.0.0.1:'+port+'/probe').then(r=>r.text())),
  time('fetch from plain Node server',fetch('http://127.0.0.1:'+other+'/').then(r=>r.text())),
  time('raw socket to Rill',raw(port)),
  time('raw socket to plain Node server',raw(other)),
  time('WebAssembly.compile of nothing',WebAssembly.compile(new Uint8Array([0,97,115,109,1,0,0,0])).then(()=>'ok')),
  time('curl to Rill',out('curl.exe',['-s','-m','60','http://127.0.0.1:'+port+'/probe'])) ]
let look=setTimeout(async()=>{
  say('STALL. Not done:',6-Object.keys(done).length,'loop delay max ms',(loop.max/1e6).toFixed(0))
  const cdb='C:\\Program Files (x86)\\Windows Kits\\10\\Debuggers\\x64\\cdb.exe'
  const net=out('powershell',['-c',`Get-NetTCPConnection -LocalPort ${port},${other} | ft LocalPort,RemotePort,State,OwningProcess | out-string; Get-Process | sort CPU -desc | select -first 14 Name,Id,CPU | ft | out-string`])
  const stacks=out('cmd',['/c','start','/b','/wait','',cdb,'-pv','-p',String(process.pid),'-c','.lines -d;~*k 30;q'])
  console.log(await net); const text=(await stacks).split('\n').filter(l=>!/NatVis|^\s*$/.test(l)); console.log('--- node stacks\n'+text.slice(0,420).join('\n'))
},5000)
await Promise.race([Promise.all(work),new Promise(r=>setTimeout(r,100000))]); clearTimeout(look)
console.log('RESULT',JSON.stringify(done),'loop delay max ms',(loop.max/1e6).toFixed(0))
child.stdin.end(); setTimeout(()=>process.exit(0),1500)
