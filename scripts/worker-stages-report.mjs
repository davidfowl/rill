// Attribute worker deltas without losing the uninstrumented baseline. Every
// region must reconcile with its specific worker and original interval.
import assert from 'node:assert/strict'
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir = process.argv[2]
const lines = file => readFileSync(join(dir,file),'utf8').trim().split(/\r?\n/)
const sum = (a,f) => a.reduce((n,t) => n+f(t),0)
const manifest = lines('manifest.txt')
const revision = /^revision=([0-9a-f]{40}) gc=server clients=8 workers=2 rounds=(8|16)$/.exec(manifest[0])
assert.ok(revision)
assert.ok(manifest.some(line => line.startsWith('Microsoft.NETCore.App 11.')))
const runs = +revision[2]
const array = manifest.includes('study=array')
const gate = manifest.includes('study=gate')
assert.equal(runs,array?16:8)
const profiles = array ? ['stock','meter','array','array-meter'] : ['stock','meter','explicit','explicit-meter']
const measured = profiles.filter(p => p.endsWith('meter'))
const regions = ['poll','buffer','receive','send','protocol','timer','schedule_gate','due_gate','other']
const manager = lines('regions.csv')[0].endsWith(',manager,table_length')
assert.ok(manager || (!array && !gate && !manifest.includes('study=lock')))
if (manager) regions.push('manager')
for (const name of profiles) {
  for (const dll of ['Rill','Rill.Benchmarks']) {
    const path = '  '+name+'/build/bin/Rill.Benchmarks/release/'+dll+'.dll'
    assert.equal(manifest.filter(l => /^[0-9a-f]{64}  /.test(l) && l.endsWith(path)).length,1)
  }
}
function table(file,header) {
  const [first,...data] = lines(file+'.csv')
  assert.equal(first,header)
  const keys = header.split(',')
  return data.map(l => {
    const fields = l.split(',')
    assert.equal(fields.length,keys.length)
    const entry = {}
    keys.forEach((k,i) => {
      const v = fields[i]
      if (k==='profile' || k==='work' || k==='interval') entry[k] = v
      else {
        assert.ok(/^-?\d+$/.test(v) && Number.isSafeInteger(+v) && (+v>=0 || k==='hold_spins'))
        entry[k] = +v
      }
    })
    return entry
  })
}
const allocations = table('allocations','profile,run,work,workers,clients,rounds,operations,read_B,written_B,worker0_B,worker1_B,control0_B,control1_B')
const intervals = table('intervals','profile,run,work,interval,rounds,worker0_B,worker1_B,gen0,gen1,gen2')
const counters = table('regions','profile,work,run,index,rounds,worker,bytes,'+regions.join(',')+(manager?',table_length':''))
const hist = table('handoff','profile,reuse,hold_spins,total_B,enter_B,count')
assert.equal(allocations.length,runs*12)
assert.equal(intervals.length,runs*120)
assert.equal(counters.length,runs*120)
const fixtures = {
  http: [128,1024,41984,1073827840],
  redis: [4096,524288,11534336,37224448],
  ws: [8192,65536,1441792,1179648]
}
let a=0,i=0,c=0
for (let run=1;run<=runs;run++) for (const k of [0,1,3,2]) {
  const profile = profiles[(run-1+k)%4]
  for (const [work,fixture] of Object.entries(fixtures)) {
    const sample=allocations[a++]
    assert.deepEqual([sample.profile,sample.run,sample.work,sample.workers,sample.clients],[profile,run,work,2,8])
    assert.deepEqual([sample.rounds,sample.operations,sample.read_B,sample.written_B],fixture)
    assert.ok(sample.control0_B>=4096 && sample.control1_B>=4096)
    for (let index=0;index<10;index++) {
      const t=intervals[i++]
      const rounds=index===0?sample.rounds:index===1?0:sample.rounds/8
      assert.deepEqual([t.profile,t.run,t.work,t.interval,t.rounds],
        [profile,run,work,index===0?'original':String(index-1),rounds])
      for (const worker of [0,1]) {
        const field='worker'+worker+'_B'
        if (index===0) assert.equal(t[field],sample[field])
        if (!measured.includes(profile)) continue
        const m=counters[c++]
        assert.deepEqual([m.profile,m.run,m.work,m.index,m.rounds,m.worker,m.bytes],
          [profile,run,work,index,rounds,worker,t[field]])
        assert.equal(sum(regions,r=>m[r]),m.bytes)
        if (manager && !m.manager) assert.equal(m.table_length,0)
      }
    }
  }
}
assert.deepEqual([a,i,c],[allocations.length,intervals.length,counters.length])
const out=[]
function row(...values) {out.push('| '+values.join(' | ')+' |')}
function heading(...values) {
  row(...values)
  out.push('|---|'+'---:|'.repeat(values.length-1))
}
out.push('# Timed worker allocations','',
  '[Measured revision](https://github.com/davidfowl/rill/commit/'+revision[1]+') · [Host and binaries](manifest.txt) · [Originals](allocations.csv) · [All intervals](intervals.csv) · [Regions](regions.csv)','',
  'Each profile runs '+runs+' fresh Server GC processes. '+(array?
    'Stock and meter use the previous ReadOnlyMemory write. Array uses the sample’s array range overload. Both keep the object lock.':
    gate ? 'Both controls use array writes. Stock and meter use an object lock. Explicit uses System.Threading.Lock.' :
    'Stock and meter use the current object lock. Explicit uses System.Threading.Lock.')+
  ' Only profiles ending in meter have checkpoints. Each workload on eight TCP connections has one original interval, one empty interval and eight follow-ups per process. A nonzero interval includes either worker. Control allocations are separate.','')
heading('Profile','Work','Originals > 0','Original bytes','Empty bytes','Follow-ups > 0','Follow-up bytes','Intervals with GC')
const bytes=t=>t.worker0_B+t.worker1_B
for (const p of profiles) for (const w of Object.keys(fixtures)) {
  const group=intervals.filter(t=>t.profile===p&&t.work===w)
  const stats=s=>[s.filter(t=>bytes(t)>0).length+'/'+s.length,sum(s,bytes)]
  row(p,w,...stats(group.filter(t=>t.interval==='original')),sum(group.filter(t=>t.interval==='0'),bytes),
    ...stats(group.filter(t=>t.interval!=='original'&&t.interval!=='0')),group.filter(t=>t.gen0+t.gen1+t.gen2>0).length)
}
out.push('','## Byte attribution','',
  'Totals across all intervals on each pair of instrumented workers. Nested calls split the delta at each checkpoint. Other includes unbracketed work.','')
heading('Profile','Work',...regions)
for (const p of measured) for (const w of Object.keys(fixtures)) {
  const group=counters.filter(t=>t.profile===p&&t.work===w)
  row(p,w,...regions.map(r=>sum(group,t=>t[r])))
}
if (manager) {
  const events=counters.filter(t=>t.manager>0)
  out.push('','Manager covers only TryGetMemoryManager. The control thread checks the shared CoreCLR cast table after any such allocation. Length is in 32-bit words. A later observation cannot identify an individual allocation.','')
  if (events.length) {
    heading('Profile','Work','Run','Index','Worker','Manager bytes','Table length')
    for (const t of events) row(t.profile,t.work,t.run,t.index,t.worker,t.manager,t.table_length)
  } else out.push('No bytes registered in the manager check.')
}
out.push('','## Contended timer handoff','',
  'Synthetic test with tiering disabled. A fake poller wakes a worker inside Add and holds the gate for the indicated number of spin iterations after acknowledgement. The −1 reference wakes after release. Each cell measures 2,048 takes after 32 warm-ups. Reuse keeps the same gate after warm-up. Fresh preallocates timer storage on the control thread. Construction measures the empty timer index separately. [Histogram](handoff.csv)','')
heading('Profile','Index','Spins','Construct B/index','Allocating takes','Worker B','Gate entry B','Peak B/take')
let consumed=0
for (const p of measured) {
  const setup=manifest.filter(l=>l.startsWith(p+',construct_B,'))
  assert.equal(setup.length,1)
  const [, ,trials,total]=setup[0].split(',')
  assert.ok(+trials===2048 && Number.isSafeInteger(+total) && +total>0)
  for (const reuse of [0,1]) for (const n of [-1,0,16,128,1024]) {
    const cells=hist.filter(t=>t.profile===p&&t.reuse===reuse&&t.hold_spins===n)
    consumed+=cells.length
    assert.equal(new Set(cells.map(t=>t.total_B+'/'+t.enter_B)).size,cells.length)
    assert.ok(cells.every(t=>t.enter_B<=t.total_B && t.count>0))
    assert.equal(sum(cells,t=>t.count),2048)
    row(p,reuse?'reuse':'fresh',n,+total/2048,sum(cells,t=>t.total_B>0?t.count:0),
      sum(cells,t=>t.count*t.total_B),sum(cells,t=>t.count*t.enter_B),Math.max(...cells.map(t=>t.total_B)))
  }
}
assert.equal(consumed,hist.length)
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
