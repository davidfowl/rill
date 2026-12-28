// Numeric benchmark CSV with known, comma-free tags and optional counters.
// A blank field denotes an unavailable measurement, never a measured zero.
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {join} from 'node:path'

export const lines = (dir,file) => readFileSync(join(dir,file),'utf8').trim().split(/\r?\n/)
const tags = new Set(['profile','index','mode','engine','runtime','masks','ordering','completions','pacing',
  'side','layout','work','policy','process','domain','category','symbol'])
export function read(dir,file,textFields=[]) {
  const [header,...data]=lines(dir,file+'.csv')
  const names=header.split(',')
  assert.equal(new Set(names).size,names.length)
  return data.map((s,i)=>{
    const fields=s.split(',')
    assert.equal(fields.length,names.length,file+' row '+(i+1))
    const row={}
    for (const [j,k] of names.entries()) {
      const value=fields[j]
      if (tags.has(k) || textFields.includes(k)) row[k]=value
      else if (value!=='') {
        assert.ok(Number.isFinite(+value) && +value>=0,file+' '+k+' row '+(i+1))
        row[k]=+value
      }
    }
    return row
  })
}

export const sum=(a,k)=>a.reduce((v,t)=>v+t[k],0)
export const near=(a,b)=>assert.ok(Math.abs(a-b)<1e-6*Math.max(1,Math.abs(b)),a+' differs from '+b)
export function median(group,f) {
  const a=group.map(f).sort((x,y)=>x-y)
  assert.ok(a.length && a.every(Number.isFinite))
  return (a[(a.length-1)>>1]+a[a.length>>1])/2
}

export function table(out,...head) {
  const row=(...a)=>out.push('| '+a.join(' | ')+' |')
  row(...head)
  out.push('|---|'+'---:|'.repeat(head.length-1))
  return row
}
