// Compare paired runs, never use the traced or sampled rates in this table.
import {existsSync,readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir=process.argv[2]??'artifacts/tokio-cpu'
const read=file=>readFileSync(join(dir,file),'utf8')
function rows(file) {
  const [header,...lines]=read(file).trim().split('\n')
  const fields=header.split(',')
  return lines.map(line=>{
    const parts=line.split(',')
    assert.equal(fields.length,parts.length,line)
    return Object.fromEntries(fields.map((key,i)=>[key,parts[i] && Number.isFinite(+parts[i]) ? +parts[i] : parts[i]]))
  })
}
const [,a,b,c,d]=read('manifest.txt').match(/^revision=[a-f0-9]{40} client=(\d+),(\d+) server=(\d+),(\d+) rounds=3 workers=2 policy=other$/m)??[]
assert.equal(new Set([a,b,c,d].map(Number)).size,4)
const profiles=['rill','tokio']
if (existsSync(join(dir,'counters.csv'))) {
  const counters=rows('counters.csv')
  const trials=rows('diagnostics.csv')
  assert.equal(counters.length,60)
  assert.equal(trials.length,12)
  const output=[]
  output.push('# Hardware counters per completed send','',
    'Separate diagnostic rotation. Each server contributes three 2.5-second intervals per mode. Every interval counts user and kernel events and successful 18-byte sendto returns on the same server threads. The syscall tracepoint adds overhead. Medians are computed after normalizing each interval.','',
    '| Offer | Stack | Median sends | User cycles | Kernel cycles | Total cycles | User instructions | Kernel instructions |',
    '|---|---|---:|---:|---:|---:|---:|---:|')
  for (const rate of [0,315000]) for (const profile of profiles) {
    const selected=trials.filter(t=>t.rate===rate && t.profile===profile)
    assert.deepEqual(selected.map(t=>t.run),[1,2,3])
    for (const t of selected) {
      assert.deepEqual([t.mode,t.clients,t.expired,t.workers,t.senders,t.window,t.refill,t.ordering,t.completions,t.pacing],
        ['counters',4096,4,2,2,16,rate?16:1,'shuffle','fifo',rate?'pooled-batch':'unpaced'])
      assert.equal(t.engine,profile==='rill'?'match-aot-speed-wheel':'match-tokio')
      assert(t.least>0 && t.seconds>=4 && t.cpu_s>0 && t.updates>0)
      if (rate) assert.equal(t.updates,rate*4)
      const samples=counters.filter(s=>s.rate===rate && s.profile===profile && s.run===t.run)
      assert.equal(samples.length,5)
      const event=key=>{
        const s=samples.find(s=>s.event===key)
        assert(s && s.running_pct>=99 && s.active_ns>0 && s.value>0,key)
        return s.value
      }
      t.sends=event('syscalls:sys_exit_sendto')
      assert(t.sends<t.updates)
      for (const key of ['cycles:u','cycles:k','instructions:u','instructions:k']) t[key]=event(key)/t.sends
      t.total=t['cycles:u']+t['cycles:k']
    }
    const med=key=>Math.round(selected.map(t=>t[key]).sort((a,b)=>a-b)[1])
    output.push('| '+[rate||'Saturated',profile,...['sends','cycles:u','cycles:k','total','instructions:u','instructions:k'].map(med)].join(' | ')+' |')
  }
  writeFileSync(join(dir,'summary.md'),output.join('\n')+'\n')
  console.log('Checked 12 server counter intervals with 5 simultaneous events each')
  process.exit(0)
}
const pressure=rows('pressure.csv'), traces=rows('trace.csv'), diagnostics=rows('diagnostics.csv')
const cpu=rows('cpu.csv'), hardware=rows('hardware.csv')
assert.equal(pressure.length,12)
const output=['# Rill and Tokio on stateful WebSockets','',
  `Client CPUs ${a},${b}. Server CPUs ${c},${d}. Medians of three untraced trials. Rates at saturation include all replies. The 315K/s rate counts updates verified within the four-second schedule. CPU includes the drain. User and system costs use process counters. Component medians may not sum to the median total.`,'',
  '| Mode | Stack | k/s | Range k/s | Server cores | Server µs | Server user µs | Server system µs | Client cores | Client µs | Client system µs | Server voluntary switches / 1K | Client voluntary switches / 1K | From encode p99 µs | Scheduled p99 ms |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
for (const t of diagnostics) {
  assert(profiles.includes(t.profile) && ['trace','profile'].includes(t.mode))
  assert.deepEqual([t.clients,t.expired,t.workers,t.senders,t.least>0,t.seconds>=4],[4096,4,2,2,true,true])
  if (t.rate) assert.equal(t.updates,9*315000)
}
for (const rate of [0,315000]) for (const profile of profiles) {
  const trials=pressure.filter(t=>t.profile===profile && t.rate===rate)
  assert.deepEqual(trials.map(t=>t.run),[1,2,3])
  for (const t of trials) {
    assert.equal(t.engine,profile==='rill'?'match-aot-speed-wheel':'match-tokio')
    assert.deepEqual([t.clients,t.expired,t.idle_ms,t.ordering,t.masks,t.completions,t.workers,t.senders,t.window,t.refill,t.pacing],
      [4096,4,3000,'shuffle','buffer','fifo',2,2,16,rate?16:1,rate?'pooled-batch':'unpaced'])
    assert(t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates && t.seconds>=4)
    if (rate) {
      assert.equal(t.updates,rate*4)
      assert(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates)
      assert(t.scheduled_p99_us>=t.p99_us && t.scheduled_p99_us>=t.dispatch_p99_us)
      t.scheduled=t.scheduled_p99_us/1000
    }
    const scale=1e6/t.updates
    assert(Math.abs(t.cpu_us_update-t.cpu_s*scale)<1e-6 && Math.abs(t.server_cores*t.seconds-t.cpu_s)<1e-6)
    assert(Math.abs(t.client_us_update-t.client_cores*t.seconds*scale)<1e-6)
    t.speed=rate?t.verified_by_end/4000:t.updates_s/1000
    t.user=t.server_user_s*scale
    t.system=t.cpu_us_update-t.user
    t.clientSystem=t.client_us_update-t.client_user_s*scale
    assert(t.user>0 && t.system>0 && t.clientSystem>0)
    t.voluntary=t.server_voluntary*scale/1000
    t.clientSwitch=t.client_voluntary*scale/1000
  }
  const values=k=>trials.map(t=>t[k]).sort((x,y)=>x-y)
  const median=(k,p=2)=>{
    const list=values(k)
    assert(list.every(Number.isFinite),k)
    return list[1].toFixed(p)
  }
  const range=values('speed')
  output.push('| '+[rate?'315K/s':'Saturated',profile,median('speed'),range[0].toFixed(2)+'–'+range[2].toFixed(2),
    median('server_cores'),median('cpu_us_update'),median('user'),median('system'),median('client_cores'),median('client_us_update'),
    median('clientSystem'),median('voluntary',1),median('clientSwitch',1),median('p99_us',0),rate?median('scheduled',1):'—'].join(' | ')+' |')
}
output.push('','## Saturation under strace','',
  'A separate attachment per server for 1.5 seconds. The counts include completed calls only. The two ends of the sampling window may split a request and reply. Tracing can change both scheduling and the number of events returned by epoll.','',
  '| Stack | 22 B receives | 18 B sends | Empty reads | Epoll calls | Events / call | Epoll / 1K sends | Epoll ctl | Futex calls |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|')
for (const profile of profiles) {
  assert.equal(diagnostics.filter(t=>t.profile===profile && t.mode==='trace' && t.rate===0 && t.expired===4).length,1)
  const selected=traces.filter(t=>t.profile===profile)
  const sum=(match,weight=t=>t.count)=>selected.filter(match).reduce((a,t)=>a+weight(t),0)
  const poll=t=>/^epoll_(p?wait2?)$/.test(t.call)
  const calls=sum(poll), events=sum(t=>poll(t)&&Number.isInteger(t.result),t=>t.count*t.result)
  const sends=sum(t=>t.call==='sendto'&&t.result===18)
  const receives=sum(t=>t.call==='recvfrom'&&t.result===22)
  assert(sends>1000 && receives>1000 && calls>0 && events>0)
  output.push('| '+[profile,receives,sends,sum(t=>t.call==='recvfrom'&&t.result==='EAGAIN'),calls,(events/calls).toFixed(2),
    (1000*calls/sends).toFixed(1),sum(t=>t.call==='epoll_ctl'),sum(t=>t.call==='futex')].join(' | ')+' |')
}
if (cpu.length) {
  const leaves=rows('leaves.csv')
  assert.equal(diagnostics.length,6)
  output.push('','## CPU clock samples','',
    'Fraction of on-CPU samples by process in separate profiled trials. Kernel operations are identified by syscall ancestors on the sampled stack. The remaining kernel column includes interrupts and stacks without a recognized ancestor. User samples include runtime and application code.','',
    '| Offer | Stack | Process | Samples | User % | Kernel send % | Kernel receive % | Kernel epoll % | Kernel futex % | Other kernel % | Unresolved % |',
    '|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|')
  for (const rate of [0,315000]) for (const profile of profiles) for (const who of ['server','client']) {
    const group=cpu.filter(t=>t.rate===rate && t.profile===profile && t.process===who)
    const sum=f=>group.filter(f).reduce((a,t)=>a+t.samples,0)
    const all=sum(()=>true), user=sum(t=>t.domain==='user'), unknown=sum(t=>t.domain==='unknown')
    const byCall=pattern=>sum(t=>t.domain==='kernel' && pattern.test(t.category))
    const parts=[user,byCall(/^sendto$/),byCall(/^recvfrom$/),byCall(/^epoll_/),byCall(/^futex$/)]
    assert.equal(diagnostics.filter(t=>t.mode==='profile' && t.rate===rate && t.profile===profile).length,1)
    assert(all>0)
    for (const domain of ['user','kernel']) {
      const top=leaves.filter(t=>t.rate===rate && t.profile===profile && t.process===who && t.domain===domain)
      assert(top.length>0 && top.length<=20)
      assert(top.reduce((n,t)=>n+t.samples,0)<=sum(t=>t.domain===domain))
    }
    parts.push(all-unknown-parts.reduce((a,b)=>a+b,0),unknown)
    output.push('| '+[rate||'Saturated',profile,who,all,...parts.map(n=>(100*n/all).toFixed(1))].join(' | ')+' |')
  }
}
if (hardware.some(h=>h.event.includes('sys_enter_'))) {
  output.push('','## Process tracepoint counters','',
    'Server syscall entries in a separate 1.5-second perf stat interval. Normalization uses the same interval’s sendto entry count.','',
    '| Offer | Stack | Send entries | Receives / 1K | Epoll / 1K | Futex / 1K |','|---|---|---:|---:|---:|---:|')
  for (const rate of [0,315000]) for (const profile of profiles) {
    const calls=hardware.filter(h=>h.rate===rate && h.profile===profile)
    const count=op=>calls.find(h=>h.event==='syscalls:sys_enter_'+op)?.value
    const send=count('sendto')
    if (!(send>0)) continue
    const stats=[count('recvfrom'),(count('epoll_wait')??count('epoll_pwait'))+count('epoll_pwait2'),count('futex')]
    assert(stats.every(Number.isFinite))
    output.push('| '+[rate||'Saturated',profile,send,...stats.map(n=>(1000*n/send).toFixed(2))].join(' | ')+' |')
  }
}
if (existsSync(join(dir,'windows.csv'))) {
  const windows=rows('windows.csv')
  assert.equal(windows.length,18)
  const hashes=f=>read(f).split('\n').filter(s=>/^[a-f0-9]{64} /.test(s))
  assert.deepEqual(hashes('manifest.txt'),hashes('windows.txt'))
  output.push('','## Unpaced window control','',
    'Same executable hashes and CPU masks. Separate rotation of three runs with no profiler. Depth and refill are per sender.','',
    '| Depth | Refill | Stack | k/s | Range k/s | Server µs | Client µs | Server cores | Server voluntary switches / 1K | Client voluntary switches / 1K | p99 µs |',
    '|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|')
  for (const [depth,refill] of [[16,1],[16,16],[64,1]]) for (const profile of profiles) {
    const selected=windows.filter(t=>t.profile===profile && t.window===depth && t.refill===refill)
    assert.deepEqual(selected.map(t=>t.run),[1,2,3])
    for (const t of selected) {
      assert.deepEqual([t.rate,t.clients,t.expired,t.idle_ms,t.workers,t.senders,t.ordering,t.completions,t.pacing],
        [0,4096,4,3000,2,2,'shuffle','fifo','unpaced'])
      assert.equal(t.engine,profile==='rill'?'match-aot-speed-wheel':'match-tokio')
      assert(t.least>0 && t.seconds>=4 && t.cpu_s>0 && t.updates>0)
      t.rateK=t.updates_s/1000
      t.server=t.server_voluntary*1000/t.updates
      t.client=t.client_voluntary*1000/t.updates
    }
    const values=k=>selected.map(t=>t[k]).sort((x,y)=>x-y)
    const m=(k,p=2)=>values(k)[1].toFixed(p)
    const rates=values('rateK')
    output.push('| '+[depth,refill,profile,m('rateK'),rates[0].toFixed(2)+'–'+rates[2].toFixed(2),m('cpu_us_update'),
      m('client_us_update'),m('server_cores'),m('server',1),m('client',1),m('p99_us',0)].join(' | ')+' |')
  }
}
writeFileSync(join(dir,'summary.md'),output.join('\n')+'\n')
console.log('Checked 12 untraced trials, '+diagnostics.length+' diagnostic trials and '+traces.length+' syscall records')
