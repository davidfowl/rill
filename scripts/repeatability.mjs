// The archived run comparison and the blinded A/A runner use the same units.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {lines, near, read, table} from './trial-tables.mjs'

// Relative percent for verified rate, CPU and scheduled p99. The last
// budget is in percentage points so a zero miss rate is well defined.
export const budgets = Object.freeze({verified:1, cpu:3, scheduled:10, late:1})

export function spread(a,b) {
  const relative = (x,y) => x===y ? 0 : 200*Math.abs(x-y)/(x+y)
  assert.ok(a.rate===b.rate && a.updates===b.updates && a.updates>0)
  const result = {
    verified:relative(a.verified_by_end,b.verified_by_end),
    cpu:relative(a.cpu_us_update,b.cpu_us_update),
    scheduled:relative(a.scheduled_p99_us,b.scheduled_p99_us),
    late:100*Math.abs(a.scheduled_miss_500us-b.scheduled_miss_500us)/a.updates
  }
  assert.ok(Object.values(result).every(Number.isFinite))
  return result
}

function historical(dir) {
  const manifest = lines(dir,'manifest.txt')
  const setup = /candidate=([a-f0-9]{40}) .* cpus=([\d,]+) layout=isolated rounds=(\d+) warm=4 seconds=4 policy=SCHED_OTHER$/.exec(manifest[0])
  assert.ok(setup && +setup[3]>=2)
  const cpus = setup[2].split(',')
  assert.ok(cpus.length===4 && new Set(cpus).size===4)
  assert.equal(manifest[1],`study=isolated315 client=${cpus.slice(0,2)} server=${cpus.slice(2)} workers=2`)
  const hashes = manifest.filter(s=>s.endsWith('  candidate/artifacts/peers/aot-speed/RillAot'))
  assert.equal(hashes.length,1)
  assert.match(hashes[0],/^[a-f0-9]{64}  /)
  const runs = read(dir,'pressure').filter(r=>r.profile==='candidate' && r.rate!==0)
  assert.deepEqual(runs.map(r=>r.run),Array.from({length:+setup[3]},(_,i)=>i+1))
  const out = ['# Repeated runs of one Rill binary','',
    'Source `'+setup[1]+'` · Native AOT SHA-256 `'+hashes[0].slice(0,64)+'`','',
    'Each trial offered 315,000 updates/s for four seconds. Verified/s counts replies checked before cutoff. CPU and all latency measurements include drain. Times are in µs.','']
  const rate = table(out,'Run','Verified by cutoff','Verified/s','Left to drain','Server CPU/update','Dispatch delay p99','Dispatch to verification p99','Scheduled p99')
  for (const t of runs) {
    assert.ok(t.engine==='match-aot-speed-wheel' && t.workers===2 && t.senders===2 &&
      t.clients===4096 && t.expired===4 && t.least>0 && t.window===16 && t.refill===16 &&
      t.completions==='fifo' && t.pacing==='pooled-batch' && t.ordering==='shuffle' && t.masks==='buffer')
    assert.ok(t.rate===315000 && t.updates===4*t.rate && t.seconds>=4 && t.cpu_us_update>0)
    near(t.updates_s,t.updates/t.seconds)
    near(t.cpu_us_update,t.cpu_s*1e6/t.updates)
    assert.ok([t.verified_by_end,t.dispatch_by_end,t.scheduled_miss_500us,t.dispatch_miss_500us].every(Number.isSafeInteger))
    assert.ok(t.verified_by_end>0 && t.verified_by_end<=t.dispatch_by_end && t.dispatch_by_end<=t.updates &&
      t.dispatch_by_end-t.verified_by_end<=t.window*t.senders && t.dispatch_miss_500us<=t.scheduled_miss_500us &&
      t.scheduled_miss_500us<=t.updates && t.scheduled_p99_us>=Math.max(t.dispatch_p99_us,t.p99_us))
    rate(t.run,t.verified_by_end,t.verified_by_end/4,t.updates-t.verified_by_end,t.cpu_us_update.toFixed(3),
      t.dispatch_p99_us,t.p99_us,t.scheduled_p99_us)
  }
  out.push('','A miss takes at least 500 µs from scheduled arrival to verified reply. Each run checks all 1,260,000 arrivals.','')
  const miss = table(out,'Run','Late at dispatch','Newly late after dispatch','Total misses','Miss share')
  for (const t of runs) {
    miss(t.run,t.dispatch_miss_500us,t.scheduled_miss_500us-t.dispatch_miss_500us,
      t.scheduled_miss_500us,(100*t.scheduled_miss_500us/t.updates).toFixed(3)+'%')
  }
  out.push('','## Pairwise spread','',
    'These are all pairings of the archived trials. The comparisons share runs. The limits below were chosen after these measurements.','')
  const row = table(out,'Runs','Verified/s %','Server CPU %','Scheduled p99 %','Miss share pp','Outside budget')
  row('Limit',budgets.verified,budgets.cpu,budgets.scheduled,budgets.late,'')
  const failures = new Set()
  for (const [i,a] of runs.entries()) for (const b of runs.slice(i+1)) {
    const delta = spread(a,b)
    const over = Object.keys(budgets).filter(k=>delta[k]>budgets[k])
    for (const k of over) failures.add(k)
    row(a.run+' vs '+b.run,...Object.keys(budgets).map(k=>delta[k].toFixed(3)),over.join(', ')||'none')
  }
  out.push('',failures.size?'**Outside the repeatability budget.**':'**Within the repeatability budget.**',
    'Relative spread divides the absolute difference by the pair mean. Miss share uses absolute percentage points. Checks use unrounded values.','')
  writeFileSync(join(dir,'repeatability.md'),out.join('\n'))
  return failures.size===0
}

if (import.meta.main) {
  const [, , dir, flag] = process.argv
  assert.ok(dir && (flag===undefined || flag==='--require-repeatable'),
    'node scripts/repeatability.mjs <isolated315-directory> [--require-repeatable]')
  if (!historical(dir) && flag) process.exitCode = 1
}
