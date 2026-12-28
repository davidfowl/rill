// Validate complete trials before computing medians. No unpaired row deletion.
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir = process.argv[2] ?? 'artifacts/segments'
const read = name => readFileSync(join(dir,name),'utf8')
function rows(file) {
  const [header,...lines] = read(file).trim().split('\n')
  const fields = header.split(',')
  assert.equal(new Set(fields).size,fields.length)
  return lines.map(line => {
    const values = line.split(',')
    assert.equal(values.length,fields.length,line)
    return Object.fromEntries(fields.map((key,i) => [key,values[i] && Number.isFinite(+values[i]) ? +values[i] : values[i]]))
  })
}
const participants = ['rill','cpp','tokio','libuv','netty','kestrel']
const layout = {shared315:6,mixed315:3,direct315:3,reverse315:3,direct360:3,reverse360:3,info315:1}
const manifest = read('manifest.txt')
const [,a,b,c,d] = manifest.match(/^revision=[a-f0-9]{40} client=(\d+),(\d+) server=(\d+),(\d+) workers=2 rounds=3 warm=2 seconds=4$/m) ?? []
assert.equal(new Set([a,b,c,d].map(Number)).size,4)
const trials = rows('pressure.csv')
const tcp = rows('tcp.csv')
const output = ['# WebSocket updates on disjoint CPU masks','',
  `Client CPUs ${a},${b}. Direct maps sender to worker ${a} → ${c} and ${b} → ${d}. Reverse swaps the workers. Mixed keeps direct pinning and shuffles sessions globally. Shared uses the normal server within its own mask. Only info315 reads TCP_INFO.`,'',
  'Medians of three fresh runs. Verified rate counts checks before the four-second cutoff. CPU includes the drain. Scheduled p99 starts at the target arrival. Passes require over 300K/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs in the same run.','',
  '| Case | Stack | Verified k/s | Client cores | Server cores | Client µs | Server µs | Server system µs | Send p99 µs | Dispatch p99 µs | Scheduled p99 µs | Passes |',
  '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
let checked = 0
for (const [scenario,count] of Object.entries(layout)) {
  for (const profile of participants.slice(0,count)) {
    const group = trials.filter(t => t.scenario===scenario && t.profile===profile)
    assert.deepEqual(group.map(t=>t.run),[1,2,3],scenario+' '+profile)
    for (const t of group) {
      const rate = Number(scenario.slice(-3))*1000
      assert.equal(t.engine,profile==='rill'?'match-aot-speed-wheel':'match-'+profile)
      assert.deepEqual([t.clients,t.workers,t.senders,t.window,t.refill,t.masks,t.completions,t.pacing],
        [4096,2,2,16,16,'buffer','fifo','pooled-batch'])
      assert.equal(t.ordering,/^(mixed|shared)/.test(scenario)?'shuffle':'paired')
      assert.deepEqual([t.idle_ms,t.expired,t.rate,t.updates,t.read_probes],[3000,4,rate,4*rate,0])
      assert(t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates)
      assert(t.seconds>=4 && t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end &&
        t.dispatch_by_end<=t.updates && t.dispatch_by_end-t.verified_by_end<=32)
      assert(t.dispatch_miss_500us>=0 && t.dispatch_miss_500us<=t.scheduled_miss_500us && t.scheduled_miss_500us<=t.updates)
      assert(t.scheduled_p99_us>=t.dispatch_p99_us && t.scheduled_p99_us>=t.p99_us)
      assert(t.cpu_s>=t.server_user_s && t.server_user_s>0 && t.client_user_s>0 && t.client_us_update>0)
      assert(Math.abs(t.server_cores*t.seconds-t.cpu_s)<1e-6 && Math.abs(t.cpu_us_update*t.updates/1e6-t.cpu_s)<1e-6)
      t.verified = t.verified_by_end/4000
      t.system = (t.cpu_s-t.server_user_s)*1e6/t.updates
      checked++
    }
    const median = (key,digits=2) => {
      const nums = group.map(t=>t[key])
      assert(nums.every(Number.isFinite),key)
      return nums.sort((x,y)=>x-y)[1].toFixed(digits)
    }
    const passes = group.filter(t=>t.verified>300 && t.cpu_us_update<4.5 && t.scheduled_p99_us<500)
    output.push('| '+[scenario,profile,median('verified',3),median('client_cores'),median('server_cores'),
      median('client_us_update'),median('cpu_us_update'),median('system'),median('p99_us',0),median('dispatch_p99_us',0),
      median('scheduled_p99_us',0),passes.length+'/3'].join(' | ')+' |')
  }
}
assert.equal(checked,trials.length)
assert.deepEqual(tcp.map(t=>t.run),[1,2,3])
output.push('','## Per-socket Linux TCP counters','',
  'Client perspective, summed over 4,092 active sockets per trial. Non-data segments are the difference between all segments and data segments. Direction is relative to the client.','',
  '| Run | Updates | Data out | Data in | Non-data out | Non-data in | Retransmits out | Receive window limited µs | Send buffer limited µs |',
  '|---|---:|---:|---:|---:|---:|---:|---:|---:|')
for (const t of tcp) {
  assert.deepEqual([t.scenario,t.profile,t.sockets,t.updates],['info315','rill',4092,1260000])
  assert.equal(t.bytes_sent-t.bytes_retransmitted,t.updates*22)
  assert.equal(t.bytes_received,t.updates*18)
  assert(t.segs_in>=t.data_in && t.segs_out>=t.data_out && t.data_in>=t.updates && t.data_out>=t.updates)
  const values = [t.run,t.updates,t.data_out,t.data_in,t.segs_out-t.data_out,t.segs_in-t.data_in,
    t.retransmits,t.rwnd_limited_us,t.sndbuf_limited_us]
  assert(values.every(n=>Number.isSafeInteger(n) && n>=0))
  output.push('| '+values.join(' | ')+' |')
}
const admission = read('accept.csv').trim().split('\n')
assert.equal(admission.length,9)
output.push('','## Linux admission','',
  'Each column is the median time in microseconds per accepted stream over 128 batches of 16. Connections are established before each batch and socket options are verified after it. The last column takes the median of the three runs.','',
  '| Setup | Run 1 | Run 2 | Run 3 | Median |','|---|---:|---:|---:|---:|')
for (const name of ['accept','accept4','accept4-inherit']) {
  const medians = [1,2,3].map(run => {
    const prefix = [name,16,run,16,0,''].join(',')
    const match = admission.filter(line=>line.startsWith(prefix))
    assert.equal(match.length,1,prefix)
    const ticks = match[0].slice(prefix.length).split(' ').map(Number).sort((x,y)=>x-y)
    assert.equal(ticks.length,128)
    assert(ticks.every(t=>Number.isSafeInteger(t) && t>0))
    // Linux Stopwatch frequency is 1 GHz on both measured architectures.
    return (ticks[63]+ticks[64])/32000
  })
  output.push('| '+name+' | '+[...medians,medians.toSorted((x,y)=>x-y)[1]].map(n=>n.toFixed(3)).join(' | ')+' |')
}
writeFileSync(join(dir,'summary.md'),output.join('\n')+'\n')
