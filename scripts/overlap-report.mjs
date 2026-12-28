// Fixed Linux CPU masks, one outstanding update per session. Validate the
// entire rotation and all counters before summarizing either binary.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,sum,median,table} from './trial-tables.mjs'
import {rill,natural,config,target,checkTrial,checkLanes,kernel,rate,switches} from './reply-checks.mjs'

const dir=process.argv[2], {revision}=config(dir,true,true)
const trials=read(dir,'pressure'), lanes=read(dir,'lanes')
const probes=read(dir,'poll'), reads=read(dir,'replies')
const engines=[rill,'match-tokio','match-cpp'], names=['Rill','Tokio','C++ epoll']
const modes=['direct','control','direct-loaded','crossed','control-loaded']
const key=t=>[t.profile,t.mode,t.engine,t.run,t.refill,t.completions,t.window].join('/')
const rotation=[]
function pair(profile,mode,engine,run,reverse) {
  for(const window of reverse?[24,16]:[16,24])
    rotation.push(key({profile,mode,engine,run,refill:16,completions:'fifo',window}))
}
const diagnostic=['direct','crossed','control']
for(const run of [1,2]) for(const m of diagnostic) pair('probe',m,rill,run,run===2)
for(const run of [1,2,3]) for(const i of modes.keys()) {
  const j=(i+2*run-2)%5
  for(const k of engines.keys()) {
    const engine=engines[(j+run-1+k)%3]
    if(modes[j].startsWith('control') && engine!==rill) continue
    pair('plain',modes[j],engine,run,(run+j+k)%2)
  }
}
assert.equal(new Set(rotation).size,78)
assert.deepEqual(trials.map(key),rotation)
const twice=k=>[k,k]
assert.deepEqual(lanes.map(key),rotation.flatMap(twice))
assert.deepEqual(probes.map(key),rotation.slice(0,12))
assert.deepEqual(reads.map(key),probes.map(key).flatMap(twice))

for(const t of trials) {
  checkTrial(t,'fifo',true)
  const same=q=>key(t)===key(q)
  const senders=lanes.filter(same)
  checkLanes(t,senders)
  if(t.profile!=='probe') continue
  const p=probes.find(same)
  assert.ok(Object.values(p).slice(7).every(natural))
  assert.equal(p.read_B,22*t.updates)
  assert.equal(p.written_B,18*t.updates)
  assert.ok(p.control_B>=4096 && p.turns>=t.updates && p.polls>0 &&
    p.events>=t.updates && p.repeats<=p.events && p.blocks<=p.turns)
  const a=reads.filter(same)
  assert.deepEqual(a.map(l=>l.lane).sort(),[0,1])
  for(const l of a) {
    assert.ok(Object.values(l).slice(7).every(natural))
    assert.equal(l.updates,senders.find(s=>s.lane===l.lane).updates)
    // Every group except the final drain has 15 or 16 real sends.
    assert.ok(l.groups>0 && l.updates>=(l.groups-1)*15 && l.updates<=l.groups*16)
    assert.ok(l.first_switched<=l.switched_groups && l.switched_groups<=l.groups &&
      l.switched_groups<=l.switched && l.switched<=l.updates && l.switched<=l.voluntary &&
      l.switched-l.first_switched<=l.updates-l.groups)
  }
  assert.ok(sum(a,'voluntary')<=t.client_voluntary)
  t.switched=sum(a,'switched')
  t.first=sum(a,'first_switched')
  t.poll=p
}

const out=['# Overlapping WebSocket replies on separate CPUs','',
  '[Source](https://github.com/davidfowl/rill/commit/'+revision+') · [Host and binaries](manifest.txt) · [All trials](pressure.csv) · [Senders](lanes.csv) · [Waits](replies.csv) · [Poll and allocation controls](poll.csv)','',
  'Two senders, two workers and four distinct logical CPUs under SCHED_OTHER. Each trial verified all replies through drain, progression on 4,092 active connections and four idle expirations. Direct pairs the first sender with the first worker CPU in the manifest. Crossed swaps the two worker CPUs. Loaded spends at least 1 µs extra sender CPU per new update. Control lowers the offer to 180K/s.','',
  '## Optimized runs','',
  'Medians of three fresh processes. Window 16 checks all replies before the next send. Window 24 leaves eight positions in flight. Each refill after the first has 16 positions. All verification stays FIFO. Rates count replies verified within four seconds. CPU per update includes drain. All times are µs. The last column counts individual trials above 300K/s with server CPU under 4.5 µs and scheduled p99 under 500 µs.','']
const plain=trials.filter(t=>t.profile==='plain')
const select=(mode,engine,window)=>plain.filter(t=>t.mode===mode&&t.engine===engine&&t.window===window)
let row=table(out,'Mode','Server','Window','k/s','Server CPU','Kernel','Client CPU','Extra','Busiest sender','Dispatch p99','Reply p99','Scheduled p99','Passes')
const groups=[]
for(const mode of ['direct','direct-loaded','crossed','control','control-loaded']) {
  for(const [i,engine] of engines.entries()) {
    if(mode.startsWith('control') && engine!==rill) continue
    const a=select(mode,engine,16), b=select(mode,engine,24)
    groups.push({mode,name:names[i],a,b})
    for (const g of [a,b]) {
      assert.deepEqual(g.map(t=>t.run),[1,2,3])
      const v=(f,n=2)=>median(g,f).toFixed(n)
      row(mode,names[i],g[0].window,v(rate,3),v(t=>t.cpu_us_update),v(kernel),v(t=>t.client_us_update),v(t=>t.work,3),
        v(t=>100*t.busy,1)+'%',v(t=>t.dispatch_p99_us,0),v(t=>t.p99_us,0),v(t=>t.scheduled_p99_us,0),
        g[0].rate===315000?g.filter(target).length+'/3':'—')
    }
  }
}
out.push('','## Overlap versus full drain','',
  'Strict wins for the 24-position window in the same round. Rate can differ by a few replies near the ceiling. The final columns give median client voluntary switches per thousand replies and minimum divided by maximum active session progress for each window.','')
row=table(out,'Mode','Server','Higher rate','Less server CPU','Less client CPU','Lower dispatch p99','Lower reply p99','Lower scheduled p99','Switches 16','Switches 24','Progress 16','Progress 24')
for(const {mode,name,a,b} of groups) {
  const lower=f=>b.filter((t,i)=>f(t)<f(a[i])).length
  row(mode,name,lower(t=>-rate(t)),lower(t=>t.cpu_us_update),lower(t=>t.client_us_update),
    lower(t=>t.dispatch_p99_us),lower(t=>t.p99_us),lower(t=>t.scheduled_p99_us),
    ...[a,b].map(g=>median(g,switches).toFixed(1)),...[a,b].map(g=>median(g,t=>100*t.least/t.most).toFixed(1)+'%'))
}
out.push('','## Separate diagnostics on Rill','',
  'Totals across two probe trials. The sender sampled per-thread context switches around each reply. The server counted private level-triggered epoll events, work and managed allocations. Each trial also measured a deliberate allocation outside the timed interval. Both probes change timing.','')
row=table(out,'Mode','Window','Updates','Switched reads','First','Later','Waits/1K','Events/wait','Repeats','Would block','Allocated B','GC 0/1/2','Control B')
for(const m of diagnostic) for(const w of [16,24]) {
  const a=trials.filter(t=>t.profile==='probe'&&t.mode===m&&t.window===w)
  const p=a.map(t=>t.poll), n=sum(a,'updates')
  row(m,w,n,(100*sum(a,'switched')/n).toFixed(2)+'%',sum(a,'first'),sum(a,'switched')-sum(a,'first'),
    (1000*sum(p,'polls')/n).toFixed(1),(sum(p,'events')/sum(p,'polls')).toFixed(2),
    sum(p,'repeats'),sum(p,'blocks'),sum(p,'allocated_B'),['gen0','gen1','gen2'].map(k=>sum(p,k)).join('/'),sum(p,'control_B'))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
