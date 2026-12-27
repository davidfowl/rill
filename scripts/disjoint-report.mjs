// Report the CPU budget split and Linux scheduler snapshots.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir = process.argv[2] ?? 'artifacts/split'
const files = {}
for (const file of ['pressure.csv','threads.csv','tcp.csv','lifetime.csv']) {
  files[file] = readFileSync(join(dir,file),'utf8')
}
writeFileSync(join(dir,'summary.md'),report(files))

function report(files) {
  function check(ok,message) { if(!ok) throw Error(message) }
  function records(name) {
    const [header,...rows]=files[name+'.csv'].trim().split('\n')
    const keys=header.split(',')
    return rows.map(line=>{
      const fields=line.split(',')
      check(fields.length===keys.length,name+' columns')
      return Object.fromEntries(keys.map((k,i)=>[k,fields[i]!=='' && Number.isFinite(+fields[i]) ? +fields[i] : fields[i]]))
    })
  }
  const p=records('pressure'), threads=records('threads'), tcp=records('tcp'), loops=records('lifetime')
  const lanes=p.some(t=>t.layout==='paired')
  const layouts=lanes ? ['blocks','two_clients','pin_clients','two_workers','pin_both','paired','paired16','paired8'] :
    ['shared','one_client','blocks','alternating','one_server']
  const n=layouts.length*4
  check(p.length===n && loops.length===n && threads.length===p.reduce((s,t)=>s+t.senders+t.workers,0),'trials')
  const out=lanes ? [
    '# One WebSocket sender per core','',
    'The client and server have two separate CPUs each. Each step changes one variable. Two senders keep the same total window of 64 until the last two steps. The pinned worker tests keep both senders pinned. Paired order aligns sender and worker by connection index. The second pass reverses the layout order.','',
    'Wait is average runnable time divided by wall time for each group of named threads in the two-second sample. CPU per update covers the whole server process.',''
  ] : ['# Separating sender and server CPU budgets','',
    'One Linux runner, four senders, four workers, 4,096 sockets, 16 requests in flight per sender. Each row is a single trial. The second pass reverses the order. Masks name logical CPUs. The two disjoint 2+2 layouts separate adjacent and alternating CPUs. See the manifest for reported core topology.','',
    'Server and client cores are process CPU time divided by elapsed wall time. Wait is the mean fraction of wall time spent runnable on the scheduler queue for the four named threads on each side. Wait uses a two-second sample during measurement. TCP retransmissions cover the network namespace.','']
  const row=(...cells)=>out.push('| '+cells.join(' | ')+' |')
  for(const rate of [0,300000]) {
    out.push(rate?'## 300K arrivals/s':'## Saturation','')
    if(rate) out.push('The verified rate counts only replies received and checked inside four seconds. Latency and CPU include catch-up. Each client keeps the original arrival clock.','')
    row('Run',...(lanes?['Layout','Senders × window','Workers']:['Client CPUs','Server CPUs']),'Verified k/s','Client cores','Server cores','Client wait','Server wait','Server µs/update','Send p99 µs','Dispatch p99 ms','Scheduled p99 ms','Retransmits')
    if (lanes) row('---:','---','---','---:',...Array(10).fill('---:'))
    else row(...Array(13).fill('---:'))
    for(const layout of layouts) for(const run of [1,2]) {
      const same=t=>t.layout===layout && t.run===run && t.rate===rate
      const a=p.filter(same), counts=loops.filter(same)
      check(a.length===1 && counts.length===1 && counts[0].finish===1 && counts[0].turns>0,layout+' occurrences')
      const t=a[0]
      const cpus=k=>String(t[k]).split('+')
      const sender=cpus('client_mask'), server=cpus('server_mask')
      check(new Set([...sender,...server]).size===4 && (layout==='shared'?
        sender.length===4 && server.length===4 : sender.length+server.length===4),layout+' mask')
      const clients=lanes && layout!=='blocks'?2:4
      const workers=lanes && layouts.indexOf(layout)>=3?2:4
      const window=layout==='paired16'?16:layout==='paired8'?8:64/clients
      if (lanes) check(sender.length===2 && server.length===2,layout+' CPU split')
      check(t.workers===workers && t.senders===clients && t.clients===4096 && t.idle_ms===3000 && t.expired===4 &&
            t.engine==='match-aot-speed-wheel' && t.window===window && t.refill===1 && t.masks==='buffer' &&
            t.ordering===(layout.startsWith('paired')?'paired':'shuffle') && t.completions==='fifo' && t.read_probes===0,layout+' configuration')
      check(t.least>0 && t.least*4092<=t.updates && t.most*4092>=t.updates && t.seconds>=3.999 &&
            t.p99_us>0 && t.p999_us>=t.p99_us && t.cpu_us_update>0 && t.client_us_update>0 &&
            Math.abs(t.updates_s*t.seconds-t.updates)<.001,layout+' progress')
      for(const side of ['server','client']) {
        const cost=side==='client'?t.client_us_update:t.cpu_us_update
        check(Math.abs(t[side+'_cores']*t.seconds-cost*t.updates/1e6)<.001,layout+' CPU')
      }
      if(rate) check(t.pacing==='fixed' && t.updates===1200000 && t.verified_by_end>0 &&
            t.dispatch_by_end-t.verified_by_end<=clients*window && t.dispatch_by_end>=t.verified_by_end &&
            t.scheduled_p99_us>=Math.max(t.p99_us,t.dispatch_p99_us),layout+' arrivals')
      const wait=side=>{
        const group=threads.filter(t=>same(t) && t.side===side)
        const count=side==='client'?clients:workers
        check(group.length===count && new Set(group.map(t=>t.thread)).size===count &&
              group.every(t=>t.elapsed_ms>=1990 && t.on_cpu_ms>0 && t.run_queue_ms>=0),layout+' threads')
        return (100/count*group.reduce((sum,t)=>sum+t.run_queue_ms/t.elapsed_ms,0)).toFixed(1)+'%'
      }
      const r=tcp.filter(t=>same(t) && t.counter==='RetransSegs')
      check(r.length===1 && r[0].delta>=0,layout+' RetransSegs')
      row(run,...(lanes?[layout,clients+' × '+window,workers]:[sender.join(','),server.join(',')]),(rate?t.verified_by_end/4000:t.updates_s/1000).toFixed(2),
        t.client_cores.toFixed(2),t.server_cores.toFixed(2),wait('client'),wait('server'),t.cpu_us_update.toFixed(2),
        t.p99_us,rate?(t.dispatch_p99_us/1000).toFixed(3):'—',rate?(t.scheduled_p99_us/1000).toFixed(3):'—',r[0].delta)
    }
    out.push('')
  }
  return out.join('\n')
}
