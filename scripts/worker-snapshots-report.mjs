// Validate the diagnostic AOT run independently of the timer-callback probe.
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {join} from 'node:path'

const dir = process.argv[2] ?? 'artifacts/worker-allocations'
const read = name => readFileSync(join(dir,name),'utf8').trim().split('\n')
const manifest = read('manifest.txt')
assert.match(manifest[0],/^revision=[a-f0-9]{40} compiler=NativeAOT gc=server rounds=3 handshake=(nettle|openssl)$/)
assert.equal(manifest[1],'worker_snapshots=true')
let idle = 0, controls = 0, gc = 0, intervals = 0
function checkControl(bytes) {
  assert(Number.isInteger(bytes) && bytes>=4096,'Allocation control failed')
  controls++
}
const [header,...rows] = read('allocations.csv')
assert.equal(header,'protocol,run,work,workers,clients,rounds,operations,read_B,written_B,worker0_B,worker1_B,control0_B,control1_B')
const diagnostics = read('intervals.txt')
for (let run=1; run<=3; run++) {
  const [columns,...empty] = read('idle-'+run+'.csv')
  assert.equal(columns,'run,worker,snapshots,nonzero,bytes,control_B')
  assert.equal(empty.length,48)
  empty.forEach((line,i)=>{
    const record = line.split(',').map(Number)
    checkControl(record.pop())
    assert.deepEqual(record,[1+(i>>1),i%2,128,0,0])
    idle+=record[2]
  })
  const protocols = ['workloads','sample-workloads']
  if (run===2) protocols.reverse()
  for (const protocol of protocols) {
    assert.equal(diagnostics.shift(),`run=${run} protocol=${protocol}`)
    for (const [work,clients,rounds,operations,input,output] of [
      ['http',8,128,1024,41984,1073827840],
      ['redis',24,4096,1572864,34603008,111673344],
      ['ws',4096,128,524288,11534336,9437184]
    ]) {
      const row = rows.shift().split(',')
      checkControl(+row.pop())
      checkControl(+row.pop())
      assert.deepEqual(row,[protocol,run,work,2,clients,rounds,operations,input,output,0,0].map(String))
      assert(diagnostics.shift().startsWith('Allocation diagnostics for '+work+' on .NET '))
      assert.equal(diagnostics.shift(),'interval,rounds,worker0_B,worker1_B,gen0,gen1,gen2')
      for (let i=-1; i<=8; i++) {
        const [index,n,a,b,...collections] = diagnostics.shift().split(',')
        assert.deepEqual([index,n,a,b],[i<0?'original':String(i),String(i<0?rounds:i===0?0:rounds/8),'0','0'])
        assert.equal(collections.length,3)
        assert(collections.every(v=>/^\d+$/.test(v)))
        gc+=collections.reduce((acc,v)=>acc+Number(v),0)
        intervals++
      }
    }
  }
}
assert.equal(diagnostics.length+rows.length,0)
console.log(`Verified zero managed worker bytes over ${idle} idle and ${intervals} two-worker intervals. ${controls} positive controls. ${gc} GC count increments.`)
