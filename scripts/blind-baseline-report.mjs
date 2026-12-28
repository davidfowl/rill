// A/A only. Validate the timed file and balanced assignment before decoding labels.
import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {budgets, spread} from './repeatability.mjs'
import {checkLanes} from './reply-checks.mjs'
import {lines, median, near, read, table} from './trial-tables.mjs'

export function reportControl(dir) {
  const sha = file=>createHash('sha256').update(readFileSync(join(dir,file))).digest('hex')
  const manifest = lines(dir,'manifest.txt')
  const source = /^source=([0-9a-f]{40}) harness=([0-9a-f]{40}) rid=linux-(x64|arm64) pairs=8$/.exec(manifest[0])
  assert.ok(source)
  const shared = /^study=paired315 cpus=(\d+),(\d+),(\d+),(\d+) policy=SCHED_(?:BATCH|OTHER) warm=2 seconds=4 slack_ns=1 completions=(fifo|ready-all)$/.exec(manifest[1])
  const placement = shared ?? /^study=isolated315 client=(\d+),(\d+) server=(\d+),(\d+) policy=SCHED_OTHER warm=4 seconds=4$/.exec(manifest[1])
  assert.ok(placement && new Set(placement.slice(1,5).map(Number)).size===4)
  const workers=shared?4:2, replies=shared?.[5]??'fifo'
  const lanes=shared?read(dir,'lanes'):[]
  if (shared) {
    assert.ok(source[1]===source[2] || source[1]==='e618d6ada442d0d9b96fdb35ac29cda884dc7f81')
    assert.equal(manifest.at(-2),sha('lanes.csv')+'  lanes.csv')
    assert.equal(lanes.length,64)
  } else assert.ok(source[1]===source[2] || source[1]==='e57dc0eccb7b4e1129d8a9f3bea563e2973faf65')
  assert.equal(manifest[2],'gc=server build=NativeAOT-Speed reuse=1 finish=1 timers=HierarchicalWheel wire=nettle')
  assert.ok(manifest.some(s=>s.startsWith('Microsoft.NETCore.App 11.')))
  assert.equal(manifest.at(-1),sha('pressure.csv')+'  pressure.csv')
  const driver = 'benchmarks/Rill.Benchmarks/bin/Release/net11.0/'
  const peers = 'artifacts/peers/'
  function identities(file,paths) {
    const entries = lines(dir,file)
    assert.deepEqual(entries.map(s=>s.slice(66)),paths)
    for (const s of entries) assert.match(s,/^[a-f0-9]{64}  /)
    return entries.at(-1).slice(0,64)
  }
  const binary = identities('binaries.sha256',[driver+'Rill.Benchmarks.dll',driver+'Rill.dll',
    peers+'librill_wire.so',peers+'http.bin',peers+'redis.bin',peers+'aot-speed/RillAot'])
  const helpers=lines(dir,'scripts.sha256').length===3?[]:['scripts/BlindOrder.cs','scripts/Placement.cs']
  identities('scripts.sha256',['scripts/blind-baseline.sh','scripts/blind-baseline-report.mjs','scripts/repeatability.mjs',...helpers])
  const trials = read(dir,'pressure')
  assert.equal(trials.length,16)
  for (const [i,t] of trials.entries()) {
    assert.ok(t.run===i+1 && t.engine==='match-aot-speed-wheel' && t.rate===315000 && t.updates===1260000 &&
      t.clients===4096 && t.expired===4 && t.idle_ms===3000 && t.least>0 && t.least*4092<=t.updates &&
      t.most*4092>=t.updates && t.workers===workers && t.senders===workers && t.window===16 &&
      t.refill===(replies==='fifo'?16:8) && t.completions===replies && t.masks==='buffer' &&
      t.ordering===(shared?'paired':'shuffle') && t.pacing===(shared?'pooled-sleep':'pooled-batch'))
    if(shared) {
      checkLanes({...t,mode:'high'},lanes.filter(l=>l.run===t.run))
      if(replies==='ready-all') assert.ok(t.client_polls>=Math.ceil(t.updates/t.window))
    }
    assert.ok(t.seconds>=4 && t.cpu_s>0 && t.client_cores>0 && t.p99_us>0 &&
      t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
    near(t.updates_s,t.updates/t.seconds)
    near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
    near(t.client_us_update,t.seconds*t.client_cores*1e6/t.updates)
    near(t.server_cores,t.cpu_s/t.seconds)
    for (const n of [t.dispatch_by_end,t.verified_by_end,t.dispatch_miss_500us,t.scheduled_miss_500us])
      assert.ok(Number.isSafeInteger(n) && n>=0 && n<=t.updates)
    assert.ok(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end &&
      t.dispatch_by_end-t.verified_by_end<=workers*16 && t.dispatch_miss_500us<=t.scheduled_miss_500us)
  }
  assert.equal(manifest[3],'assignment_sha256='+sha('key.txt'))
  const key = lines(dir,'key.txt')
  assert.equal(key.length,2)
  assert.match(key[0],/^[a-f0-9]{32}$/)
  assert.equal([...key[1]].sort().join(''),'AAAABBBB')

  const out = ['# Blinded WebSocket A/A control','',
    'All 16 trials use one Native AOT binary with SHA-256 `'+binary+'`. A salted commitment fixes the first label of each pair before timing. The key is revealed after hashing the complete trial file. Each label runs first four times.','',
    (shared?'Four sender and worker pairs share four CPUs with '+replies+' verification. Each fresh process gets two seconds':
      'Two senders and two workers use disjoint CPU masks. Each fresh process gets four seconds')+
    ' to warm up, then 315,000 updates/s for four seconds. Verified/s counts replies by cutoff. Latency and CPU include the drain. Misses count delays of at least 500 µs.','']
  const row = table(out,'Pair','Run','Label','Verified/s','Server µs/update','Dispatch p99 µs','Scheduled p99 µs','Dispatch misses','Scheduled misses')
  const deltas = []
  for (const [i,first] of [...key[1]].entries()) {
    const pair=trials.slice(2*i,2*i+2)
    const labels=first==='A'?'AB':'BA'
    for (const [j,t] of pair.entries()) row(i+1,t.run,labels[j],t.verified_by_end/4,t.cpu_us_update.toFixed(3),
      t.dispatch_p99_us,t.scheduled_p99_us,t.dispatch_miss_500us,t.scheduled_miss_500us)
    deltas.push(spread(...pair))
  }
  out.push('','## Within-pair variation','',
    'Verified rate, CPU and scheduled p99 use the absolute difference divided by the pair mean. Late share uses absolute percentage points. Budgets are diagnostic limits for every pair, without confidence or winner claims.','')
  const fields = Object.keys(budgets)
  const show = values=>fields.map(k=>values[k].toFixed(3))
  const within = d=>fields.every(k=>d[k]<=budgets[k])
  const delta = table(out,'Pair','Verified %','CPU %','Scheduled p99 %','Late share pp','Within all budgets')
  delta('Budget',...show(budgets),'—')
  for (const [i,d] of deltas.entries()) delta(i+1,...show(d),within(d)?'yes':'no')
  delta('Median',...fields.map(k=>median(deltas,d=>d[k]).toFixed(3)),'—')
  delta('Maximum',...fields.map(k=>Math.max(...deltas.map(d=>d[k])).toFixed(3)),deltas.filter(within).length+'/8')
  out.push('',deltas.every(within)?'Every pair met the repeatability budgets.':'At least one identical-binary pair exceeded a repeatability budget.')
  const sustained = trials.filter(t=>t.verified_by_end>=.99*t.updates).length
  if (shared || source[1]===source[2]) out.push('',
    sustained+'/16 trials verified at least 99% of offered work by cutoff. A repeatable overload cannot qualify a baseline.')
  writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
  const pairs=deltas.filter(within).length
  return {pairs,sustained,qualified:pairs===deltas.length && sustained===trials.length}
}

if (import.meta.main) {
  const result=reportControl(process.argv[2] ?? 'artifacts/blind')
  if (process.argv.includes('--require-repeatable') && !result.qualified) {
    console.error('Identical binaries exceeded a variation budget or missed the delivery floor. Do not accept a performance win from this comparison.')
    process.exitCode=1
  }
}
