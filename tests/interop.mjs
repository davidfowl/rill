// Independent application clients. These smoke checks are separate from the native C# load generator.
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import assert from 'node:assert/strict'
import { createInterface } from 'node:readline'
import { createHash } from 'node:crypto'
import { createConnection } from 'node:net'

// Only for a server that hangs. Node itself can stand still for 20 s at its first fetch on a
// busy Windows machine, whatever it talks to, so a short limit fails without a reason.
const limit = 60_000

const samples = process.argv.includes('--samples')
const projects = { bulk: 'Rill.Bulk', http: 'Rill.Http', redis: 'Rill.Redis', ws: 'Rill.WebSockets' }
async function server(work, test) {
  const project = projects[work]
  const args = samples
    ? ['samples/'+project+'/bin/Release/net11.0/'+project+'.dll','0']
    : ['benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll','serve',work,'Balanced','2','0']
  const child = spawn('dotnet', args, {stdio:['pipe','pipe','inherit'],env:{...process.env,DOTNET_gcServer:'1'}})
  let stopped=false, failure
  const timeout=setTimeout(()=>{ stopped=true; child.kill() },limit)
  const exited=once(child,'exit')
  try {
    const lines=createInterface({input:child.stdout})[Symbol.asyncIterator]()
    const next=async ()=>{
      const {value,done}=await lines.next()
      assert.ok(!done,'Server exited early')
      return value
    }
    const line=await next()
    const port = samples ? /^Listening on 127\.0\.0\.1:(\d+)\./.exec(line)?.[1] : line
    assert.ok(Number(port)>0)
    async function stats(afterTraffic) {
      child.stdin.write('stats\n')
      const summary=await next()
      assert.match(summary,/^server accepted=\d+ active=\d+ rejected=0 faults=0$/)
      assert.equal(!summary.startsWith('server accepted=0 '),afterTraffic)
      let input=0, output=0
      for (let i=0;i<2;i++) {
        const worker=await next()
        assert.ok(worker.startsWith('worker='+i+' '))
        assert.match(worker,/runnable=\d+ outstanding_io=- wake_in_ms=/)
        const [,read,written]=/read_bytes=(\d+) written_bytes=(\d+)$/.exec(worker)
        input+=Number(read)
        output+=Number(written)
      }
      assert.equal(input>0,afterTraffic)
      assert.equal(output>0,afterTraffic)
    }
    if (samples) await stats(false)
    await test('127.0.0.1:'+port)
    if (samples) await stats(true)
  } catch (error) {
    failure=error
  }
  child.stdin.end()
  const [code]=await exited
  clearTimeout(timeout)
  if (stopped) throw new Error(`The ${work} server was stopped after ${limit/1000} s`,{cause:failure})
  if (failure) throw failure
  assert.equal(code,0)
}
await server('http',async host=>{
  const probe = await fetch('http://'+host+'/probe')
  assert.equal(probe.status, 200)
  assert.equal(await probe.text(), 'ok')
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

  const echo=new WebSocket('ws://'+host+'/echo')
  echo.binaryType='arraybuffer'
  await once(echo,'open')
  const payload=Buffer.alloc(1024*1024+1)
  for(let i=0;i<payload.length;i++) payload[i]=(i*31) ^ (i>>>8)
  for(const data of ['', 'é水🐟'.repeat(8193), payload, Buffer.alloc(0)]){
    const reply=once(echo,'message')
    echo.send(data)
    const [response]=await reply
    if(typeof data==='string') assert.equal(response.data,data)
    else assert.ok(Buffer.from(response.data).equals(data))
  }
  const ending=once(echo,'close')
  echo.close(1000,'done ✓')
  const [goodbye]=await ending
  assert.equal(goodbye.code,1000)
  assert.equal(goodbye.reason,'done ✓')
  console.log('WebSocket echo verified empty messages, Unicode, 1 MiB binary data and a UTF-8 close reason')
})

await server('redis',async host=>{
  const socket = createConnection({host:'127.0.0.1', port:Number(host.split(':')[1])})
  try {
    await once(socket,'connect')
    // Split the first request, then exceed the 16-command response batch.
    const request = key => '*2\r\n$3\r\nGET\r\n$3\r\n'+key+'\r\n'
    const keys = Array.from({length:35}, (_,i)=>['000','042','999'][i%3])
    const bytes = keys.map(request).join('')
    socket.setNoDelay(true)
    socket.write(bytes.slice(0,9))
    await new Promise(resolve=>setTimeout(resolve,10))
    socket.write(bytes.slice(9))
    const expected = keys.length * 71
    let received = Buffer.alloc(0)
    for await (const chunk of socket) {
      received = Buffer.concat([received,chunk])
      if (received.length >= expected) break
    }
    assert.equal(received.length,expected)
    const values = new Map()
    keys.forEach((key,i)=>{
      const record = received.subarray(71*i,71*(i+1))
      assert.equal(record.toString('ascii',0,5),'$64\r\n')
      assert.equal(record.toString('ascii',69),'\r\n')
      const value = record.subarray(5,69).toString('hex')
      if (values.has(key)) assert.equal(value,values.get(key))
      values.set(key,value)
    })
    assert.equal(new Set(values.values()).size,3)
    console.log('RESP verified 35 pipelined GETs across three keys')
  } finally { socket.destroy() }
})

if (samples) await server('bulk',async host=>{
  const socket = createConnection({host:'127.0.0.1', port:Number(host.split(':')[1])})
  try {
    await once(socket,'connect')
    socket.setNoDelay(true)
    socket.write('$65536\r')
    socket.write('\n')
    socket.write(Buffer.alloc(65536, 10))
    socket.write('\r')
    socket.write('\n$0\r\n\r\n$5\r\na\nb\nc\r\n')
    const expected = ':65536\r\n:0\r\n:2\r\n'
    let received = ''
    for await (const chunk of socket) {
      received += chunk.toString('ascii')
      if (received.length >= expected.length) break
    }
    assert.equal(received,expected)
    console.log('Streaming RESP verified a 64 KiB body, empty frame and pipelined follow-up')
  } finally { socket.destroy() }
})
