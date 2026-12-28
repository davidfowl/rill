// Linux, after scripts/build-matched.sh. Three uneven client partitions,
// partial final refill and a silent socket in the first partition.
import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'

const app = 'benchmarks/Rill.Benchmarks/bin/Release/net11.0/Rill.Benchmarks.dll'
const pressure=(...args)=>run('fifo',...args)
function run(completions,...args){
  const lanes = ['pooled-sleep','pooled-due','pooled-catchup'].includes(args.at(-1))
  // Charge both initial fills and short refills, including at lane wrap.
  const work = lanes ? 1000 : 0
  const slack = args.at(-1)==='pooled-catchup' ? 1 : args.at(-1)==='pooled-sleep' ? (args[7]===args[8]?1:50000) : 0
  const r = spawnSync('dotnet',[app,'pressure',...args],{
    encoding:'utf8', timeout:60000,
    env:{...process.env, RILL_WS_ORDER:'shuffle', RILL_WS_READ_PROBES:'0', RILL_WS_IDLE_MS:'3000',
      RILL_WS_COMPLETIONS:completions, RILL_GC:'server', RILL_WS_LANES:lanes?'1':'0',
      RILL_WS_RUNTIME:lanes?'1':'0',
      RILL_WS_PACED_WARMUP:lanes?'1':'0', RILL_WS_CLIENT_WORK_NS:String(work), RILL_WS_TIMER_SLACK_NS:String(slack)}
  })
  assert.equal(r.status,0,r.stderr)
  const fields = r.stdout.trim().split(',')
  const settings = r.stderr.split('\n').filter(l=>l.startsWith('SLACK,')).map(l=>l.split(',').slice(1).map(Number))
  assert.deepEqual(settings.map(s=>s[0]).sort(),slack?[0,1,2]:[])
  for(const [,prior,actual] of settings)assert.ok(prior>0 && actual===slack)
  const reports = r.stderr.split('\n').filter(l=>l.startsWith('LANE,')).map(l=>l.split(',').slice(1).map(Number))
  const loads = r.stderr.split('\n').filter(l=>l.startsWith('WORK,')).map(l=>l.split(',').slice(1).map(Number))
  if(args.at(-1)==='pooled-catchup') {
    const expanded=r.stderr.split('\n').filter(l=>l.startsWith('CATCHUP,')).map(l=>l.split(',').slice(1).map(Number))
    assert.deepEqual(expanded.map(x=>x[0]).sort(),[0,1,2])
    for(const [id,groups,n] of expanded) {
      assert.ok(groups>=0 && n>=groups*16 && n<=groups*17 && n<=reports.find(l=>l[0]===id)[1])
    }
  }
  assert.equal(loads.length,work?3:0)
  for(const [id,n,ns,cpu] of loads){
    const lane=reports.find(l=>l[0]===id)
    assert.ok(ns===work && lane[1]===n && cpu>=n*ns && cpu<=lane[4])
  }
  assert.equal(reports.length,lanes?3:0)
  const client=r.stderr.split('\n').filter(l=>l.startsWith('CLIENT_RUNTIME,'))
  const senders=r.stderr.split('\n').filter(l=>l.startsWith('SENDER_RUNTIME,'))
  assert.equal(client.length,lanes?1:0)
  assert.deepEqual(senders.map(l=>Number(l.split(',')[1])).sort(),lanes?[0,1,2]:[])
  for(const row of client) assert.match(row,/^CLIENT_RUNTIME(,\d+){6}$/)
  for(const row of senders) assert.match(row,/^SENDER_RUNTIME(,\d+){4}$/)
  if(lanes){
    assert.match(r.stderr,/^PRIMED,2500$/m)
    assert.deepEqual(reports.map(l=>l[0]).sort(),[0,1,2])
    for(const l of reports) {
      assert.equal(l.length,12)
      assert.ok(l.every(v=>Number.isSafeInteger(v)&&v>=0))
      const [,n,sent,checked,cpu,lag,send,total,late,miss,lagMax,totalMax]=l
      assert.ok(cpu>0 && n>=sent && sent>=checked && sent-checked<=17)
      assert.ok(total>=Math.max(lag,send) && miss>=late && miss<=n && lagMax>=lag && totalMax>=Math.max(lagMax,total))
    }
    for(const [i,k] of [[1,'updates'],[2,'dispatch_by_end'],[3,'verified_by_end'],[8,'dispatch_miss_500us'],[9,'scheduled_miss_500us']])
      assert.equal(reports.reduce((sum,l)=>sum+l[i],0),Number(fields[keys.indexOf(k)]))
  }
  return fields
}
const keys = pressure('header')
const values = pressure('match-rill','1024','4','1','1','2','3','17','4','buffer','20003','eager')
assert.equal(keys.length,values.length)
const t = Object.fromEntries(keys.map((k,i)=>[k,values[i]]))
assert.equal(t.pacing,'eager')
assert.equal(+t.expired,1)
assert.equal(+t.updates,80012)
assert.ok(+t.least>0)
for (const k of ['dispatch_by_end','verified_by_end','dispatch_miss_500us','scheduled_miss_500us','early_reads','early_empty'])
  assert.match(t[k],/^\d+$/)
assert.ok(+t.early_reads>0 && +t.early_reads<=+t.updates)
assert.ok(+t.verified_by_end>0 && +t.verified_by_end<=+t.dispatch_by_end && +t.dispatch_by_end<=+t.updates)
assert.ok(+t.dispatch_by_end-t.verified_by_end<=3*17)
assert.ok(+t.dispatch_miss_500us<=+t.scheduled_miss_500us && +t.scheduled_miss_500us<=+t.updates)
for (const k of ['late_dispatch_s','late_after_dispatch_s']) {
  assert.ok(t[k] !== '' && Number.isFinite(+t[k]) && +t[k]>=0)
}
assert.ok(+t.late_dispatch_s+1e-9>=+t.dispatch_miss_500us*0.0005)
assert.ok(+t.late_dispatch_s + +t.late_after_dispatch_s+1e-9>=+t.scheduled_miss_500us*0.0005)
assert.ok(+t.scheduled_p99_us>=Math.max(+t.dispatch_p99_us,+t.p99_us))
console.log('Verified '+t.updates+' paced replies across uneven client partitions and checked the final drain')

// Distribute an odd number of arrivals among senders with unequal partitions.
// A silent socket consumes no ordinal and the last FIFO may be partially full.
const pooled = pressure('match-rill','1024','4','1','2','2','3','17','4','buffer','20003','pooled')
assert.equal(keys.length,pooled.length)
const p = Object.fromEntries(keys.map((k,i)=>[k,pooled[i]]))
assert.equal(p.pacing,'pooled')
assert.equal(+p.updates,80012)
assert.ok(+p.expired===1 && +p.least>0 && +p.least*1023<=+p.updates && +p.most*1023>=+p.updates)
assert.ok(+p.dispatch_by_end>=+p.verified_by_end && +p.dispatch_by_end- +p.verified_by_end<=3*17)
assert.ok(+p.dispatch_miss_500us<=+p.scheduled_miss_500us)
console.log('Verified '+p.updates+' pooled arrivals and per-socket progress')

// Full and partial refills cross silent slots and wrap. With a seven-slot
// refill, ten older positions stay pending and the final group is short.
const cases=['batch','sleep','pooled-batch','pooled-sleep','pooled-due'].flatMap(p=>[[p,'17','fifo'],[p,'7','fifo']])
cases.push(['pooled-batch','7','ready'],['pooled-sleep','7','ready-all'],['pooled-catchup','7','fifo'])
for (const [pacing,refill,completions] of cases) {
  const row = run(completions,'match-rill','1024','4','1','3','2','3','17',refill,'buffer','20003',pacing)
  assert.equal(row.length,keys.length)
  const b = Object.fromEntries(keys.map((k,i)=>[k,row[i]]))
  assert.equal(b.pacing,pacing)
  assert.equal(b.refill,refill)
  assert.equal(b.completions,completions)
  if (completions!=='fifo') assert.ok(+b.client_polls>=Math.ceil(80012/17))
  assert.equal(+b.expired,1)
  assert.equal(+b.updates,80012)
  if (pacing==='pooled-due') {
    // All three senders must progress, even with ten earlier replies in
    // flight. The long gaps between deadlines exercise losing wake races.
    assert.ok(+b.fallbacks>0 && +b.fallbacks<+b.updates)
    assert.ok(+b.least*10>=+b.most)
  }
  assert.ok(+b.least>0 && +b.least*1023<=+b.updates && +b.most*1023>=+b.updates)
  if (!pacing.startsWith('pooled-')) assert.ok(+b.most- +b.least<=2)
  assert.ok(+b.dispatch_by_end>=+b.verified_by_end && +b.dispatch_by_end- +b.verified_by_end<=3*17)
  assert.ok(+b.dispatch_miss_500us<=+b.scheduled_miss_500us)
  assert.ok(+b.scheduled_p99_us>=Math.max(+b.dispatch_p99_us,+b.p99_us))
  console.log('Verified '+b.updates+' '+pacing+' arrivals with refill '+refill+' through silent slots and partial final groups')
}

// Exercise both the smallest legal FIFO and a non-integral number of
// refills. The final partial group can wrap past a silent position.
for (const window of [14,31]) {
  const row = pressure('match-rill','1024','4','1','4','2','3',String(window),'7','buffer','20003','pooled-elastic')
  assert.equal(row.length,keys.length)
  const b = Object.fromEntries(keys.map((k,i)=>[k,row[i]]))
  assert.equal(b.pacing,'pooled-elastic')
  assert.equal(+b.updates,80012)
  assert.ok(+b.expired===1 && +b.least>0)
  assert.ok(+b.early_reads>0 && +b.early_reads<=+b.updates)
  assert.ok(+b.fallbacks>=0 && +b.fallbacks<=+b.early_empty)
  assert.ok(+b.dispatch_by_end>=+b.verified_by_end && +b.dispatch_by_end- +b.verified_by_end<=3*window)
  assert.ok(+b.dispatch_miss_500us<=+b.scheduled_miss_500us)
  assert.ok(+b.scheduled_p99_us>=Math.max(+b.dispatch_p99_us,+b.p99_us))
  console.log('Verified '+b.updates+' elastic arrivals with a hard cap of '+window)
}
