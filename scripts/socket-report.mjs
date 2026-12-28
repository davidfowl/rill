// After receive-report.mjs validates the complete, paired application runs.
import assert from 'node:assert/strict'
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2]
const read=name=>readFileSync(join(dir,name),'utf8').trim()
const manifest=read('manifest.txt').split('\n')
assert.match(manifest[0],/^source=[a-f0-9]{40} runtime=[a-f0-9]{40} cpus=\d+,\d+,\d+,\d+ layout=paired rounds=5 warm=2 seconds=4 policy=SCHED_BATCH$/)
assert.equal(new Set(manifest[0].match(/cpus=([\d,]+)/)[1].split(',')).size,4)
assert.equal(manifest[1],'study=socketcalls version=working workers=4 offer=315000 pacing=pooled-sleep')
assert.match(manifest[2],/^build=optimized provider=nettle /)
assert.ok(manifest.some(l=>l.startsWith('Microsoft.NETCore.App 11.')))
const builds=['binder','direct','bridge']
function hash(file){
  const lines=manifest.filter(l=>l.endsWith('  '+file))
  assert.equal(lines.length,1,file)
  assert.match(lines[0],/^[a-f0-9]{64}  /)
  return lines[0].slice(0,64)
}
for(const file of ['probe/SocketCalls','artifacts/peers/aot-speed/RillAot']){
  assert.equal(new Set(builds.map(b=>hash(b+'/'+file))).size,3)
}
assert.equal(hash('binder/src/Rill/Native.cs'),hash('direct/src/Rill/Native.cs'))
assert.notEqual(hash('binder/src/Rill/Native.cs'),hash('bridge/src/Rill/Native.cs'))
function csv(name){
  const [header,...lines]=read(name+'.csv').split('\n'), columns=header.split(',')
  return lines.map(line=>{
    const fields=line.split(',')
    assert.equal(fields.length,columns.length)
    return Object.fromEntries(columns.map((key,i)=>[key,fields[i]!==''&&Number.isFinite(+fields[i])?+fields[i]:fields[i]]))
  })
}
const asm=read('wrappers.asm')
const sizes=new Map()
for(const [,build,method,bytes] of asm.matchAll(/^; (\w+) (\w+) (\d+) bytes$/gm)){
  assert.ok(+bytes>0)
  sizes.set(build+'/'+method,+bytes)
}
assert.equal(sizes.size,8)
const lines=['# Native socket calls','',
  'The diagnostic runs on one logical CPU. Empty reads require EAGAIN. Zero-length sends put no data on the wire. Peek checks 22 queued bytes with MSG_PEEK. TCP sends 22 bytes, reads them, sends 18 back and verifies both directions. It includes both TCP endpoints. Each interval follows 1,024 warm-up iterations.','',
  'Times are median nanoseconds over 12 fresh processes. All timed loops must report zero managed bytes. Code sizes are bytes from the separate optimized server executable. The bridge column counts the two additional native functions together. Caller code and linked libc are outside those sizes.','',
  '| Build | Empty read | Zero send | Peek | TCP exchange | Receive stub | Send stub | Native bridge |',
  '|---|---:|---:|---:|---:|---:|---:|---:|']
const probe=csv('probe')
assert.equal(probe.length,144)
const median=a=>{
  assert.ok(a.length && a.every(Number.isFinite))
  a.sort((x,y)=>x-y)
  return (a[Math.floor((a.length-1)/2)]+a[Math.floor(a.length/2)])/2
}
const names={binder:'Rill',direct:'Direct',bridge:'Bridge'}
for(const build of builds){
  const times=[]
  for(const op of ['empty','send0','peek','tcp']){
    const records=probe.filter(p=>p.profile===build && p.operation===op)
    assert.deepEqual(records.map(t=>t.run),Array.from({length:12},(_,i)=>i+1))
    for(const t of records){
      assert.ok(t.frequency===1e9 && Number.isSafeInteger(t.ticks) && t.ticks>0 && t.allocated_B===0)
      assert.equal(t.calls,op==='tcp'?16384:131072)
    }
    times.push(median(records.map(t=>t.ticks/t.calls)).toFixed(2))
  }
  const size=fn=>{const v=sizes.get(build+'/'+fn);assert.ok(v);return v}
  const stub='Rill_Rill_Native__'+(build==='bridge'?'rill_':'')
  const bridge=build==='bridge'?size('rill_recv')+size('rill_send'):0
  lines.push('| '+[names[build],...times,size(stub+'recv'),size(stub+'send'),bridge].join(' | ')+' |')
}
lines.push('','## Application results against normal binding','',
  'Median percentage change within the same round. Positive rates mean more verified work, negative CPU means less CPU per operation. CPU and p99 for scheduled arrivals include drain. The scheduled rate counts only replies verified by four seconds. At a capped offer small rate differences can reflect the last handful of replies.','',
  '| Workload | Build | Rate | Rate wins | Server CPU | CPU wins | Server user CPU | Client CPU | p99 |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|')
const pressure=csv('pressure'),network=csv('network')
for(const [mode,rows] of [['Saturated WS',pressure.filter(r=>r.rate===0)],['315K/s WS',pressure.filter(r=>r.rate===315000)],
    ['HTTP',network.filter(r=>r.work==='http')],['Redis',network.filter(r=>r.work==='redis')]]){
  const ws=mode.endsWith('WS'), fixed=mode==='315K/s WS'
  const rate=t=>fixed?t.verified_by_end/4:ws?t.updates_s:t.ops_s
  const cost=t=>ws?t.cpu_us_update:t.cpu_us_op
  const user=t=>t.server_user_s/(ws?t.updates:t.operations)
  const client=t=>ws?t.client_us_update:t.client_us_op
  const latency=t=>fixed?t.scheduled_p99_us:t.p99_us
  assert.equal(rows.length,25)
  const group=p=>rows.filter(r=>r.profile===p)
  for(const profile of [...builds,'cpp','tokio']){
    assert.deepEqual(group(profile).map(t=>t.run),[1,2,3,4,5])
    assert.equal(new Set(group(profile).map(t=>rows.indexOf(t)%5)).size,5)
  }
  for(const build of builds.slice(1)){
    const base=group('binder'), test=group(build)
    const delta=fn=>median(test.map((t,i)=>100*(fn(t)/fn(base[i])-1))).toFixed(2)+'%'
    const wins=(fn,sign)=>test.filter((t,i)=>sign*(fn(t)-fn(base[i]))>0).length+'/5'
    lines.push('| '+[mode,names[build],delta(rate),wins(rate,1),delta(cost),wins(cost,-1),delta(user),delta(client),delta(latency)].join(' | ')+' |')
  }
}
writeFileSync(join(dir,'calls.md'),lines.join('\n')+'\n')
