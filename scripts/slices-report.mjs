import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,table,median} from './trial-tables.mjs'
import {checkPaired,rill,target,kernel,rate} from './reply-checks.mjs'
import {reportControl} from './blind-baseline-report.mjs'

const dir=process.argv[2], blind=join(dir,'blind')
const baseline=reportControl(blind), control=lines(blind,'manifest.txt'), m=lines(dir,'manifest.txt')
const [,sha,cpus]=m[0].match(/^revision=([0-9a-f]{40}) cpus=(\d+,\d+,\d+,\d+) rounds=3 warm=2 seconds=4 offer=315000$/)
assert.ok(control[0].startsWith('source='+sha+' harness='+sha+' ') && !control.includes('io=ring'))
assert.equal(control[1],'study=paired315 cpus='+cpus+' policy=SCHED_BATCH warm=2 seconds=4 slack_ns=1 completions=fifo')
const normal=Number(m[2].match(/^se\.slice\s+:\s+(\d+)$/)[1])
assert.ok(normal>100000)
const trials=read(dir,'pressure'), lanes=read(dir,'lanes'), tcp=read(dir,'tcp'), threads=read(dir,'threads')
const profiles=['batch-default','batch-short','other-default','other-short'], modes=['high','high-loaded']
const key=t=>[t.profile,t.mode,t.run].join('/')
const expected=[]
for(const run of [1,2,3]) for(const k of [0,1]) for(const pos of [0,1,3,2])
  expected.push(key({profile:profiles[(pos+run+2*k-1)%4],mode:modes[(run+k-1)%2],run}))
assert.deepEqual(trials.map(key),expected)
assert.deepEqual(tcp.map(key),expected)
assert.equal(lanes.length,4*trials.length)
assert.equal(threads.length,8*trials.length)
for(const [i,t] of trials.entries()) {
  const match=q=>key(q)===key(t)
  assert.ok(t.engine===rill && tcp[i].engine===rill && lanes.filter(match).every(q=>q.engine===rill))
  checkPaired(t,lanes.filter(match),tcp[i])
  for(const side of ['Rill','Generator']) {
    const tasks=threads.filter(q=>match(q)&&q.side===side)
    assert.deepEqual(tasks.map(q=>q.lane).sort(),[0,1,2,3])
    for(const q of tasks) {
      assert.equal(q.policy,t.profile.startsWith('batch')?'3':'0')
      assert.equal(q.slice_ns,t.profile.endsWith('short')?100000:normal)
      assert.equal(q.cpu,+cpus.split(',')[q.lane])
    }
  }
}
const out=['# Linux time slices under scheduled WebSocket traffic','',
  'Rill epoll source `'+sha+'`. The [blind control](blind/summary.md) uses SCHED_BATCH with the default slice. '+
  baseline.pairs+'/8 pairs met all variation limits. '+baseline.sustained+'/16 trials delivered at least 99% by cutoff.',
  baseline.qualified?'Calibration passed.':'**Calibration failed. Use these results for diagnosis only.**','',
  'Each cell is a median of three runs. Four pinned sender and worker pairs shared four logical CPUs. '+
  'The requested slice affects competition for CPU. It does not bound scheduling delay. '+
  'Linux reported '+normal/1000+' µs by default. The short setting requests 100 µs. '+
  'The [thread samples](threads.csv) check each policy, slice and affinity during warm-up.','',
  'All 315K intended arrivals/s count toward latency. Rates count verified replies by second four. '+
  'CPU time includes the drain. Loaded adds at least 1 µs of sender CPU per update. '+
  'Met requires over 300K verified/s, server CPU below 4.5 µs/update and scheduled p99 below 500 µs.','']
const row=table(out,'Policy and slice','Client','K/s','Server µs','Kernel µs','Client µs','Dispatch p99 µs',
  'After dispatch p99 µs','Scheduled p99 µs','Range µs','Late %','Met /3')
for(const mode of modes) for(const p of profiles) {
  const a=trials.filter(t=>t.mode===mode&&t.profile===p)
  const f=(get,n=2)=>median(a,get).toFixed(n)
  const latency=a.map(t=>t.scheduled_p99_us)
  row(p,mode==='high'?'Ordinary':'Loaded',f(rate,3),f(t=>t.cpu_us_update),f(kernel),f(t=>t.client_us_update),
    f(t=>t.dispatch_p99_us,0),f(t=>t.p99_us,0),f(t=>t.scheduled_p99_us,0),Math.min(...latency)+'–'+Math.max(...latency),
    f(t=>100*t.scheduled_miss_500us/t.updates),a.filter(target).length)
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log(out.join('\n'))
