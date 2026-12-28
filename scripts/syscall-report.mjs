// Parse strace -ff -qq -s 0 files. Keep only counts and I/O shapes.
import assert from 'node:assert/strict'
import {readdirSync, readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir = process.argv[2]
const read = file=>readFileSync(join(dir,file),'utf8')
const threads = phase=>readdirSync(dir).filter(file=>file.startsWith(phase+'.') && /^\d+$/.test(file.split('.')[1]))
const csv = ['phase,call,count']
const phases = ['setup','server','client']
if (readdirSync(dir).includes('server-http.log')) phases.push('server-http','client-http','server-redis','client-redis')
for (const phase of phases) {
  const histogram = new Map()
  const count = key=>histogram.set(key,(histogram.get(key)??0)+1)
  const row = read(phase+'.row').trim().split(',')
  assert.equal(row[0],'match-aot-speed-wheel')
  if (phase.includes('-')) {
    assert.equal(row[2],phase.split('-')[1])
    assert.equal(+row[4],row[2]==='http'?8:24)
    assert(+row[7]>0 && +row[21]>0)
  } else {
    assert.equal(+row[2],4096)
    assert.equal(+row[5],phase==='setup'?0:4)
    assert(+row[4]>0 && +row[14]>0)
  }
  for (const thread of threads(phase)) {
    // Linux accept and client connect run on separate dedicated threads.
    const lines = read(thread).trim().split('\n')
    const client = lines.some(l=>l.startsWith('connect(') && l.includes('AF_INET,'))
    const fds = new Set()
    for (const line of lines) {
      const call = /^(\w+)\(/.exec(line)?.[1]
      if (!call) continue
      if (phase==='setup') {
        const socket = /^socket\(AF_INET, (SOCK_STREAM[^,]*), IPPROTO_TCP\)\s+= (\d+)/.exec(line)
        if (socket && client) {
          fds.add(socket[2])
          count('client '+socket[1])
        }
        const fd = /^\w+\((\d+),/.exec(line)?.[1]
        if (call==='fcntl' && fds.has(fd) && line.includes('F_SETFD, FD_CLOEXEC')) count('client fcntl FD_CLOEXEC')
        if (call==='setsockopt' && line.includes('TCP_NODELAY')) {
          assert.match(line,/\[1\], 4\)\s+= 0$/)
          count((client?'client':'server')+' TCP_NODELAY')
        }
        if (call==='accept4') {
          assert(line.includes('SOCK_CLOEXEC') && line.includes('SOCK_NONBLOCK'))
          if (/ = \d+$/.test(line)) count('accepted')
          else if (line.includes('EAGAIN')) count('accept4 EAGAIN')
          else count('other accept4')
        }
        if (call==='epoll_ctl' && /\bdata=(0|0x0)\}/.test(line))
          count('listener '+line.split(', ')[1]+(line.includes('ONESHOT')?' one-shot':' level'))
        continue
      }
      if (line.includes('<detached')) { count(call+' detached'); continue }
      if (call==='recvfrom' || call==='sendto') {
        const io = /\.\.\., (\d+), (\w+), NULL, (?:0|NULL)\)\s+= (\d+)$/.exec(line)
        if (!io) count(call+' '+(/= -1 (\w+)/.exec(line)?.[1]??'other'))
        else if (phase==='client-http' && call==='recvfrom')
          count(call+' '+io[2]+(io[1]===io[3]?' returned all remaining bytes':' returned partial bytes'))
        else count(call+' '+io[1]+' '+io[2]+' returned '+io[3])
      } else if (call==='epoll_wait' || call==='epoll_pwait2') {
        const n = Number(line.split('= ').at(-1))
        count(call+(n>0?' ready':n===0?' timeout':' error'))
      } else count(call)
    }
  }
  if (phase==='setup') assert.equal(histogram.get('accepted'),4096)
  else for (const name of ['sendto','recvfrom']) assert([...histogram.keys()].some(k=>k.startsWith(name+' ') && k.includes('returned')))
  for (const key of [...histogram.keys()].sort()) csv.push([phase,key,histogram.get(key)].join(','))
}
writeFileSync(join(dir,'calls.csv'),csv.join('\n')+'\n')
