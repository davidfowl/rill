import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/write-range'
const read=name=>readFileSync(join(dir,name),'utf8')
writeFileSync(join(dir,'summary.md'),reportWrite({'manifest.txt':read('manifest.txt'),'write.csv':read('write.csv')}))

function reportWrite(files) {
  const check=(ok,reason)=>{if(!ok) throw Error('Invalid output range experiment, '+reason)}
  check(/^revision=[0-9a-f]{40} cpu=\d+ trials=10 warm=32 tiering=off$/m.test(files['manifest.txt']), 'configuration')
  const [header,...lines]=files['write.csv'].trim().split('\n')
  check(header==='mode,path,trial,frequency,sessions,rounds,length,elapsed_ticks,ns_per_write,allocated_B,checksum','columns')
  check(lines.length===80,'trial count')
  const output=['# Borrowing an array range','',
    'Medians of ten paired trials in nanoseconds per write. Both paths use the same executable for each compilation mode. The first path alternates each trial. Each trial performs 32 warm-up passes and 1,024 measured passes across 4,096 slots on one logical CPU. JIT tiering is off.','',
    'Each submission validates a range, queues it, reads the first and last bytes of the pending span and marks it fully sent. Every measured loop must allocate zero managed bytes and match the expected checksum. There is no socket I/O here.','',
    '| Mode | Bytes | Memory slice ns | Array range ns | Median paired saving ns | Faster pairs |',
    '|---|---:|---:|---:|---:|---:|']
  const groups=new Map()
  let at=0
  for(const mode of ['jit','aot']) for(let trial=1;trial<=10;trial++) for(const size of [18,1136]) {
    const times={}
    for(const path of trial%2===1?['memory','array']:['array','memory']) {
      const fields=lines[at++].split(',')
      check(fields.length===11 && fields[0]===mode && fields[1]===path,'order')
      const [run,hz,n,passes,length,ticks,ns,bytes,sum]=fields.slice(2).map(Number)
      check(run===trial && hz>0 && ticks>0 && n===4096 && passes===1024 && length===size,'workload')
      check(sum===n*passes*(255+length) && bytes===0 &&
        Math.abs(ns-ticks*1e9/hz/(n*passes))<1e-6,'checksum, allocation or clock')
      times[path]=ns
    }
    const key=mode+'-'+size
    if(!groups.has(key)) groups.set(key,[])
    groups.get(key).push(times)
  }
  function median(values) {
    const xs=values.slice().sort((x,y)=>x-y)
    return ((xs[4]+xs[5])/2).toFixed(2)
  }
  for(const [key,a] of groups){
    const [mode,size]=key.split('-')
    const delta=a.map(t=>t.memory-t.array)
    output.push('| '+[mode==='jit'?'JIT':'Native AOT',size,median(a.map(t=>t.memory)),median(a.map(t=>t.array)),
      median(delta),delta.filter(x=>x>0).length+'/10'].join(' | ')+' |')
  }
  return output.join('\n')+'\n'
}
