// Temporary. Launches the HTTP server again and again, says how long each step takes, and shows
// the stacks of one that is slow: node hang.mjs <seconds> <at once>
import { spawn, spawnSync } from 'node:child_process'
import { once } from 'node:events'
import { createInterface } from 'node:readline'
const seconds=Number(process.argv[2]), atOnce=Number(process.argv[3])
const cdb='C:\\Program Files (x86)\\Windows Kits\\10\\Debuggers\\x64\\cdb.exe'
const start=Date.now(); let runs=0, slow=0, shown=0; const worst={}
async function one(n){
  const t0=Date.now(), marks=[]; let phase='launch'
  const mark=name=>{ const ms=Date.now()-t0; marks.push(phase+'='+ms); if(!(worst[phase]?.at(-1)>=ms)) worst[phase]=[n,ms]; phase=name }
  const child=spawn('dotnet',['benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll','serve','http','Balanced','2','0'],{stdio:['pipe','pipe','inherit'],env:{...process.env,DOTNET_gcServer:'1'}})
  let stalled=false
  const look=setTimeout(()=>{
    stalled=true
    console.log(`STALL run ${n} pid ${child.pid} in phase ${phase}: ${marks.join(' ')}`)
    if(process.platform==='win32' && shown++<2){
      const run=(c,a)=>{ const r=spawnSync(c,a,{encoding:'utf8',timeout:90000,maxBuffer:1<<28}); console.log((r.stdout+r.stderr).split('\n').filter(l=>!/NatVis|^\s*$/.test(l)).slice(0,400).join('\n')) }
      console.log('--- netstat'); run('cmd',['/c',`netstat -ano | findstr "${child.pid} ${process.pid}"`])
      console.log('--- managed'); run('dotnet-stack',['report','-p',String(child.pid)])
      console.log('--- native'); run(cdb,['-pv','-p',String(child.pid),'-c','.lines -d;~*k 40;q'])
      console.log('--- node cpu etc'); run('powershell',['-c','Get-Process | sort CPU -desc | select -first 12 Name,Id,CPU,WS | ft -auto | out-string'])
    }
  },8000)
  const kill=setTimeout(()=>child.kill(),60000)
  const exited=once(child,'exit')
  try{
    const lines=createInterface({input:child.stdout})[Symbol.asyncIterator]()
    const {value,done}=await lines.next(); if(done) throw new Error('exited early'); mark('probe')
    const host='127.0.0.1:'+value
    const get=async (p,size)=>{ const r=await fetch('http://'+host+p,{signal:AbortSignal.timeout(55000)}); const b=await r.arrayBuffer(); if(b.byteLength!==size) throw new Error('size '+b.byteLength) }
    await get('/probe',2)
    for(let i=0;i<5;i++){ mark('object'+i); await get('/object',1048576) }
    mark('exit')
  }catch(e){ console.log(`ERROR run ${n} in phase ${phase}: ${e} ${e.cause??''}`) }
  child.stdin.end()
  const [code]=await exited; mark('end')
  clearTimeout(look); clearTimeout(kill); runs++; if(stalled) slow++
  if(stalled||code!==0||n<=atOnce) console.log(`run ${n} exit ${code}: ${marks.join(' ')}`)
}
let n=0
await Promise.all(Array.from({length:atOnce},async()=>{ do await one(++n); while(Date.now()-start<seconds*1000) }))
console.log(`RESULT ${runs} runs, ${slow} slow, worst`,JSON.stringify(worst))
