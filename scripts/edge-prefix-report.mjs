import assert from 'node:assert/strict'
import {existsSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,lines,table,sum} from './trial-tables.mjs'
import {checkCounters,rill,natural} from './reply-checks.mjs'
import {compareLinux} from './linux-io-report.mjs'

const dir=process.argv[2]
const {out,profiles,names,med,high}=compareLinux(dir,'edge-prefix')
out.push('','## Backlog at 315K/s','',
  'Counts sum three runs per row. At cutoff, unsent work is still waiting for dispatch. Outstanding work has been dispatched and awaits verification. '+
  'Misses include the drain. A sender can be late while waiting for a previous reply to release a credit. '+
  'CPU demand estimates the cores needed at 315K/s from median combined server and client CPU per update. Each run has four shared logical CPUs.','')
const backlog=table(out,'Server','Client','CPU demand','Unsent','Outstanding','Late at dispatch','Newly late after dispatch','All late')
for(const mode of ['high','high-loaded']) for(const [i,p] of profiles.entries()) {
  const a=high.filter(t=>t.profile===p && t.mode===mode)
  const sent=sum(a,'dispatch_by_end'), verified=sum(a,'verified_by_end')
  const late=sum(a,'scheduled_miss_500us'), dispatch=sum(a,'dispatch_miss_500us')
  backlog(names[i],mode==='high'?'Ordinary':'Loaded',med(a,t=>(t.cpu_us_update+t.client_us_update)*.315),
    sum(a,'updates')-sent,sent-verified,dispatch,late-dispatch,late)
}
const probe=read(dir,'probe'), polls=read(dir,'poll')
const expected=[]
for(const run of [1,2,3]) for(const i of [0,1,3,2]) expected.push([profiles[(i+run-1)%4],run])
for(const rows of [probe,polls]) assert.deepEqual(rows.map(t=>[t.profile,t.run]),expected)
for(const [i,t] of probe.entries()) {
  const q=polls[i]
  assert.ok(t.rate===315000 && q.rate===t.rate && t.engine===rill && t.workers===4 && t.senders===4 &&
    t.window===16 && t.refill===16 && t.pacing==='pooled-sleep' && t.completions==='fifo')
  // The driver refuses runs without the exact paced warm-up count.
  checkCounters({...t,primer:39375},true)
  for(const [k,v] of Object.entries(q)) if(k!=='profile') assert.ok(natural(v),k)
  assert.ok(q.turns>=t.updates && q.polls>0 && q.calls===q.polls && q.repeats<=q.events &&
    q.forwarded===0 && q.sleeps===0 && q.merged===0 && q.control_B>=4096)
  assert.equal(q.read_B,t.updates*22)
  assert.equal(q.written_B,t.updates*18)
  q.updates=t.updates
}
out.push('','## Separate counter windows','',
  'The client checks state and drains every reply before the final sample. Worker counters span the 1,260,000 verified updates per trial. '+
  'A poll counts a visit to the private epoll driver. Would-block includes read and write attempts. '+
  'Rates per thousand are medians of three trials. Allocation and GC columns sum all three server process intervals. '+
  'Each positive allocation control had to detect at least 4,096 bytes.','')
const row=table(out,'Server','Polls/1K','Events/1K','Repeats/1K','Would-block/1K','Allocated B','Gen 0/1/2','Pause ticks','Min control B')
for(const [i,p] of profiles.slice(0,4).entries()) {
  const a=polls.filter(t=>t.profile===p)
  const per=k=>med(a,t=>1000*t[k]/t.updates,3)
  row(names[i],per('calls'),per('events'),per('repeats'),per('blocks'),sum(a,'allocated_B'),
    ['gen0','gen1','gen2'].map(k=>sum(a,k)).join('/'),sum(a,'pause_ticks'),Math.min(...a.map(t=>t.control_B)))
}
const sampled=lines(dir,'manifest.txt').some(l=>l.startsWith('perf version '))
for(const file of ['cpu','leaves']) assert.equal(existsSync(join(dir,file+'.csv')),sampled)
if(sampled) {
  const categories=read(dir,'cpu'),leaves=read(dir,'leaves')
  for(const a of [categories,leaves]) {
    const seen=new Set()
    for(const t of a) {
      const label=t.category??t.symbol
      const key=[t.profile,t.process,t.domain,label].join('/')
      assert.ok(profiles.includes(t.profile) && t.rate===315000 && ['server','client'].includes(t.process) &&
        ['kernel','user','unknown'].includes(t.domain) && label && natural(t.samples) && t.samples>0 && !seen.has(key))
      seen.add(key)
    }
  }
  out.push('','## Linux CPU samples','',
    'A separate six-second trial per profile requested 997 samples/s for four seconds on both processes. '+
    'Percentages use all on-CPU samples for the named process, including unknowns. A syscall on a kernel stack can include TCP processing or wakeups. '+
    'Unknown means the execution domain could not be identified. A known user mapping can lack a symbol name. '+
    'Off-CPU waits are outside the sample. '+
    'See the [sample counts](cpu.csv) and [top instruction symbols](leaves.csv).','')
  const stats=table(out,'Server','Side','Samples','Kernel send %','Kernel receive %','Kernel epoll %','Other kernel %','User %','Unknown %')
  for(const [i,p] of profiles.entries()) for(const who of ['server','client']) {
    const match=t=>t.profile===p && t.process===who
    const a=categories.filter(match), b=leaves.filter(match), total=sum(a,'samples')
    assert.ok(total>0)
    const domain=d=>sum(a.filter(t=>t.domain===d),'samples')
    for(const d of ['kernel','user','unknown']) {
      const top=b.filter(t=>t.domain===d)
      assert.ok(top.length<=20 && (top.length>0)===(domain(d)>0) && sum(top,'samples')<=domain(d))
    }
    const calls=re=>sum(a.filter(t=>t.domain==='kernel' && re.test(t.category)),'samples')
    const send=calls(/^sendto$/), recv=calls(/^recvfrom$/), poll=calls(/^epoll_/)
    const values=[send,recv,poll,domain('kernel')-send-recv-poll,domain('user'),domain('unknown')]
    stats(names[i],who,total,...values.map(n=>(100*n/total).toFixed(2)))
  }
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log(out.join('\n'))
