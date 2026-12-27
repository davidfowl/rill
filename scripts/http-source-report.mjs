// Report ordinary writes from the original and page-offset buffers.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir = process.argv[2] ?? 'artifacts/source'
const files = {'network.csv':readFileSync(join(dir,'network.csv'),'utf8')}
writeFileSync(join(dir,'summary.md'),report(files))

function report(files) {
  const [head,...lines]=files['network.csv'].trim().split('\n')
  const keys=head.split(',')
  function check(ok,name) { if(!ok) throw Error('Invalid '+name) }
  const data=lines.map(line=>{
    const a=line.split(',')
    check(keys.length===a.length,'columns')
    return Object.fromEntries(keys.map((k,i)=>[k,a[i]===''?null:isFinite(+a[i])?+a[i]:a[i]]))
  })
  const out=['# HTTP source alignment','',
    'Medians over three trials on the same runner. Every response is an ordinary write of the same 84-byte header and 1 MiB body. Each process starts fresh with four worker and client pairs and eight active clients. The warm-up lasts two seconds and the measurement lasts four. Linux SCHED_BATCH applies to both processes.','',
    'Original uses the managed array loaded from the file. Controlled offsets use one pinned copy prepared before listening. Offset is measured in bytes from a 4 KiB page boundary to the start of the response, including its header. CPU is per complete response. Progress compares the slowest and fastest client.','',
    '| Placement | Offset | Gbit/s | Range | Over 80 | Server µs | User µs | Kernel µs | Client µs | p99 µs | Progress | Active RSS MiB |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
  check(data.length===36,'trial count')
  for(const placement of ['original',0,8,16,32,64,128,512,2048,4080,'tokio','cpp']) {
    const a=data.filter(t=>t.placement===placement)
    const native=placement==='tokio'||placement==='cpp'
    check(a.length===3 && a.every((t,i)=>t.run===i+1),'rounds')
    for(const t of a) {
      check(t.runtime===(native?'match-'+placement:'match-aot-speed-wheel') && t.layout==='paired' &&
        t.work==='http' && t.workers===4 && t.clients===8 && t.warm_s===2 && t.seconds>3.99,'configuration')
      check(native?t.offset===null:(t.offset>=0 && t.offset<4096 && Number.isInteger(t.offset) &&
        (placement==='original'||placement===t.offset)),'offset')
      check(t.operations>=t.slowest_client_ops*8 && t.slowest_client_ops>0 && t.operations<=t.fastest_client_ops*8 &&
        t.p999_us>=t.p99_us && t.p99_us>0 && t.rss_end_MiB>0,'progress')
      check(Math.abs(t.ops_s*t.seconds-t.operations)<.001 && Math.abs(t.body_gbps-t.ops_s*1048576*8e-9)<.001 &&
        Math.abs(t.cpu_us_op*t.operations/1e6-t.cpu_s)<.001 && t.cpu_s>=t.server_user_s &&
        t.server_user_s>0 && Math.abs(t.client_us_op*t.operations/1e6-t.client_cpu_s)<.001,'accounting')
    }
    function stat(f,places=2,span=false) {
      const v=a.map(t=>typeof f==='string'?t[f]:f(t)).sort((x,y)=>x-y)
      check(v.every(Number.isFinite),'missing metric')
      return span?v[0].toFixed(places)+'–'+v[2].toFixed(places):v[1].toFixed(places)
    }
    const name=placement==='original'?'Rill original':placement==='tokio'?'Tokio':placement==='cpp'?'C++ epoll':'Rill pinned'
    const offsets=native?'—':Array.from(new Set(a.map(t=>t.offset))).join(', ')
    out.push('| '+[name,offsets,stat('body_gbps'),stat('body_gbps',2,true),a.filter(t=>t.body_gbps>80).length+'/3',
      stat('cpu_us_op'),stat(t=>1e6*t.server_user_s/t.operations),stat(t=>1e6*(t.cpu_s-t.server_user_s)/t.operations),
      stat('client_us_op'),stat('p99_us',0),stat(t=>100*t.slowest_client_ops/t.fastest_client_ops,1)+'%',
      stat('rss_end_MiB')].join(' | ')+' |')
  }
  return out.join('\n')+'\n'
}
