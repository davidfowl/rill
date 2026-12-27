// Two passive snapshots during the timed part of a pressure trial. /proc/net
// includes all TCP in the same network namespace. Never log addresses or PIDs.
import assert from 'node:assert/strict'
import { readFileSync, readdirSync, writeFileSync } from 'node:fs'
import { execFileSync } from 'node:child_process'
import { setTimeout as sleep } from 'node:timers/promises'
const [, , client, server, path, seconds] = process.argv
assert([client, server].every(p => /^\d+$/.test(p)) && Number(seconds) >= 1)
const hz = Number(execFileSync('getconf', ['CLK_TCK']))
const read = f => readFileSync('/proc/'+f,'utf8').trim()
const times = f => read(f).split(') ').at(-1).split(' ')
assert.equal(times(server+'/stat')[1], client)

function threads(pid) {
  const result = new Map()
  for (const id of readdirSync('/proc/'+pid+'/task')) {
    const prefix = pid+'/task/'+id+'/'
    try {
      const t = times(prefix+'stat')
      const [run, wait, slices] = read(prefix+'schedstat').split(/\s+/).map(Number)
      const counts = Object.fromEntries([...read(prefix+'status').matchAll(/^(\w+):\s+(\d+)/gm)].map(m=>[m[1], +m[2]]))
      const name = read(prefix+'comm').replace(/[^ A-Za-z0-9._-]/g,'_')
      result.set(id+'-'+t[19], { name, user:+t[11], system:+t[12], run, wait, slices,
        voluntary:counts.voluntary_ctxt_switches, involuntary:counts.nonvoluntary_ctxt_switches })
    } catch (e) {
      if (!['ENOENT','ESRCH'].includes(e.code)) throw e
    }
  }
  return result
}
function tcp() {
  const counters = {}
  for (const file of ['snmp','netstat']) {
    const lines = read(server+'/net/'+file).split('\n')
    for (let i=0; i<lines.length; i+=2) {
      if (!/^Tcp(Ext)?:/.test(lines[i])) continue
      const values = lines[i+1].split(/\s+/)
      for (const [n,k] of lines[i].split(/\s+/).entries()) if (n) counters[k] = +values[n]
    }
  }
  return counters
}
function snapshot() {
  return { client:threads(client), server:threads(server), tcp:tcp(), now:performance.now() }
}
const a = snapshot()
await sleep(+seconds*1000)
const b = snapshot()
const span = b.now-a.now
const rows = ['side,thread,elapsed_ms,user_ms,kernel_ms,on_cpu_ms,run_queue_ms,slices,voluntary,involuntary']
for (const side of ['server','client']) {
  for (const [id, end] of b[side]) {
    const start = a[side].get(id)
    if (!start) continue
    const delta = k => end[k]-start[k]
    rows.push([side, end.name,span.toFixed(3),delta('user')*1000/hz,delta('system')*1000/hz,
      (delta('run')/1e6).toFixed(3),(delta('wait')/1e6).toFixed(3),delta('slices'),
      delta('voluntary'),delta('involuntary')].join(','))
  }
}
writeFileSync(path+'-threads.csv',rows.join('\n')+'\n')
const metrics = ['InSegs','OutSegs','RetransSegs','InErrs','OutRsts','ActiveOpens','PassiveOpens',
  'DelayedACKs','DelayedACKLocked','DelayedACKLost','TCPBacklogCoalesce','TCPRcvCoalesce',
  'TCPAutoCorking','TCPBacklogDrop','TCPTimeouts','TCPSynRetrans','TCPOrigDataSent']
const tcpRows = ['counter,delta']
for (const k of metrics) if (k in a.tcp && k in b.tcp) tcpRows.push(k+','+(b.tcp[k]-a.tcp[k]))
writeFileSync(path+'-tcp.csv',tcpRows.join('\n')+'\n')
