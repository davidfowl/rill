// node scripts/poller-report.mjs <results-directory>
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/native'
const read=name=>readFileSync(join(dir,name),'utf8')
writeFileSync(join(dir,'summary.md'),report(read('manifest.txt'),read('samples.csv')))

function report(manifest, data) {
  const platform = manifest.match(/machine=(\w+)/)?.[1]
  const frequency = +manifest.match(/frequency=(\d+)/)?.[1]
  const [header,...lines] = data.trim().split('\n')
  function check(value,label) { if (!value) throw Error('Invalid poller records: '+label) }
  check(['windows','macos','linux'].includes(platform) && Number.isSafeInteger(frequency) && frequency>0,'manifest')
  check(header==='case,connections,run,ops_per_sample,early_returns,elapsed_ticks','header')
  const sizes=[0,1,64,512]
  const cases=[['idle',sizes,32],['wake',sizes,1],['socket',sizes.slice(1),1]]
  if (platform==='linux') for (const test of ['accept','accept4']) cases.push([test,[16],16])
  if (platform==='linux' && lines.some(line=>line.startsWith('accept4-inherit,')))
    cases.push(['accept4-inherit',[16],16])
  if (platform==='macos') {
    for (const test of ['kevent-single','kevent-batch']) cases.push([test,[64],64])
    for (const test of ['kevent-zero','kevent64-zero','kevent64-now']) cases.push([test,[0],32])
  }
  // The initial measurement predates the posted-packet control.
  const initial = manifest.startsWith('revision=63b6822316ffcf897ade6cd3aeaa2d354ab10e99 ')
  if (platform==='windows' && !initial) cases.push(['iocp',sizes,1])
  const records=new Map()
  for (const line of lines) {
    const parts=line.split(',')
    const [name,n,round,ops,early,raw]=parts
    const id=[name,n,round].join()
    check(parts.length===6 && !records.has(id) && raw.length && Number.isInteger(+early) && +early>=0,id)
    check(/^\d+( \d+)*$/.test(raw),id+' ticks')
    const ticks=raw.split(' ').map(Number)
    check(ticks.length+(+early)===128 && ticks.every(x=>Number.isSafeInteger(x) && x>=0),id+' samples')
    if (+ops>1) check(+early===0,id+' early')
    records.set(id,{ops:+ops, early:+early, values:ticks.map(x=>x*1e6/frequency/ops)})
  }
  const label = {windows:'Windows',macos:'macOS',linux:'Linux'}[platform]
  const out=['# Native poller diagnostics on '+label,'',
    'Times are microseconds per operation. Each run column is a median. The overall median is the middle of the three run medians. The p99 uses all retained samples. Early returns are counted separately across 384 attempts.','',
    '| Case | Connections | Run 1 | Run 2 | Run 3 | Median | p99 | Early |',
    '|---|---:|---:|---:|---:|---:|---:|---:|']
  function median(a) {
    const v=a.slice().sort((x,y)=>x-y)
    return (v[Math.floor((v.length-1)/2)]+v[Math.floor(v.length/2)])/2
  }
  for (const [name,counts,ops] of cases) for (const n of counts) {
    const rounds=[1,2,3].map(i=>{
      const id=[name,n,i].join()
      const result=records.get(id)
      check(result?.ops===ops,id)
      records.delete(id)
      return result
    })
    const medians=rounds.map(t=>median(t.values))
    const values=rounds.flatMap(t=>t.values).sort((a,b)=>a-b)
    const times=[...medians,median(medians),values[Math.ceil(.99*values.length)-1]]
    out.push('| '+[name,n,...times.map(x=>x.toFixed(3)),rounds.reduce((s,t)=>s+t.early,0)].join(' | ')+' |')
  }
  check(records.size===0,'unexpected rows')
  out.push('','Each idle or empty Darwin sample averages 32 polls. Admission samples average 16 already-connected accepts. Darwin registration samples average 64 ready filters. Wake samples measure one signal to one return. The IOCP control posts a packet with no pending socket I/O.')
  return out.join('\n')+'\n'
}
