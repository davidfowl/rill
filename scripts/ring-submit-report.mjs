// Separate instrumented build, counting calls over each worker's lifetime.
import assert from 'node:assert/strict'
import {writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {read,table,sum} from './trial-tables.mjs'
import {natural} from './reply-checks.mjs'
import {compareLinux} from './linux-io-report.mjs'

const dir=process.argv[2]
const {out,profiles,names}=compareLinux(dir,'ring-submit')
const counts=read(dir,'counts')
assert.deepEqual(counts.map(t=>t.profile),['ring','batch'].flatMap(p=>Array(4).fill(p)))
for(const q of counts) {
  assert.ok(['reads','enters','waits','groups','largest'].every(k=>natural(q[k])) && q.reads>0 && q.enters>0)
  if(q.profile==='ring') assert.ok(q.largest===0 && q.groups===0 && q.enters>=q.reads)
  else assert.ok(q.largest>1 && q.largest<=8 && q.groups>0 && q.enters>=q.groups &&
    q.reads>q.groups && q.reads<=q.groups*q.largest)
}

out.push('','## Diagnostic syscall counts','',
  'One separate build at 315K/s. Totals across all four workers include handshakes, warm-up, drain and shutdown. '+
  'Entries count all io_uring_enter calls including wakes and cancellation. Reads count asynchronous receive requests. '+
  'The ratio can exceed one. These are independent runs with different amounts of work in warm-up.','')
const stat=table(out,'Server','Reads','Enters','Enters/read','ppoll','Reads/group','Max group')
for(const p of ['ring','batch']) {
  const a=counts.filter(t=>t.profile===p)
  stat(names[profiles.indexOf(p)],sum(a,'reads'),sum(a,'enters'),(sum(a,'enters')/sum(a,'reads')).toFixed(3),
    sum(a,'waits'),p==='ring'?1:(sum(a,'reads')/sum(a,'groups')).toFixed(2),p==='ring'?1:Math.max(...a.map(t=>t.largest)))
}
writeFileSync(join(dir,'summary.md'),out.join('\n')+'\n')
console.log(out.join('\n'))
