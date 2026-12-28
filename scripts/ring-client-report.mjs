// Reject incomplete trials, bad wire accounting or mismatched sender totals.
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir = process.argv[2] ?? 'artifacts/ring-client'
const read = file => readFileSync(join(dir,file),'utf8')
function rows(file) {
  const [header,...lines] = read(file).trim().split('\n')
  const keys = header.split(',')
  assert.equal(new Set(keys).size,keys.length)
  return lines.map(line => {
    const values = line.split(',')
    assert.equal(keys.length,values.length,line)
    return Object.fromEntries(values.map((v,i)=>[keys[i],v && Number.isFinite(+v) ? +v : v]))
  })
}
const [,a,b,c,d] = read('manifest.txt').match(/^revision=[a-f0-9]{40} client=(\d+),(\d+) server=(\d+),(\d+) workers=2 rounds=3 warm=2 seconds=4$/m) ?? []
assert.equal(new Set([a,b,c,d].map(Number)).size,4)
const pressure = rows('pressure.csv')
const lanes = rows('lanes.csv')
const groups = rows('groups.csv')
const drivers = ['direct','staged','send','duplex']
const cases = [['rill',120000],['rill',315000],['cpp',315000],['tokio',315000],['rill',360000]]
assert.equal(pressure.length,cases.length*drivers.length*3)
assert.equal(lanes.length,pressure.length*2)
assert.equal(groups.length,cases.length*(drivers.length-1)*3*2)
const output = ['# WebSocket client submission methods','',
  `Client CPUs ${a},${b}. Server CPUs ${c},${d}. Medians of three fresh processes per row. Both CPU columns use process time including the final drain. Verified throughput counts only replies checked by the four-second cutoff. Scheduled p99 includes all updates and starts at the target arrival. A pass requires over 300K/s verified, less than 4.5 µs of server CPU per update and scheduled p99 below 500 µs in the same trial.`,'',
  '| Offer k/s | Stack | Driver | Verified k/s | Client cores | Server cores | Client µs | Server µs | Client system µs | Server system µs | From encode p99 µs | Scheduled p99 µs | Late ≥500 µs % | Passes |',
  '|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
const details = ['','## Sender counters','',
  'Per-update CPU from the two sender thread clocks. Enter counts exclude traced runs. A hit is one complete 18-byte response returned directly by the speculative receive. Misses and partial reads require synchronous follow-up.','',
  '| Offer k/s | Stack | Driver | Sender µs | Verified range k/s | Least / most % | Groups | Enters / 1K | Write fallbacks | Hits % | Partial | Misses % |',
  '|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
for (const [profile,rate] of cases) for (const driver of drivers) {
  const trials = pressure.filter(t => t.driver===driver && t.profile===profile && t.rate===rate)
  assert.deepEqual(trials.map(t=>t.run),[1,2,3],driver+' '+profile+' '+rate)
  for (const t of trials) {
    assert.equal(t.engine,profile==='rill'?'match-aot-speed-wheel':'match-'+profile)
    assert.deepEqual([t.clients,t.workers,t.senders,t.window,t.refill,t.masks,t.completions,t.pacing,t.ordering],
      [4096,2,2,16,16,'buffer','fifo','pooled-batch','shuffle'])
    assert.deepEqual([t.idle_ms,t.expired,t.updates,t.read_probes],[3000,4,4*rate,0])
    assert(t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates)
    assert(t.seconds>=4 && t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end &&
      t.dispatch_by_end<=t.updates && t.dispatch_by_end-t.verified_by_end<=32)
    assert(t.dispatch_miss_500us>=0 && t.dispatch_miss_500us<=t.scheduled_miss_500us && t.scheduled_miss_500us<=t.updates)
    assert(t.scheduled_p99_us>=t.dispatch_p99_us && t.scheduled_p99_us>=t.p99_us)
    assert(t.cpu_s>=t.server_user_s && t.server_user_s>0 && t.client_user_s>0 && t.client_us_update>0)
    assert(Math.abs(t.server_cores*t.seconds-t.cpu_s)<1e-6 && Math.abs(t.cpu_us_update*t.updates/1e6-t.cpu_s)<1e-6)
    const client = t.client_cores*t.seconds
    assert(client>=t.client_user_s && Math.abs(client*1e6/t.updates-t.client_us_update)<1e-6)
    const same = r => r.profile===profile && r.driver===driver && r.rate===rate && r.run===t.run
    const senders = lanes.filter(same)
    const batches = groups.filter(same)
    const sum = (arr,key) => arr.reduce((n,r)=>n+r[key],0)
    assert.deepEqual(senders.map(r=>r.lane),[0,1])
    for (const key of ['updates','verified_by_end','dispatch_by_end','dispatch_miss_500us','scheduled_miss_500us'])
      assert.equal(sum(senders,key),t[key],key)
    for (const s of senders)
      assert(s.cpu_ns>0 && s.updates>=s.dispatch_by_end && s.dispatch_by_end>=s.verified_by_end &&
        s.dispatch_by_end-s.verified_by_end<=16 && s.verified_by_end>0)
    assert.deepEqual(batches.map(r=>r.lane),driver==='direct'?[]:[0,1])
    for (const g of batches) {
      assert.equal(g.updates,senders[g.lane].updates)
      assert(g.groups>0 && g.groups*16>=g.updates && g.groups<=g.updates)
      for (const key of ['groups','enters','write_fallbacks','hits','partial','misses'])
        assert(Number.isSafeInteger(g[key]) && g[key]>=0,key)
      assert(g.write_fallbacks<=g.updates)
      if (driver==='staged') assert.equal(g.enters+g.write_fallbacks,0)
      else assert(g.enters>=g.groups)
      assert.equal(g.hits+g.partial+g.misses,driver==='duplex'?g.updates:0)
    }
    t.verified = t.verified_by_end/4000
    t.late = 100*t.scheduled_miss_500us/t.updates
    t.client_sys = (client-t.client_user_s)*1e6/t.updates
    t.server_sys = (t.cpu_s-t.server_user_s)*1e6/t.updates
    t.sender_us = sum(senders,'cpu_ns')/1000/t.updates
    t.fair = 100*t.least/t.most
    for (const key of ['groups','enters','write_fallbacks','hits','partial','misses']) t[key]=sum(batches,key)
    t.enters *= 1000/t.updates
    t.hits *= 100/t.updates
    t.misses *= 100/t.updates
  }
  const median = (key,digits=2) => {
    const nums = trials.map(t=>t[key])
    assert(nums.every(Number.isFinite),key)
    return nums.sort((x,y)=>x-y)[1].toFixed(digits)
  }
  const passes = trials.filter(t=>t.verified>300 && t.cpu_us_update<4.5 && t.scheduled_p99_us<500)
  const header = [rate/1000,profile,driver]
  output.push('| '+[...header,median('verified',3),median('client_cores'),median('server_cores'),
    median('client_us_update'),median('cpu_us_update'),median('client_sys'),median('server_sys'),
    median('p99_us',0),median('scheduled_p99_us',0),median('late'),rate>300000?passes.length+'/3':'—'].join(' | ')+' |')
  const range = trials.map(t=>t.verified).sort((x,y)=>x-y)
  details.push('| '+[...header,median('sender_us'),range[0].toFixed(2)+'–'+range[2].toFixed(2),median('fair',1),
    driver==='direct'?'—':median('groups',0),median('enters'),median('write_fallbacks',0),
    ...(driver==='duplex'?[median('hits'),median('partial',0),median('misses')]:['—','—','—'])].join(' | ')+' |')
}
output.push(...details,'','## Traced controls','',
  'Whole-client strace counts including setup, warm-up, primer and teardown. Each run separately checked 80,012 scheduled updates over 1,023 active sockets and one expiration. Do not use the tracer timings to compare throughput.','',
  '| Driver | sendto | recvfrom | io_uring_setup | io_uring_enter |','|---|---:|---:|---:|---:|')
const traces = read('strace.txt').trim().split(/^TRACE /m).slice(1)
assert.deepEqual(traces.map(block=>block.split('\n')[0]),drivers)
for (const block of traces) {
  const driver = block.split('\n')[0]
  assert.match(block,/^PRIMED,2500$/m)
  assert.match(block,/^TCPINFO,1023,80012,1760264,1440216,/m)
  const batch = block.split('\n').filter(l=>l.startsWith('BATCH,')).map(l=>l.split(',').slice(1).map(Number))
  assert.deepEqual(batch.map(r=>r[0]).sort(),driver==='direct'?[]:[0,1])
  if (batch.length) assert.equal(batch[0][2]+batch[1][2],80012)
  const calls = {}
  for (const line of block.split('\n')) {
    const fields = line.trim().split(/\s+/)
    if (/^(sendto|recvfrom|io_uring_enter|io_uring_setup)$/.test(fields.at(-1))) calls[fields.at(-1)]=Number(fields[3])
  }
  const ring = driver==='send' || driver==='duplex'
  assert.equal(calls.io_uring_setup??0,ring?2:0)
  if (ring) assert(calls.io_uring_enter>=batch[0][3]+batch[1][3] && calls.sendto<80012)
  else assert(!calls.io_uring_enter && calls.sendto>=80012)
  assert(calls.recvfrom>0 && (driver==='duplex' || calls.recvfrom>=80012))
  output.push('| '+[driver,calls.sendto,calls.recvfrom,calls.io_uring_setup??0,calls.io_uring_enter??0].join(' | ')+' |')
}
writeFileSync(join(dir,'summary.md'),output.join('\n')+'\n')
console.log(`Checked ${pressure.length} trials, ${lanes.length} senders, ${groups.length} group records and ${traces.length} client traces`)
