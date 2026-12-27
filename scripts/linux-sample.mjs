// Sample a child server only. Never export raw addresses, thread IDs or command lines.
import { readFileSync, readdirSync, writeFileSync } from 'node:fs'
import { execFileSync } from 'node:child_process'
import { setTimeout as sleep } from 'node:timers/promises'
import assert from 'node:assert/strict'
const [, , pid, path, duration] = process.argv
assert(/^\d+$/.test(pid) && Number(duration) > 1)
const tickHz = Number(execFileSync('getconf', ['CLK_TCK']))
const read = f => readFileSync('/proc/' + pid + '/' + f, 'utf8')
const fields = txt => Object.fromEntries([...txt.matchAll(/^(\w+):\s+(\d+)/gm)].map(m=>[m[1], +m[2]]))
const frames = new Map()
const table = ['elapsed_s,threads,seen_threads,rss_KiB,pss_KiB,private_KiB,user_s,system_s,minor_faults,major_faults,vol_cs,invol_cs,mapped_stacks,stack_vma_KiB,stack_rss_KiB']
const start = performance.now()
let details
for (let i = 0; i <= +duration; i++) {
  if (i) await sleep(Math.max(0, start + i * 1000 - performance.now()))
  const stat = read('stat').split(') ').at(-1).split(' ')
  const mem = fields(read('smaps_rollup'))
  const ids = readdirSync('/proc/' + pid + '/task')
  for (const id of ids) {
    const prefix = 'task/' + id + '/'
    try {
      const status = fields(read(prefix + 'status'))
      const name = read(prefix + 'comm').trim().replaceAll(',', '_')
      const thread = frames.get(id) ?? { name }
      thread.vol = status.voluntary_ctxt_switches
      thread.invol = status.nonvoluntary_ctxt_switches
      const cpu = read(prefix + 'stat').split(') ').at(-1).split(' ')
      thread.user = +cpu[11] / tickHz
      thread.kernel = +cpu[12] / tickHz
      frames.set(id, thread)
      // A task sleeping in a syscall exposes its userspace stack pointer.
      // Keep the last observed pointer for this live thread when it runs.
      const syscall = read(prefix + 'syscall').trim().split(' ')
      if (syscall.length >= 3 && +syscall.at(-2)) thread.sp = +syscall.at(-2)
    } catch (e) {
      if (!['EACCES','EPERM','ENOENT','ESRCH'].includes(e.code)) throw e
    }
  }
  const regions = read('smaps').split(/\n(?=[0-9a-f]+-[0-9a-f]+ )/).filter(r=>r.includes(' rw-p '))
    .map(r=>{ const [a,b]=r.split(' ',1)[0].split('-').map(v=>parseInt(v,16))
      return { a, b, ...fields(r) } })
  const stacks = new Set()
  const totals = {vol:0,invol:0}
  details = ['thread,user_s,system_s,vol_cs,invol_cs,stack_vma_KiB,stack_rss_KiB']
  for (const [id, t] of frames) {
    totals.vol += t.vol
    totals.invol += t.invol
    if (!ids.includes(id)) continue
    const m = regions.find(r=>r.a<=t.sp && t.sp<r.b)
    if (m) stacks.add(m)
    details.push([t.name,t.user,t.kernel,t.vol,t.invol,m?.Size,m?.Rss].join(','))
  }
  const sum = k => [...stacks].reduce((v,m)=>v+m[k],0)
  table.push([((performance.now()-start)/1000).toFixed(3),ids.length,frames.size,mem.Rss,mem.Pss,
    mem.Private_Dirty+mem.Private_Clean,+stat[11]/tickHz,+stat[12]/tickHz,stat[7],stat[9],totals.vol,
    totals.invol,stacks.size,sum('Size'),sum('Rss')].join(','))
  writeFileSync(path+'-process.csv',table.join('\n')+'\n')
  writeFileSync(path+'-threads.csv',details.join('\n')+'\n')
}
