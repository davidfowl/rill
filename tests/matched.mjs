// Independent wire checks for the Linux benchmark peers. Run after build-matched.sh.
import { strict as assert } from 'node:assert'
import { execFileSync, spawn } from 'node:child_process'
import { createHash, randomBytes } from 'node:crypto'
import { once } from 'node:events'
import { readFileSync, readdirSync } from 'node:fs'
import { createConnection } from 'node:net'
import { resolve } from 'node:path'
import { createInterface } from 'node:readline'
import { setTimeout as delay } from 'node:timers/promises'

const assets = resolve('artifacts/peers')
const timeout = 1000
const peers = process.argv.includes('--poll-trial') ? ['aot-speed'] : ['rill', 'tokio', 'cpp']
if (process.argv.includes('--shared')) {
  assert.ok(!process.argv.includes('--placed'), 'These peers use a shared CPU mask')
  peers.push('libuv', 'netty', 'kestrel')
}
if (process.argv.includes('--aot')) peers.push('aot')
if (process.argv.includes('--aot-reuse')) peers.push('aot-reuse')
if (process.argv.includes('--aot-speed-reuse')) peers.push('aot-speed-reuse')
if (process.argv.includes('--aot-dispatch')) peers.push('aot-dispatch')
if (process.argv.includes('--aot-speed')) peers.push('aot-speed')
if (process.argv.includes('--aot-small')) peers.push('aot-small')

function affinity(path) {
  return /^Cpus_allowed_list:\s*(.+)$/m.exec(readFileSync(path+'/status','utf8'))[1]
}
const placed = process.argv.includes('--placed')
if (placed) {
  const cpus = affinity('/proc/self').split(',').flatMap(part => {
    const [a,b=a] = part.split('-').map(Number)
    return Array.from({length:b-a+1},(_,i)=>i+a)
  })
  assert.ok(cpus.length >= 2, 'Placement tests require two allowed CPUs')
  process.env.RILL_NET_CPUS = process.env.RILL_WS_WORKER_CPUS = cpus.slice(0,2).join(',')
}

async function serve(peer, work, test) {
  const idle = work === 'ws' ? String(timeout) : '0'
  const commands = {
    rill: ['dotnet', 'benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll',
      'serve', work, 'Balanced', '2', '0'],
    aot: [assets+'/aot/RillAot', work, '2'],
    'aot-reuse': [assets+'/aot-reuse/RillAot', work, '2'],
    'aot-speed-reuse': [assets+'/aot-speed-reuse/RillAot', work, '2'],
    'aot-dispatch': [assets+'/aot-dispatch/RillAot', work, '2'],
    'aot-speed': [assets+'/aot-speed/RillAot', work, '2'],
    'aot-small': [assets+'/aot-small/RillAot', work, '2'],
    libuv: [assets+'/uv-matched', work, '2', assets, idle],
    netty: ['java', '-cp', assets+'/netty:'+assets+'/netty/*', 'MatchedPeer', work, '2', assets, idle],
    kestrel: ['dotnet', 'benchmarks/peers/Kestrel/bin/Release/net11.0/Rill.KestrelPeer.dll', work, '2', assets, idle],
    tokio: [assets+'/rust/release/tokio-matched', work, '2', assets, idle],
    cpp: [assets+'/cpp-matched', work, '2', assets, idle]
  }
  const [cmd, ...args] = commands[peer]
  const env = { ...process.env, LD_LIBRARY_PATH: assets, DOTNET_gcServer: '1',
    RILL_API: 'matched', RILL_IDLE_MS: idle }
  const child = spawn(cmd, args, { stdio: ['pipe', 'pipe', 'inherit'], env })
  const exited = once(child, 'exit')
  const watchdog = setTimeout(() => child.kill(), 20000)
  try {
    const lines = createInterface({ input: child.stdout })
    const [text] = await Promise.race([once(lines, 'line'), exited.then(() => { throw Error('Early exit') })])
    const port = Number(text)
    assert.ok(port > 0)
    const pinned = work === 'ws' ? env.RILL_WS_WORKER_CPUS : env.RILL_NET_CPUS
    if (pinned) {
      const path = '/proc/'+child.pid+'/task'
      const masks = new Set()
      for (const tid of readdirSync(path)) {
        try { masks.add(affinity(path+'/'+tid)) }
        catch (e) { if (e.code !== 'ENOENT' && e.code !== 'ESRCH') throw e }
      }
      for (const cpu of pinned.split(','))
        assert.ok(masks.has(cpu), peer+' has no thread pinned to CPU '+cpu)
    }
    await test(async action => {
      const socket = createConnection({ host: '127.0.0.1', port })
      socket.setNoDelay(true)
      socket.setTimeout(5000, () => socket.destroy(Error('Stalled connection')))
      try {
        await once(socket, 'connect')
        const chunks = socket[Symbol.asyncIterator]()
        let pending = Buffer.alloc(0)
        async function expect(bytes) {
          const expected = Buffer.from(bytes)
          while (pending.length < expected.length) {
            const { done, value } = await chunks.next()
            assert.equal(done, false, 'Unexpected EOF')
            pending = pending.length ? Buffer.concat([pending, value]) : value
          }
          assert.ok(pending.subarray(0, expected.length).equals(expected), 'Unexpected response')
          pending = pending.subarray(expected.length)
        }
        async function eof() {
          assert.equal(pending.length, 0)
          assert.equal((await chunks.next()).done, true, 'Expected EOF')
        }
        await action(data => socket.write(data), expect, eof)
      } finally {
        socket.destroy()
      }
    })
  } finally {
    child.stdin.end()
    const [code] = await exited
    clearTimeout(watchdog)
    assert.equal(code, 0)
  }
  console.log(peer, work, 'passed')
}

function frame(sequence, delta) {
  const data = Buffer.alloc(22)
  data.set([0x82, 0x90])
  data.set(randomBytes(4), 2)
  data.writeBigInt64BE(sequence, 6)
  data.writeBigInt64BE(delta, 14)
  for (let i = 0; i < 16; i++) data[6+i] ^= data[2+(i%4)]
  return data
}

function reply(sequence, total) {
  const data = Buffer.alloc(18)
  data.set([0x82, 16])
  data.writeBigInt64BE(sequence, 2)
  data.writeBigInt64BE(total, 10)
  return data
}

async function upgrade(write, expect) {
  const key = randomBytes(16).toString('base64')
  const accept = createHash('sha1').update(key+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64')
  write('GET /state HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n')
  await delay(10)
  write('Sec-WebSocket-Key: '+key+'\r\nSec-WebSocket-Version: 13\r\n\r\n')
  await expect('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: '+accept+'\r\n\r\n')
}

for (const peer of peers) {
  await serve(peer, 'http', async connect => {
    await connect(async (write, expect) => {
      write('GET /obj')
      await delay(10)
      write('ect HTTP/1.1\r\nHost: localhost\r\n\r\nGET /probe HTTP/1.1\r\nHost: localhost\r\n\r\n')
      await expect(readFileSync(assets+'/http.bin'))
      await expect('HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok')
    })
  })
  await serve(peer, 'redis', async connect => {
    const keys = Array.from({length: 32}, (_, i) => ['000','999','042'][i%3])
    const batch = keys.map(key => '*2\r\n$3\r\nGET\r\n$3\r\n'+key+'\r\n').join('')
    const records = readFileSync(assets+'/redis.bin')
    await connect(async (write, expect) => {
      write(batch.slice(0, 317))
      await delay(10)
      write(batch.slice(317))
      for (const key of keys) await expect(records.subarray(Number(key)*71, (Number(key)+1)*71))
    })
    // Delay reads on more sockets than there are workers. A reply borrowed
    // by a slow socket must survive writes to other sockets on the same worker.
    await Promise.all(['001','112','223','334'].map((key,i) => connect(async (write, expect) => {
      const record = records.subarray(Number(key)*71, (Number(key)+1)*71)
      const chunk = Buffer.concat(Array(16*16).fill(record))
      write(('*2\r\n$3\r\nGET\r\n$3\r\n'+key+'\r\n').repeat(16*4096))
      await delay(50+20*i)
      for (let n=0; n<256; n++) await expect(chunk)
    })))
    await connect(async (write, _, eof) => {
      write(batch.slice(0, 352).replace('000', 'a00'))
      await eof()
    })
  })
  await serve(peer, 'ws', async connect => {
    // Keep the benchmark upgrade grammar identical across providers.
    const valid = 'dGhlIHNhbXBsZSBub25jZQ=='
    for (const key of [valid, '!'+valid.slice(1), valid.slice(0,21)+'R==', valid.slice(0,22)+'A=']) {
      await connect(async (write, expect, eof) => {
        write('GET /state HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n'+
          'Sec-WebSocket-Key: '+key+'\r\nSec-WebSocket-Version: 13\r\n\r\n')
        if (key === valid) {
          await expect('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n'+
            'Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n')
          write(Buffer.concat([Buffer.from([0x88,0x80]),randomBytes(4)]))
          await expect([0x88,0])
        }
        await eof()
      })
    }
    await connect(async (write, expect, eof) => {
      await upgrade(write, expect)
      const first = frame(1n, -11n)
      write(first.subarray(0, 8))
      await delay(10)
      write(Buffer.concat([first.subarray(8), frame(2n, 3n), Buffer.from([0x88, 0x80]), randomBytes(4)]))
      await expect(reply(1n, -11n))
      await expect(reply(2n, -8n))
      await expect([0x88, 0])
      await eof()
    })
    for (const bad of [frame(3n, -1n), frame(2n, 1n), Buffer.from([0x82, 16, 0, 0, 0, 0])]) {
      await connect(async (write, expect, eof) => {
        await upgrade(write, expect)
        const max = (1n << 63n) - 1n
        write(frame(1n, max))
        await expect(reply(1n, max))
        write(bad)
        await eof()
      })
    }
    await connect(async (write, expect, eof) => {
      await upgrade(write, expect)
      await delay(600)
      const reset = performance.now()
      write(frame(1n, 7n))
      await expect(reply(1n, 7n))
      await delay(600)
      write(frame(2n, 1n).subarray(0, 12))
      await eof()
      const elapsed = performance.now() - reset
      assert.ok(elapsed >= timeout - 2 && elapsed < timeout + 500, 'Complete frames alone must refresh idle time, got '+elapsed+' ms')
    })
  })
}

// In the placed CI job verify the real client and both CPU clocks too.
if (placed) {
  const app = 'benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll'
  const network = (...args) => execFileSync('dotnet',[app,'network',...args], {
    encoding:'utf8',timeout:30000,env:{...process.env,RILL_GC:'server'}
  }).trim().split(',')
  const keys = network('header')
  for (const work of ['http','redis']) {
    const fields = network('match-rill',work,'2','1','1','1')
    assert.equal(fields.length,keys.length)
    const t = Object.fromEntries(keys.map((key,i)=>[key,fields[i]]))
    assert.equal(t.layout,'paired')
    assert.equal(t.work,work)
    assert.equal(+t.clients,work==='http'?8:24)
    assert.ok(+t.operations>0 && +t.operations%(work==='http'?1:16)===0)
    assert.ok(+t.slowest_client_ops>0 && +t.slowest_client_ops * +t.clients<=+t.operations)
    assert.ok(+t.fastest_client_ops * +t.clients>=+t.operations)
    assert.ok(+t.cpu_s>0 && +t.client_cpu_s>0 && +t.server_user_s<=+t.cpu_s && +t.client_user_s<=+t.client_cpu_s)
    assert.ok(Math.abs(+t.ops_s * +t.seconds - +t.operations)<0.001)
    console.log('Verified '+work+' progress and paired CPU counters')
  }
}

// Exercise the process launcher separately. Keep verified TCP round trips
// and silent deadline expiry in this check, without asserting a speed on CI.
if (process.argv.includes('--shared')) {
  const app = 'benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll'
  const pressure = (...args) => execFileSync('dotnet',[app,'pressure',...args], {
    encoding:'utf8', timeout:45000,
    env:{...process.env,RILL_GC:'server',RILL_WS_ORDER:'shuffle',RILL_WS_IDLE_MS:'3000'}
  }).trim().split(',')
  const keys = pressure('header')
  for (const peer of ['libuv','netty','kestrel']) {
    const name = 'match-'+peer
    const fields = pressure(name,'1024','4','2','1','2','2','16','1','buffer','20000')
    assert.equal(fields.length,keys.length)
    const t = Object.fromEntries(keys.map((key,i)=>[key,fields[i]]))
    assert.equal(t.engine,name)
    assert.equal(+t.updates,80000)
    assert.equal(+t.expired,1) // one silent connection per 1,024
    assert.ok(+t.least>0 && +t.cpu_s>0 && +t.client_cores>0 && +t.rss_after_MiB>0)
    console.log('Verified '+name+' deadlines, both CPU clocks and 80,000 updates')
  }
}
