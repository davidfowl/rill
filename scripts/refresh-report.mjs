import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/refresh-cost'
writeFileSync(join(dir,'summary.md'),report(readFileSync(join(dir,'refresh.csv'),'utf8')))

function report(data) {
  function check(value) { if (!value) throw Error('Bad relative timer comparison') }
  const [header,...lines]=data.trim().split('\n')
  const keys=header.split(',')
  check(lines.length===40)
  const rows=lines.map(line=>{
    const columns=line.split(',')
    check(columns.length===keys.length)
    const t=Object.fromEntries(keys.map((k,i)=>[k,i<2?columns[i]:Number(columns[i])]))
    check(t.sessions===4096 && t.rounds===1024 && t.delay_ticks===30000000 && t.allocated_B===0 &&
          t.elapsed_ticks>0 && t.frequency>0 && Math.abs(t.ns_per_reset-
          t.elapsed_ticks*1e9/t.frequency/(t.sessions*t.rounds))<1e-6)
    return t
  })
  const median=v=>{
    const s=v.slice().sort((a,b)=>a-b)
    return (s[4]+s[5])/2
  }
  const span=v=>Math.min(...v).toFixed(2)+'–'+Math.max(...v).toFixed(2)
  const out=['# Relative timer refresh cost','',
    'Ten pairs per mode, alternating order on one logical CPU. Each trial performs 4,194,304 ScheduleAfter calls including timestamp reads and idle deadline resets on 4,096 connection slots. Each timed loop must allocate zero managed bytes. A lower time is better.','',
    '| Mode | Before ns | Before range | After ns | After range | Median paired saving ns | Faster pairs |',
    '| --- | ---: | ---: | ---: | ---: | ---: | ---: |']
  for (const mode of ['jit','aot']) {
    const a=rows.filter(t=>t.mode===mode)
    check(a.length===20)
    const before=[],after=[]
    for (let i=0;i<20;i+=2) {
      const [b,c]=i%4===0?[a[i],a[i+1]]:[a[i+1],a[i]]
      check(b.run===1+i/2 && b.run===c.run && b.version==='before' && c.version==='after' && b.frequency===c.frequency)
      before.push(b.ns_per_reset)
      after.push(c.ns_per_reset)
    }
    const saving=before.map((v,i)=>v-after[i])
    out.push('| '+[mode==='jit'?'JIT':'Native AOT',median(before).toFixed(2),span(before),median(after).toFixed(2),
      span(after),median(saving).toFixed(2),saving.filter(t=>t>0).length+'/10'].join(' | ')+' |')
  }
  return out.join('\n')+'\n'
}
