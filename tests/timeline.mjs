// Linux after the matched build and RILL_PACE_TIMELINE client build.
// Three uneven lanes, one silent socket, partial refills and a final drain.
import assert from 'node:assert/strict'
import {execFileSync,spawnSync} from 'node:child_process'

const app='artifacts/timeline/bin/Rill.Benchmarks/release/Rill.Benchmarks.dll'
const fields=execFileSync('dotnet',[app,'pressure','header'],{encoding:'utf8'}).trim().split(',')
for(const [prime,mode] of [['0','fixed'],['1','fixed'],['1','pooled-batch']]){
  const {status,error,stdout,stderr}=spawnSync('dotnet',[app,'pressure','match-rill','1024','4','1','1',
    '2','3','17','7','buffer','20003',...(mode==='fixed'?[]:[mode])],{
    encoding:'utf8',timeout:60000,
    env:{...process.env,RILL_WS_PACED_WARMUP:prime,RILL_WS_ORDER:'shuffle',RILL_WS_READ_PROBES:'0',
      RILL_WS_IDLE_MS:'3000',RILL_WS_COMPLETIONS:'fifo',RILL_GC:'server'}
  })
  assert.ifError(error)
  assert.equal(status,0,stderr)
  const lines=stderr.trim().split('\n')
  assert.deepEqual(lines.filter(l=>l.startsWith('PRIMED,')),prime==='1'?['PRIMED,2500']:[])
  const row=stdout.trim().split(',')
  assert.equal(row.length,fields.length)
  const t=Object.fromEntries(fields.map((k,i)=>[k,row[i]]))
  assert.equal(t.pacing,mode)
  assert.equal(+t.updates,80012)
  assert.equal(+t.expired,1)
  assert.ok(+t.least>0 && +t.least*1023<=80012 && +t.most*1023>=80012)
  const series=lines.filter(l=>l.startsWith('PACE,')).map(l=>l.split(','))
  assert.equal(series.length,6)
  const total=Array(16).fill(0),done=Array(16).fill(0)
  for(let lane=0;lane<3;lane++){
    const find=kind=>series.find(a=>a[1]===kind && a[2]===String(lane))
    const x=find('sent'),y=find('verified')
    assert.ok(x && y && x.length===20 && y.length===20)
    assert.match(x[3],/^\d+$/)
    assert.equal(x[3],y[3])
    for(let i=0;i<16;i++){
      const u=+x[i+4],v=+y[i+4]
      assert.ok(Number.isSafeInteger(u) && Number.isSafeInteger(v))
      assert.ok(u>=v && v>=0 && u-v<=17)
      if(i) assert.ok(u>=+x[i+3] && v>=+y[i+3])
      total[i]+=u
      done[i]+=v
    }
  }
  assert.ok(total.every((n,i)=>n<=Math.ceil((i+1)*20003/4)))
  assert.equal(total.at(-1),+t.dispatch_by_end)
  assert.equal(done.at(-1),+t.verified_by_end)
  assert.ok(done.at(-1)>0)
  console.log('Reconciled all 16 '+mode+' cutoffs with warm-up flag '+prime)
}
