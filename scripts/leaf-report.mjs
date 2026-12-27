// node scripts/leaf-report.mjs <results-directory>
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/turns'
const files={}
for (const file of ['manifest.txt','pressure.csv','leaves.csv'])
  files[file]=readFileSync(join(dir,file),'utf8')
writeFileSync(join(dir,'summary.md'),leafReport(files))

function leafReport(files) {
  function check(ok,msg) { if (!ok) throw Error('Invalid CPU profile, '+msg) }
  function csv(name) {
    const [header,...lines] = files[name+'.csv'].trim().split('\n')
    const keys=header.split(',')
    return lines.map(line=>{
      const data=line.split(',')
      check(data.length===keys.length, name+' columns')
      return Object.fromEntries(keys.map((k,i)=>[k,data[i]]))
    })
  }
  const metadata=files['manifest.txt']
  check(metadata.includes('mode=diagnostic cpu=ITIMER_VIRTUAL') &&
    metadata.includes('policy=SCHED_BATCH warm=3 seconds=8 periods_us=1379,2131'), 'settings')
  const trials=csv('pressure'), samples=csv('leaves')
  const order=trials.map(t=>t.profile+t.run)
  check(order.join(' ')==='rill1 cpp1 cpp2 rill2', 'order')
  const counts=new Map()
  for (const row of samples) {
    const key=row.profile+row.run, name=row.image+','+row.symbol
    check(order.includes(key) && row.image && row.symbol &&
      Number.isSafeInteger(+row.samples) && +row.samples>0, 'sample')
    if (!counts.has(key)) counts.set(key,new Map())
    const group=counts.get(key)
    check(!group.has(name),'duplicate symbol')
    group.set(name,+row.samples)
  }
  const output=['# WebSocket server CPU samples','',
    'Two diagnostic runs per server, in execution order. User and kernel time come from process counters over verified updates. Sample counts cover the first eight seconds after warm-up. The process timer advances on user CPU. Signals can arrive on another thread or at system call return. Counts cannot estimate kernel costs or predict speedups.','',
    '| Server | Period µs | Verified updates | User µs/update | Kernel µs/update | Samples | Unknown or `_init` |',
    '|---|---:|---:|---:|---:|---:|---:|']
  const title={rill:'Rill',cpp:'C++ epoll'}
  for (const t of trials) {
    check(t.engine===(t.profile==='rill'?'match-aot-speed-wheel':'match-cpp') &&
      t.clients==='4096' && t.expired==='4' && t.idle_ms==='3000' && t.seconds>=8 &&
      t.workers==='4' && t.senders==='4' && t.window==='16' && t.refill==='1' &&
      t.pacing==='unpaced' && t.ordering==='paired' && t.completions==='fifo' &&
      t.least>0 && t.least*4092<=+t.updates && +t.updates<=t.most*4092, 'workload')
    check(t.server_user_s>0 && +t.server_user_s<+t.cpu_s &&
      Math.abs(t.updates_s*t.seconds-t.updates)<.001 &&
      Math.abs(t.cpu_us_update*t.updates/1e6-t.cpu_s)<.001, 'accounting')
    const group=counts.get(t.profile+t.run)
    check(group?.size>1,'missing samples')
    let total=0, unknown=0
    for (const [name,hits] of group) {
      total+=hits
      if (/,(unknown|_init)$/.test(name)) unknown+=hits
    }
    const per=s=>(s*1e6/t.updates).toFixed(3)
    output.push(`| ${title[t.profile]} ${t.run} | ${t.run==='1'?1379:2131} | ${t.updates} | ${per(t.server_user_s)} | ${per(t.cpu_s-t.server_user_s)} | ${total} | ${unknown} |`)
  }
  for (const id of ['rill','cpp']) {
    output.push('','## '+title[id], '',
      'Ten most frequent locations across both runs. The executable and common protocol use the nearest preceding text symbol. Other libraries use the dynamic linker. Inlined code shares a symbol with its caller.', '',
      '| Image | Symbol | Run 1 | Run 2 | Combined share |','|---|---|---:|---:|---:|')
    const a=counts.get(id+'1'), b=counts.get(id+'2')
    const sum=k=>(a.get(k)??0)+(b.get(k)??0)
    const keys=[...new Set([...a.keys(),...b.keys()])]
    const n=keys.reduce((n,k)=>n+sum(k),0)
    for (const k of keys.sort((x,y)=>sum(y)-sum(x)).slice(0,10)) {
      const [image,name]=k.split(',')
      const symbol=name.length>84?name.slice(0,38)+'…'+name.slice(-34):name
      output.push(`| ${image} | \`${symbol}\` | ${a.get(k)??0} | ${b.get(k)??0} | ${(100*sum(k)/n).toFixed(1)}% |`)
    }
  }
  return output.join('\n')+'\n'
}
