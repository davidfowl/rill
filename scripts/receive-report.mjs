// node scripts/receive-report.mjs <results-directory>
import {readFileSync, writeFileSync} from 'node:fs'
import {join} from 'node:path'
import {checkLanes, natural, target} from './reply-checks.mjs'
import {lines,median,read,sum,table} from './trial-tables.mjs'
import {reportControl} from './blind-baseline-report.mjs'

const dir = process.argv[2] ?? 'artifacts/receive'
const files = {}
for (const file of ['manifest.txt','network.csv','pressure.csv','resident.csv','lifetime.csv']) {
  files[file] = readFileSync(join(dir,file),'utf8')
}
writeFileSync(join(dir,'summary.md'),report(files))

function report(files) {
  const manifest = files['manifest.txt']
  const isolated = manifest.includes('layout=isolated')
  const shared = isolated || manifest.includes('layout=shared')
  const workers = isolated ? 2 : 4
  if (isolated) {
    const cpus = manifest.match(/\bcpus=([\d,]+)/)?.[1].split(',')
    check(cpus?.length===4 && new Set(cpus).size===4 &&
      manifest.includes('client='+cpus.slice(0,2)+' server='+cpus.slice(2)+' workers=2'), 'isolated masks')
  }
  const rounds = Number(files['manifest.txt'].match(/rounds=(\d+)/)[1])
  const warm = Number(files['manifest.txt'].match(/warm=(\d+)/)[1])
  const optimized = files['manifest.txt'].includes('build=optimized')
  const refresh = manifest.includes('study=refresh')
  const turn = manifest.includes('study=turn')
  const write = manifest.includes('study=write')
  const dequeue = manifest.includes('study=dequeue')
  const readwait = manifest.includes('study=readwait')
  const waitbatch = manifest.includes('study=waitbatch')
  const context = manifest.includes('study=context')
  const calls = manifest.includes('study=socketcalls')
  const scratch = manifest.includes('study=scratch ')
  const overlap = manifest.includes('study=isolated-overlap ')
  const prefix = manifest.includes('study=prefix ')
  const shared315 = manifest.includes('study=shared315 ')
  const constants = manifest.includes('study=constants ')
  const input = manifest.includes('study=input ')
  const reserve = prefix || constants || shared315 || input
  const pooled = calls || context || scratch || overlap || reserve || manifest.includes('study=isolated315')
  const offer = pooled ? 315000 : 300000
  const paired = refresh || turn || write || dequeue || readwait || waitbatch || context || calls || scratch || prefix || constants || input
  const currentOrArchived = manifest.includes('version=working') || ((paired || shared315) && manifest.includes('version=archived'))
  check(!optimized || (shared || paired) && currentOrArchived, 'optimized configuration')
  if (paired) check(optimized && !shared && rounds===(calls?5:4) && warm===2, 'paired comparison')
  if (overlap) check(optimized && isolated && rounds===3 && warm===4 &&
    manifest.includes('seconds=4 policy=SCHED_OTHER'), 'overlap comparison')
  if (scratch) check(manifest.includes('seconds=4 policy=SCHED_BATCH') &&
    manifest.startsWith('baseline=178e12b8ef8758a33ced38c0eb619f138e5354bc candidate=bfff8846036f5526ff39a40273ec5fae7e1a66d9 '),
    'event storage comparison')
  const profiles = calls ? ['binder','direct','bridge','cpp','tokio'] :
    shared ? ['candidate','tokio','cpp','libuv','netty','kestrel'] : ['baseline','candidate','tokio','cpp']
  const names = {baseline:'Rill before', candidate:currentOrArchived?'Rill':'Rill scratch', tokio:'Tokio', cpp:'C++ epoll',
                 binder:'Rill', direct:'Direct', bridge:'Bridge',
                 libuv:'libuv', netty:'Netty', kestrel:'Kestrel'}
  if (input) Object.assign(names,{baseline:'Rill',candidate:'Candidate'})
  function check(value,context) { if (!value) throw Error('Bad or missing '+context) }
  function csv(file) {
    const [header,...lines] = files[file+'.csv'].trim().split('\n')
    const fields = header.split(',')
    return lines.map(line=>{
      const row = line.split(',')
      check(row.length===fields.length, file+' columns')
      return Object.fromEntries(fields.map((f,i)=>[f,row[i]==='' ? null : isFinite(+row[i]) ? +row[i] : row[i]]))
    })
  }
  const pressure = csv('pressure'), network = csv('network'), idle = csv('resident'), loops = csv('lifetime')
  const n = profiles.length*rounds
  check(rounds>0 && network.length===2*n && pressure.length===2*n && idle.length===3*n, 'rotation')
  const loaded = reserve ? read(dir,'loaded') : []
  const tcp = reserve ? read(dir,'tcp') : []
  if (reserve) {
    if (prefix || constants) {
      const linked = '1e6267720d03abde138b8839920233f3ded2fb91'
      const front = '167411f3e79ccc1e4cdabe7ada330017ff521561'
      const bounds = '74c3c24d90f74daad2fb6fa864ad81e59a46dae9'
      check(manifest.startsWith('baseline='+(prefix?linked:front)+' candidate='+(prefix?front:bounds)+' '), 'source pair')
    }
    const cpus = manifest.match(/\bcpus=([\d,]+)/)?.[1]
    check(cpus?.split(',').length===4 && new Set(cpus.split(',')).size===4 &&
      manifest.includes('client='+cpus+' server='+cpus+' workers=4') &&
      manifest.includes('sessions=4096 rate=315000 window=16 refill=16 slack_ns=1 added_ns=1000 tcp_info=1') &&
      manifest.includes('seconds=4 policy=SCHED_'+(shared?'OTHER':'BATCH')) &&
      (shared ? optimized && warm===4 && rounds===3 : paired), 'sender configuration')
    const lanes = read(dir,'lanes')
    check(loaded.length===n && lanes.length===2*n*workers && tcp.length===3*n, 'sender rotation')
    for (const t of [...pressure,...loaded]) {
      const mode = t.rate===0?'saturated':loaded.includes(t)?'loaded':'fixed'
      const matches = r=>r.profile===t.profile && r.run===t.run && r.mode===mode
      if (t.rate) {
        t.mode = (shared?'shared-':'paired-')+mode
        checkLanes(t,lanes.filter(matches))
      }
      const wire = tcp.filter(matches), w = wire[0]
      check(wire.length===1 && w.sockets===4092 && w.updates===t.updates &&
        w.sent_B===22*t.updates+w.resent_B && w.received_B===18*t.updates &&
        w.segments_out>=w.requests && w.segments_in>=w.replies &&
        w.requests>=t.updates && w.replies>=t.updates &&
        [w.resent_B,w.retransmits,w.window_us,w.buffer_us].every(natural), 'TCP counters')
    }
  }
  if (scratch || overlap || reserve) {
    const order = shared ? [0,1,5,2,4,3] : [0,1,3,2]
    const expected = {network:[],pressure:[],idle:[],loaded:[],tcp:[]}
    const modes = ['saturated','fixed','http',...(reserve?['loaded']:[]),'redis','idle']
    for (let r=0;r<rounds;r++) for (let w=0;w<modes.length;w++) {
      const mode=modes[(r+w)%modes.length]
      for (const pos of order) {
        const id=profiles[(r*(shared?2:1)+pos)%profiles.length]+'/'
        if (mode==='idle') for (const count of [1,1024,4096]) expected.idle.push(id+count)
        else if (mode==='http'||mode==='redis') expected.network.push(id+mode)
        else {
          expected.tcp.push(id+mode)
          if (mode==='loaded') expected.loaded.push(id+offer)
          else expected.pressure.push(id+(mode==='fixed'?offer:0))
        }
      }
    }
    for (const [kind,rows,field] of [['pressure',pressure,'rate'],['network',network,'work'],
      ['idle',idle,'connections'],['loaded',loaded,'rate'],['tcp',tcp,'mode']])
      check(rows.every((t,i)=>expected[kind][i]===t.profile+'/'+t[field]),kind+' trial order')
  }
  check(loops.length===(optimized?0:shared?1:2)*rounds*5, 'loop counts')
  function group(rows,id,filter) {
    const a = rows.filter(t=>t.profile===id && filter(t))
    const engine = ['baseline','candidate','binder','direct','bridge'].includes(id) ? 'match-aot-speed-wheel' : 'match-'+id
    check(a.length===rounds && a.every((t,i)=>t.run===i+1),id+' round')
    for (const t of a) {
      if (rows===loops) {
        check(t.finish===1 && t.turns>0 && t.polls>0 && t.events>=t.repeats,id+' counters')
        continue
      }
      check(t.workers===workers && (t.engine??t.runtime)===engine,id+' configuration')
      if (rows===idle) {
        check(t.idle_ms===300000 && t.rss_KiB>=t.pss_KiB && t.pss_KiB>0 &&
              t.rss_KiB>=t.private_KiB && t.private_KiB>0, id+' idle')
        continue
      }
      const ws = rows===pressure || rows===loaded, ops = ws ? t.updates : t.operations
      const server = ws ? t.cpu_us_update : t.cpu_us_op
      const client = ws ? t.client_us_update : t.client_us_op
      const rate = ws ? t.updates_s : t.ops_s
      const near = (x,y)=>Math.abs(x-y)<.001
      check(t.seconds>=3.999 && t.cpu_s>0 && t.cpu_s>=t.server_user_s && t.server_user_s>0 &&
            t.client_user_s>0 && t.client_cores>0 && t.p99_us>0 && t.p999_us>=t.p99_us, id+' CPU or latency')
      check(near(rate*t.seconds,ops) && near(server*ops/1e6,t.cpu_s) &&
            near(client*ops/1e6,t.client_cores*t.seconds), id+' accounting')
      if (ws) {
        check(t.clients===4096 && t.senders===workers && t.expired===4 && t.idle_ms===3000 &&
              t.least>0 && ops>=4092*t.least && ops<=4092*t.most && t.rss_after_MiB>0, id+' sessions')
        check(t.ordering===(shared?'shuffle':'paired') && t.window===(overlap&&t.rate?24:16) && t.refill===(pooled&&t.rate?16:1) &&
              t.masks==='buffer' && t.completions==='fifo' && t.read_probes===0, id+' generator')
        if (t.rate===0) check(t.pacing==='unpaced',id+' saturation')
        else check(t.rate===offer && t.pacing===((calls||scratch||overlap||reserve)?'pooled-sleep':pooled?'pooled-batch':'fixed') && t.updates===4*offer &&
              t.verified_by_end>0 && t.dispatch_by_end<=ops && t.verified_by_end<=t.dispatch_by_end &&
              t.dispatch_by_end-t.verified_by_end<=workers*t.window && t.scheduled_p99_us>=Math.max(t.p99_us,t.dispatch_p99_us) &&
              t.scheduled_miss_500us>=t.dispatch_miss_500us && t.scheduled_miss_500us<=ops, id+' fixed arrivals')
      } else {
        const http = t.work==='http'
        check(t.layout===(shared?'shared':'paired') && t.warm_s===warm && t.clients===(http?8:24) &&
              t.slowest_client_ops>0 && t.slowest_client_ops*t.clients<=ops && t.fastest_client_ops*t.clients>=ops &&
              ops%(http?1:16)===0 && near(t.body_gbps,rate*(http?1048576:64)*8e-9) && t.rss_end_MiB>0,id+' network')
      }
    }
    return a
  }
  const out = ['# '+(isolated?'Separate client and server CPU masks':shared?'Shared CPU mask':'Paired workers and senders'),'',
    'Each cell is the median over '+rounds+' trials on a single Linux runner. Ranges span every trial. '+
    'Each trial has '+warm+' seconds of warm-up and four measured seconds. '+
    (isolated?'Client and server each have two separate logical CPUs under SCHED_OTHER. The two WebSocket senders are pinned individually. The server uses two workers with native scheduling.':
     shared?'The client and each server share four logical CPUs under SCHED_OTHER. Workers use their native scheduling.':
      calls?'Four workers each share a logical CPU with their assigned client threads under SCHED_BATCH. WebSockets use one sender per worker.':
      'Four client and server pairs share four logical CPUs under SCHED_BATCH. Each pair is pinned to one CPU.'),
    '', 'Each server uses the same compiled application protocol. Rill uses speed-optimized Native AOT, Server GC, worker reply reuse, a timing wheel and readiness batching.'+
        (optimized?' Rill runs without diagnostic lifetime counters.':' Shutdown counters are enabled on Rill.'),'']
  if (input) inputReport(out,manifest)
  if (write) out.push('Both builds use the same runtime source. Rill before submits a ReadOnlyMemory slice. The candidate passes the array, offset and length directly.','')
  if (dequeue) out.push('Rill before looks up the connection to dequeue it, then looks it up again to run the turn. The candidate reuses one lookup for both operations when stealing is disabled. Both use the same intrusive FIFO.','')
  if (readwait) out.push('The candidate skips publication when an owner has an unchanged read watch and no outstanding timer hint. Both builds use the same single lookup to dequeue a connection.','')
  if (waitbatch) out.push('Only the initialization of the Linux epoll event buffer changes. The candidate decodes the records written by the kernel without first clearing the full buffer.','')
  if (context) out.push('The candidate requests inline consumption, output range checks and common deadline conversions. Only IProtocol.cs differs between Rill builds. The scheduled test uses pooled groups of 16 with a paced primer. The saturation test refills one slot at a time.','')
  if (isolated && pooled) out.push('The 315K/s test uses pooled groups of 16 after a paced primer. At saturation each reply opens one slot.','')
  if (overlap) out.push('After the initial 24 slots, refill 16 while eight positions remain outstanding. The senders sleep until the last arrival in each refill is due, with 1 ns timer slack. Each request keeps its own deadline.','')
  if (scratch) out.push('Rill before reserves native events on the stack per wait. The candidate keeps one native buffer on the stack per event loop. At 315K/s each sender sleeps until its group of 16 is due, with 1 ns timer slack. Each reply frees one slot at saturation.','')
  if (constants) out.push('Both Rill builds keep the ready prefix. The baseline sizes its stack buffers at runtime. The candidate reserves constant capacities and slices the tags to the configured poll limit.','')
  if (prefix) out.push('Rill before links all ready slots. The candidate keeps the front of an otherwise empty FIFO directly in the poll buffer. Only Scheduler.cs differs between the two servers.','')
  if (reserve) out.push('Each of four senders verifies a whole FIFO of 16 positions before sending again at 315K/s. Each sender sleeps until the last arrival in its group is due with 1 ns timer slack. Saturation refills one position at a time.','')
  if (calls) out.push('Rill uses normal P/Invoke binding. Direct links recv and send to libc. Bridge links two native wrappers that capture errno on failure. At 315K/s senders reserve groups of 16, sleep until due and verify the entire group before refilling. At saturation each reply frees one slot.','')
  if (turn) out.push('Rill before uses the previous scheduler in the same source tree. Both versions enable FinishReadyBatch. The candidate keeps a new batch in the poll buffer when the run queue is empty.','')
  if (refresh) out.push('Rill before uses the previous relative deadline conversion in the same source tree. The HTTP and Redis runs provide controls without per-request idle resets.','')
  const row = (...cells)=>out.push('| '+cells.join(' | ')+' |')
  function stat(a,key,places=2,span=false) {
    const values=a.map(t=>typeof key==='function'?key(t):t[key]).sort((x,y)=>x-y)
    check(values.length && values.every(Number.isFinite),String(key))
    if (span) return values[0].toFixed(places)+'–'+values.at(-1).toFixed(places)
    return ((values[Math.floor((values.length-1)/2)]+values[Math.floor(values.length/2)])/2).toFixed(places)
  }
  for (const work of ['saturated','http','redis']) {
    const ws=work==='saturated', http=work==='http', digits=work==='redis'?3:2
    const label=ws?'Verified k/s':http?'Gbit/s':'M GET/s'
    const rate=t=>ws?t.updates_s/1000:http?t.body_gbps:t.ops_s/1e6
    const passes=t=>ws?rate(t)>300 && t.cpu_us_update<4.5 && t.p99_us<500:rate(t)>(http?80:4)
    out.push('## '+(ws?'Stateful WebSocket saturation':http?'HTTP, 1 MiB bodies':'Redis, pipelines of 16 GETs'),'')
    row('Server',label,'Range','Passes','Server µs','User µs','Kernel µs','Client µs','p99 µs','p99.9 µs','Progress','Active RSS MiB','Guest steal %')
    row('---',...Array(12).fill('---:'))
    for (const id of profiles) {
      const a=group(ws?pressure:network,id,t=>ws?t.rate===0:t.work===work)
      const cost=fn=>stat(a,t=>1e6*fn(t)/(ws?t.updates:t.operations),digits)
      row(names[id],stat(a,rate),stat(a,rate,2,true),a.filter(passes).length+'/'+rounds,
        cost(t=>t.cpu_s),cost(t=>t.server_user_s),cost(t=>t.cpu_s-t.server_user_s),
        stat(a,ws?'client_us_update':'client_us_op',digits),stat(a,'p99_us',0),stat(a,'p999_us',0),
        stat(a,t=>100*(ws?t.least/t.most:t.slowest_client_ops/t.fastest_client_ops),1)+'%',
        stat(a,ws?'rss_after_MiB':'rss_end_MiB'),a.every(t=>t.vm_steal_pct!=null)?stat(a,'vm_steal_pct'):'—')
    }
    out.push('',ws?'Passes require over 300K verified updates/s, under 4.5 µs server CPU/update and under 500 µs p99 from dispatch to verification in the same run. Four silent sessions expire out of 4,096.':
      http?'Passes require over 80 Gbit/s of verified body bytes with ordinary writes.':'Passes require over 4M verified GETs/s. CPU is per GET. Latency covers the whole pipeline.',
      '','Progress is the ratio of the slowest to fastest active client or session. Active RSS is sampled after the timed replies.','')
  }
  out.push('## '+offer/1000+'K scheduled WebSocket updates/s','',
    'Throughput counts replies verified before the four-second deadline. CPU and latency include all '+4*offer/1e6+' million arrivals, including catch-up after that deadline. The last two percentages count arrivals at least 500 µs late.','')
  row('Server','Verified in 4 s, k/s','Server µs','Client µs','Send p99 µs','Dispatch delay p99 ms','Scheduled p99 ms','Scheduled range ms','Late at dispatch','Late at verification')
  row('---',...Array(9).fill('---:'))
  for (const id of profiles) {
    const a=group(pressure,id,t=>t.rate===offer)
    row(names[id],stat(a,t=>t.verified_by_end/4000),stat(a,'cpu_us_update'),stat(a,'client_us_update'),
        stat(a,'p99_us',0),stat(a,t=>t.dispatch_p99_us/1000,3),stat(a,t=>t.scheduled_p99_us/1000,3),
        stat(a,t=>t.scheduled_p99_us/1000,3,true),stat(a,t=>100*t.dispatch_miss_500us/t.updates)+'%',
        stat(a,t=>100*t.scheduled_miss_500us/t.updates)+'%')
  }
  if ((isolated && pooled) || calls || scratch || reserve) {
    out.push('','## Scheduled WebSocket CPU by process','',
      'CPU times are µs per update through drain. System time is total process CPU less user time. Each column is a separate median. A pass requires over 300K verified/s by cutoff, under 4.5 µs server CPU and under 500 µs scheduled p99 in the same trial.','')
    row('Server','Server cores','Server user','Server system','Client cores','Client user','Client system','Passes')
    row('---',...Array(7).fill('---:'))
    for (const id of profiles) {
      const a=group(pressure,id,t=>t.rate===offer)
      const cost=seconds=>stat(a,t=>seconds(t)*1e6/t.updates)
      const passes=a.filter(target)
      check(a.every(t=>t.server_cores>0 && Math.abs(t.server_cores*t.seconds-t.cpu_s)<.001 &&
        t.client_cores*t.seconds>=t.client_user_s),id+' scheduled CPU')
      row(names[id],stat(a,'server_cores'),cost(t=>t.server_user_s),cost(t=>t.cpu_s-t.server_user_s),
        stat(a,'client_cores'),cost(t=>t.client_user_s),cost(t=>t.client_cores*t.seconds-t.client_user_s),
        passes.length+'/'+rounds)
    }
  }
  if (reserve) {
    out.push('','## Sender load at the same scheduled rate','',
      'The loaded run adds at least 1 µs of measured sender thread CPU per update before dispatch. Busy is the busiest sender’s CPU time divided by elapsed wall time. Both modes use the scheduled pass criteria above.','')
    row('Server','Sender','Verified k/s','Server µs','Client µs','Added µs','Busy','Dispatch p99 ms','Scheduled p99 ms','Passes')
    row('---','---',...Array(8).fill('---:'))
    for (const id of profiles) for (const rows of [pressure,loaded]) {
      const a=group(rows,id,t=>t.rate===offer)
      row(names[id],rows===pressure?'ordinary':'loaded',stat(a,t=>t.verified_by_end/4000),
        stat(a,'cpu_us_update'),stat(a,'client_us_update'),stat(a,'work'),stat(a,t=>100*t.busy,1)+'%',
        stat(a,t=>t.dispatch_p99_us/1000,3),stat(a,t=>t.scheduled_p99_us/1000,3),a.filter(target).length+'/'+rounds)
    }
    if (input) {
      out.push('','## When did replies cross 500 µs?','',
        'Counts pool all four trials through drain. The first category was already late before encoding. '+
        'The second crossed the threshold between dispatch and verification. Earlier requests can delay later dispatch.','')
      const misses=table(out,'Server','Sender','Late before dispatch','Late after dispatch','Total late','Share already late')
      for (const id of profiles) for (const rows of [pressure,loaded]) {
        const a=group(rows,id,t=>t.rate===offer)
        const early=sum(a,'dispatch_miss_500us'), all=sum(a,'scheduled_miss_500us')
        misses(names[id],rows===pressure?'ordinary':'loaded',early,all-early,all,all?(100*early/all).toFixed(2)+'%':'—')
      }
    }
    out.push('','## TCP counters','',
      'Client TCP_INFO deltas across 4,092 active streams per trial, including drain. Each verified update accounts for 22 request bytes and 18 reply bytes. Extra segments are total segments less data segments.','')
    row('Server','Mode','Request data/update','Reply data/update','Extra out/1K','Extra in/1K','Retransmits')
    row('---','---',...Array(5).fill('---:'))
    for (const id of profiles) for (const mode of ['saturated','fixed','loaded']) {
      const a=tcp.filter(t=>t.profile===id && t.mode===mode)
      row(names[id],mode,stat(a,t=>t.requests/t.updates,4),stat(a,t=>t.replies/t.updates,4),
        stat(a,t=>1000*(t.segments_out-t.requests)/t.updates),
        stat(a,t=>1000*(t.segments_in-t.replies)/t.updates),stat(a,'retransmits',1))
    }
  }
  out.push('','## Idle WebSockets','',
    'Linux smaps in MiB after an upgrade and verified update per socket, with a five-minute deadline and 500 ms to settle. Each connection must answer another update before shutdown. The threshold uses total RSS at 4,096 connections.','')
  row('Server','RSS at 1','RSS at 1,024','RSS at 4,096','Range at 4,096','Under 7 MiB','PSS at 4,096','Private at 4,096')
  row('---',...Array(7).fill('---:'))
  for (const id of profiles) {
    const groups=[1,1024,4096].map(n=>group(idle,id,t=>t.connections===n))
    const end=groups[2], rss=t=>t.rss_KiB/1024
    row(names[id],...groups.map(g=>stat(g,rss)),stat(end,rss,2,true),
        end.filter(t=>rss(t)<7).length+'/'+rounds,stat(end,t=>t.pss_KiB/1024),stat(end,t=>t.private_KiB/1024))
  }
  if (scratch || overlap || reserve) {
    // These samples use the JIT and eight connections, separately from
    // the timed AOT runs. Retain nonzero measurements and every follow-up.
    const lines=file=>readFileSync(join(dir,file),'utf8').trim().split(/\r?\n/)
    const totals=lines('allocations.csv'), intervals=lines('intervals.txt')
    const counters=(s,n)=>{
      const fields=s.split(',')
      check(fields.length===n && fields.every(x=>/^\d+$/.test(x)),'allocation counters')
      return fields.map(Number)
    }
    out.push('','## Separate .NET 11 JIT allocation checks','',
      'Two workers, eight clients and the C# samples. The follow-ups include an empty interval and eight shorter runs. Each control deliberately allocates on one worker. GC counts cover all ten intervals.','')
    row('Protocol','Operations','Worker 0 B','Worker 1 B','Follow-up B','GC 0/1/2','Control 0 B','Control 1 B')
    row('---',...Array(7).fill('---:'))
    for (const [work,count,ops,input,output] of [
      ['http',128,1024,41984,1073827840],['redis',4096,524288,11534336,37224448],['ws',8192,65536,1441792,1179648]
    ]) {
      const entry=totals.shift(), prefix=[1,work,2,8,count,ops,input,output,''].join(',')
      check(entry?.startsWith(prefix),work+' allocation volume')
      const [a,b,c,d]=counters(entry.slice(prefix.length),4)
      check(c>=4096 && d>=4096 && intervals.shift()?.startsWith('Allocation diagnostics for '+work+' on .NET 11.') &&
        intervals.shift()==='interval,rounds,worker0_B,worker1_B,gen0,gen1,gen2',work+' allocation controls')
      const gc=[0,0,0]
      let extra=0
      for(let i=-1;i<=8;i++) {
        const [index,...rest]=intervals.shift().split(',')
        const [rounds,x,y,...collections]=counters(rest.join(','),6)
        check(index===(i<0?'original':String(i)) && rounds===(i<0?count:i===0?0:count/8),work+' interval')
        if(i<0) check(a===x && b===y,work+' original')
        else extra+=x+y
        collections.forEach((v,j)=>gc[j]+=v)
      }
      row(work,ops,a,b,extra,gc.join('/'),c,d)
    }
    check(!totals.length && !intervals.length,'allocation trial count')
  }
  if (optimized) return out.join('\n')+'\n'
  out.push('','## Rill readiness counters','',
    'Includes admission, warm-up, final protocol checks and shutdown. These counters cover a longer period than the CPU and latency samples.','')
  row('Workload','Server','Polls per 1,000 turns','Repeated events','Turns')
  row('---','---','---:','---:','---:')
  for (const mode of ['saturated','fixed','http','redis','idle']) for (const id of profiles.filter(x=>x==='candidate'||x==='baseline')) {
    const a=group(loops,id,t=>t.mode===mode)
    row(mode,names[id],stat(a,t=>1000*t.polls/t.turns),stat(a,'repeats',0),stat(a,'turns',0))
  }
  return out.join('\n')+'\n'
}

function inputReport(out,manifest) {
  const blind=join(dir,'blind'), control=reportControl(blind)
  const [,base,candidate,revision,cpus]=manifest.match(/^baseline=([a-f0-9]{40}) candidate=([a-f0-9]{40}) version=\w+ harness=([a-f0-9]{40}) cpus=([\d,]+)/)
  const [source,placement]=lines(blind,'manifest.txt')
  if (base!=='e618d6ada442d0d9b96fdb35ac29cda884dc7f81' || candidate!=='6672f9047d70911e0e800fbace5f37bd01b34546' ||
      !source.startsWith('source='+base+' harness='+revision+' ') ||
      placement!=='study=paired315 cpus='+cpus+' policy=SCHED_BATCH warm=2 seconds=4 slack_ns=1 completions=fifo')
    throw Error('Input calibration source or placement')
  for (const line of lines(blind,'binaries.sha256')) {
    if (!manifest.split('\n').includes(line.replace('  artifacts/peers/aot-speed/', '  baseline/artifacts/peers/aot-speed/')))
      throw Error('Input baseline binary changed '+line)
  }
  out.push('Rill is the retained implementation. Candidate inlines receive span preparation and keeps pool rental and compaction out of line.','',
    '## Same-binary calibration','',
    control.pairs+'/8 [blinded pairs](blind/summary.md) met all budgets. '+control.sustained+'/16 trials verified at least 99% by cutoff. '+
    (control.qualified?'The calibration passed.':'The calibration failed. Treat TCP results as descriptive.'),'',
    '## Isolated input replay','',
    'Median ns per visit to one of 4,096 slots. Each pair alternates order. All measured loops used zero managed bytes. '+
    'The [call sites](input-code.txt) come from the Native AOT replay and the matched TCP server.','')
  const rows=read(dir,'input'), modes=['Whole','Split','Compact']
  const code=lines(dir,'input-code.txt')
  if (rows.length!==120 || code.filter(s=>/^Rill_.* (\d+) bytes$/.test(s)).length!==4) throw Error('Input observations')
  const row=table(out,'Compiler','Read pattern','Before','Candidate','Lower pairs')
  for (const runtime of ['jit','aot']) {
    const data=modes.map(()=>[])
    for (let run=1;run<=10;run++) {
      const first=run%2?'baseline':'candidate'
      const pair=[first,first==='baseline'?'candidate':'baseline']
      for (const profile of pair) for (const [i,mode] of modes.entries()) {
        const t=rows.shift()
        if (t.runtime!==runtime || t.run!==run || t.profile!==profile || t.mode!==mode ||
          t.turns!==1048576 || t.ns<=0 || t.checksum!==267386880 || t.allocated_B!==0)
          throw Error('Input replay order, checksum or allocation')
        data[i].push(t)
      }
    }
    for (const [i,mode] of modes.entries()) {
      const sample=p=>data[i].filter(t=>t.profile===p)
      const a=sample('baseline'), b=sample('candidate')
      const cost=g=>median(g,t=>t.ns/t.turns).toFixed(2)
      row(runtime==='jit'?'JIT':'Native AOT',mode,cost(a),cost(b),b.filter((t,j)=>t.ns<a[j].ns).length+'/10')
    }
  }
  out.push('')
}
