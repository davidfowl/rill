import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import assert from 'node:assert/strict'

const dir = process.argv[2]
const hz = Number(readFileSync(join(dir,'manifest.txt'),'utf8').match(/CLK_TCK=(\d+)/)?.[1])
assert(hz>0)
const [header,...lines] = readFileSync(join(dir,'idle.csv'),'utf8').trim().split('\n')
assert.equal(header,'version,run,mode,rss_KiB,timed_out,ready,detached,elapsed_ms,cpu_ticks,voluntary,involuntary')
assert.equal(lines.length,12)
const output = ['# Four epoll workers and a listener at idle','',
  'Each of the 4,096 WebSockets has a five-minute deadline. The client checks state before and after the pause. Each entry is the median of three trials. Traced waits and passive measurements come from separate processes.','',
  '| Version | Timeouts in 3.25 s under strace | Passive interval ms | Voluntary switches | Involuntary switches | CPU ticks | RSS MiB |',
  '|---|---:|---:|---:|---:|---:|---:|']
for (const version of ['before','after']) {
  const medians = {}
  for (const mode of ['trace','passive']) {
    const values = [1,2,3].map(run=>{
      const match = lines.filter(l=>l.startsWith([version,run,mode,''].join(',')))
      assert.equal(match.length,1)
      const cols = match[0].split(',').map(v=>v===''?null:Number(v))
      assert.equal(cols.length,11)
      assert(cols[3]>0)
      const measured = mode==='trace'?cols.slice(4,7):cols.slice(7)
      const other = mode==='trace'?cols.slice(7):cols.slice(4,7)
      assert(measured.every(n=>Number.isSafeInteger(n)&&n>=0) && other.every(n=>n===null))
      if (mode==='trace') assert(cols[4]>0 && cols[5]===0)
      else assert(cols[7]>=3200 && cols[7]<5000)
      return cols
    })
    medians[mode] = i=>values.map(row=>row[i]).sort((a,b)=>a-b)[1]
  }
  const {trace,passive} = medians
  output.push('| '+[version,trace(4),passive(7),passive(9),passive(10),passive(8),(passive(3)/1024).toFixed(2)].join(' | ')+' |')
}
output.push('','The process CPU clock reports '+hz+' ticks per second. A zero delta can hide work within a tick. The trace counts completed epoll calls that timed out. It excludes calls still waiting at detach. RSS is sampled before the passive interval.')
writeFileSync(join(dir,'summary.md'),output.join('\n')+'\n')
