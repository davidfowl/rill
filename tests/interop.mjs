// Independent application clients. These smoke checks are separate from the native C# load generator.
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import assert from 'node:assert/strict'
import { createInterface } from 'node:readline'
import { createHash } from 'node:crypto'
async function server(work, test) {
  const child = spawn('dotnet', ['benchmarks/Rill.Benchmarks/bin/Release/net10.0/Rill.Benchmarks.dll','serve',work,'Balanced','2','0'],
                      {stdio:['pipe','pipe','inherit'],env:{...process.env,DOTNET_gcServer:'1'}})
  const timeout=setTimeout(()=>child.kill(),15000)
  const exited=once(child,'exit')
  try {
    const lines=createInterface({input:child.stdout})
    const [port]=await Promise.race([once(lines,'line'),exited.then(()=>{throw Error('Server exited early')})])
    assert.ok(Number(port)>0)
    await test('127.0.0.1:'+port)
  } finally {
    child.stdin.end()
    const [code]=await exited
    clearTimeout(timeout)
    assert.equal(code,0)
  }
}
await server('http',async host=>{
  const hashes=new Set()
  for(let i=0;i<5;i++){
    const r=await fetch('http://'+host+'/object')
    assert.equal(r.status,200)
    const body=await r.arrayBuffer()
    assert.equal(body.byteLength,1048576)
    hashes.add(createHash('sha256').update(new Uint8Array(body)).digest('hex'))
  }
  assert.equal(hashes.size,1)
  console.log('HTTP object SHA-256',...hashes)
})
await server('ws',async host=>{
  const ws=new WebSocket('ws://'+host+'/state')
  ws.binaryType='arraybuffer'
  await once(ws,'open')
  let total=0n
  for(let i=1n;i<=200n;i++){
    const message=Buffer.alloc(16)
    message.writeBigInt64BE(i)
    message.writeBigInt64BE(2n*i-77n,8)
    total+=2n*i-77n
    const reply=once(ws,'message')
    ws.send(message)
    const [response]=await reply
    const b=Buffer.from(response.data)
    assert.equal(b.length,16)
    assert.equal(b.readBigInt64BE(),i)
    assert.equal(b.readBigInt64BE(8),total)
  }
  const closed=once(ws,'close')
  ws.close(1000)
  const [event]=await closed
  assert.equal(event.code,1000)
  console.log('WebSocket state verified through 200 updates and normal close')
})
