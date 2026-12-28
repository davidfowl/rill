// Both rotations use the same sender and wire protocol. Validate the
// accounting before computing any cross-process statistics.
import assert from 'node:assert/strict'
import {lines,near} from './trial-tables.mjs'

export const rill='match-aot-speed-wheel'
export const natural=n=>Number.isSafeInteger(n)&&n>=0
export const target=t=>t.rate===315000 && t.verified_by_end>1200000 &&
  t.cpu_us_update<4.5 && t.scheduled_p99_us<500

export function config(dir,probe) {
  const m=lines(dir,'manifest.txt')
  const v=/^revision=([a-f0-9]{40}) cpus=(\d+,\d+,\d+),(\d+) (.*)$/.exec(m[0])
  assert.ok(v && new Set([...v[2].split(','),v[3]].map(Number)).size===4)
  assert.equal(v[4],(probe?'rounds=3 probes=2':'rounds=4')+' warm=2 seconds=4')
  assert.equal(m[1],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
  assert.ok(m.some(l=>l.startsWith('Microsoft.NETCore.App 11.')))
  const hashes=file=>m.filter(l=>/^[a-f0-9]{64}  /.test(l)&&l.endsWith('/'+file)).map(l=>l.slice(0,64))
  const check=(file,count=1,distinct=count)=>{
    const values=hashes(file)
    assert.equal(values.length,count,file)
    assert.equal(new Set(values).size,distinct,file)
  }
  check('Rill.Benchmarks.dll',probe?2:1)
  check('Rill.dll')
  check('librill_wire.so',probe?1:2,1)
  check('aot-speed/RillAot',probe?1:2)
  if(probe) {
    assert.equal(m[2],'sessions=4096 one_credit=48 idle_ms=3000 offer=315000 group=16 slack_ns=1 loaded_ns=1000')
    for(const file of ['tokio-matched','cpp-matched','compare-replies.sh','RefreshLab.cs','ThreadSwitches.cs',
      'ReplyWaits.cs','ArrivalBatch.cs']) check(file)
  } else {
    check('Scheduler.cs',2)
    check('compare-event-order.sh')
  }
  return {revision:v[1],cpu:Number(v[3])}
}

export function checkTrial(t,order) {
  const paced=/^(split|shared)/.test(t.mode)
  const workers=paced?(t.mode.startsWith('split')?2:4):1
  assert.equal(t.workers,workers)
  assert.equal(t.senders,paced?workers:t.mode==='two'?2:3)
  assert.equal(t.window,paced?16:48/t.senders)
  assert.equal(t.refill,order==='single'?1:t.window)
  assert.equal(t.completions,order==='tail'?'tail':'fifo')
  assert.equal(t.pacing,paced?'pooled-sleep':'unpaced')
  assert.equal(t.rate,paced?315000:0)
  assert.equal(t.primer,t.rate/8)
  assert.equal(t.ordering,paced?'paired':'shuffle')
  assert.equal(t.masks,'buffer')
  for (const field of ['server_voluntary','server_involuntary','client_voluntary','client_involuntary',
    'updates','least','most','p99_us']) assert.ok(natural(t[field]),field)
  for (const field of ['read_probes','empty_reads','fallbacks','early_reads','early_empty']) assert.equal(t[field],0)
  assert.ok(t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.seconds>=4 && t.least>0 &&
    t.updates>=4092*t.least && t.updates<=4092*t.most && t.rss_after_MiB>0)
  assert.ok(t.cpu_s>0 && t.server_cores<=workers+.02 && t.client_cores>0 &&
    t.client_cores<=(paced?workers:3)+.02 &&
    t.server_user_s<=t.cpu_s+.02 && t.client_user_s<=t.client_cores*t.seconds+.02)
  near(t.updates_s,t.updates/t.seconds)
  near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
  near(t.client_us_update,t.seconds*t.client_cores*1e6/t.updates)
  near(t.server_cores,t.cpu_s/t.seconds)
  assert.ok(t.p50_us<=t.p99_us && t.p99_us<=t.p999_us && t.p99_us>0)
  if (paced) {
    assert.equal(t.updates,t.rate*4)
    assert.ok(t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
    assert.ok(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
      t.dispatch_by_end-t.verified_by_end<=t.senders*t.window)
    assert.ok(t.dispatch_miss_500us<=t.scheduled_miss_500us && t.scheduled_miss_500us<=t.updates)
    assert.ok(t.late_dispatch_s+t.late_after_dispatch_s+1e-8>=t.scheduled_miss_500us*.0005)
  } else {
    for(const field of ['scheduled_p99_us','verified_by_end','dispatch_by_end','dispatch_p99_us',
      'dispatch_miss_500us','scheduled_miss_500us']) assert.equal(t[field],undefined)
  }
}

export function checkTasks(rows,cpu) {
  assert.deepEqual(rows.map(q=>q.side),['server','client'])
  for(const q of rows) {
    assert.equal(q.server_cpu,cpu)
    assert.ok(['start_tasks','end_tasks','common_tasks','cpu_ns','delay_ns','slices','busiest_ns','busiest_delay_ns']
      .every(k=>natural(q[k])))
    assert.ok(q.common_tasks>=1 && q.common_tasks<=Math.min(q.start_tasks,q.end_tasks) &&
      q.busiest_ns<=q.cpu_ns && q.busiest_delay_ns<=q.delay_ns)
  }
}

export const kernel=t=>(t.cpu_s-t.server_user_s)*1e6/t.updates
export const rate=t=>(t.rate?t.verified_by_end/4:t.updates_s)/1000
export const latency=t=>t.rate?t.scheduled_p99_us:t.p99_us
export const switches=t=>1000*t.client_voluntary/t.updates
