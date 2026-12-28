import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {lines,median,near,read,table} from './trial-tables.mjs'

const dir=process.argv[2] ?? 'benchmarks/results/windows-io'
const out=['# Windows I/O measurements','',
  'Each runner compares both server modes in fresh .NET 11 processes with Server GC. Order 01 starts with a 64-byte receive and 10 starts with a zero-byte notification. The echo test changes the client transport only. These are diagnostic measurements.','']
const idle=table(out,'Order','IOCP read','Idle RSS MiB','Managed heap KiB','Process threads','Rill threads','Server CPU µs/update','Worker CPU µs/update')
const traffic=[],echo=[]
const f=x=>x.toFixed(2)
for(const order of ['01','10']) {
  const path=join(dir,order)
  const m=lines(path,'manifest.txt')
  assert.match(m[0],new RegExp('^revision=[a-f0-9]{40} order='+order+' workers=2 server_gc=1$'))
  assert.ok(m[1] && m[2].includes('Windows') && m[3].startsWith('11.') && m[4].startsWith('Microsoft.NETCore.App 11.'))
  for(const hash of m.slice(5)) assert.match(hash,/^[A-F0-9]{64}$/)
  assert.equal(m.length,7)
  for(const mode of order) {
    const label=mode==='0'?'64 B':'0 B'
    const samples=read(path,'threads-'+mode)
    assert.deepEqual(samples.map(t=>t.mode),['start','idle','idle','updated','closed'])
    assert.deepEqual(samples.map(t=>t.active),[0,1024,4096,4096,0])
    assert.deepEqual(samples.map(t=>t.verified),[0,0,0,131072,0])
    for(const t of samples) {
      assert.equal(t.engine,mode==='0'?'iocp':'iocp-zero')
      assert.ok(t.workers===2 && t.rill_threads===3 && t.process_threads>=3 && t.rss_bytes>t.heap_bytes && t.heap_bytes>0)
    }
    const a=samples[2],b=samples[3]
    assert.ok(a.gen0>samples[1].gen0 && b.gen0>=a.gen0 && b.process_ms>a.process_ms && b.workers_ms>a.workers_ms)
    idle(order,label,f(a.rss_bytes/1048576),f(a.heap_bytes/1024),a.process_threads,a.rill_threads,
      f((b.process_ms-a.process_ms)*1000/b.verified),f((b.workers_ms-a.workers_ms)*1000/b.verified))
    const bench=read(path,'bench-'+mode)
    assert.deepEqual(bench.map(t=>t.work),['redis','http','ws'])
    for(const t of bench) {
      assert.ok(t.workers===2 && t.policy==='Balanced' && t.clients===({redis:24,http:8,ws:1024})[t.work] &&
        t.slowest_client_ops>0 && t.slowest_client_ops<=t.fastest_client_ops && t.operations>0 &&
        t.seconds>=(t.work==='ws'?4:3) && t.p50_us<=t.p99_us && t.p99_us<=t.p999_us)
      if(t.work==='ws') assert.equal(t.operations,10240)
      assert.equal(t.rx_bytes,t.operations*(t.work==='http'?41:22))
      assert.equal(t.tx_bytes,t.operations*({redis:71,http:1048660,ws:18})[t.work])
      near(t.ops_s,t.operations/t.seconds)
      near(t.cpu_us_op,t.cpu_s*1e6/t.operations)
      near(t.body_gbps,t.ops_s*8e-9*({redis:64,http:1048576,ws:16})[t.work])
      traffic.push([order,label,t.work,Math.round(t.ops_s),t.body_gbps.toFixed(t.work==='ws'?6:2),t.p99_us,
        f(t.cpu_us_op),t.alloc_B_op.toFixed(5),t.gen0])
    }
  }
  const records=read(path,'echo')
  assert.equal(records.length,8)
  for (const [i,t] of records.entries()) {
    assert.equal(t.run,1+(i>>1))
    assert.equal(t.engine,['iocp','rio','rio','iocp'][i%4])
    assert.ok(t.frames===65536 && t.frame_bytes===64 && +t.completions>=2*t.frames &&
      t.seconds>0 && t.client_kernel_user_ms>0 && t.p50_us<=t.p99_us && t.p99_us<=t.p999_us)
    assert.equal(t.registered_bytes,t.engine==='rio'?4096:0)
  }
  for(const engine of ['iocp','rio']) {
    const group=records.filter(t=>t.engine===engine)
    echo.push([order,engine,Math.round(median(group,t=>t.frames/t.seconds)),
      f(median(group,t=>t.client_kernel_user_ms*1000/t.frames)),median(group,t=>t.p50_us),median(group,t=>t.p99_us)])
  }
}
out.push('','Each memory probe collects before the idle snapshot at 4,096 WebSockets. CPU covers 131,072 subsequent updates with no forced collections. The three separate workload runs below use 24 Redis clients, eight HTTP clients and 128 active WebSockets among 1,024 connected. WebSocket p99 starts at the scheduled tick. Allocation includes sampling.','')
const row=table(out,'Order','IOCP read','Work','Ops/s','Payload Gbit/s','p99 µs','CPU µs/op','Process B/op','Gen 0')
for(const record of traffic) row(...record)
out.push('','## Serial echo clients','',
  'Medians of four runs per client. One connection, 65,536 checked 64-byte round trips per run after 4,096 warm-up frames. Both clients await one IOCP packet per submission. The RIO client also dequeues its registered completion. CPU covers only the issuing thread.','')
const serial=table(out,'Runner','Client','Echoes/s','Client CPU µs/echo','p50 µs','p99 µs')
for(const record of echo) serial(...record)
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
