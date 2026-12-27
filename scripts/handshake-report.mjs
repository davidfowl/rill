// Compare alternating providers on the same host.
import {readFileSync,writeFileSync} from 'node:fs'
import {join} from 'node:path'

const dir=process.argv[2] ?? 'artifacts/handshake'
writeFileSync(join(dir,'summary.md'),report(readFileSync(join(dir,'idle.csv'),'utf8')))

function report(data) {
  const [header,...lines] = data.trim().split('\n')
  function check(value,label) { if (!value) throw Error('Invalid idle sweep for '+label) }
  const fields=header.split(',')
  const rows=lines.map(line=>{
    const values=line.split(',')
    check(values.length===fields.length, 'column count')
    return Object.fromEntries(fields.map((f,i)=>[f,i<2?values[i]:Number(values[i])]))
  })
  const servers={'aot-speed-wheel':'Rill',tokio:'Tokio',cpp:'C++ epoll',libuv:'libuv',netty:'Netty',kestrel:'Kestrel'}
  const providers=['openssl','nettle']
  const rounds=[1,2,3,4], targets=[1,1024,4096]
  check(rows.length===rounds.length*Object.keys(servers).length*providers.length*targets.length, 'trial count')
  const out=['# WebSocket upgrade and idle memory','',
    'All six servers use the same native application protocol. Four rounds alternate provider order. Each process holds 1, then 1,024, then 4,096 upgraded connections with a five-minute deadline per connection. Each session must reply both before and after its snapshot.','',
    'Values are medians in MiB. The last column counts trials with total process RSS strictly below 7 MiB at 4,096 sessions. The mapping column includes resident pages of libcrypto, libssl and libnettle. These pages are included in RSS.','']
  const row=(...cells)=>out.push('| '+cells.join(' | ')+' |')
  row('Server','Provider','RSS at 1','RSS at 1,024','RSS at 4,096','Range at 4,096','PSS at 4,096','Private at 4,096','Mapping at 4,096','Under 7 MiB')
  row('---','---',...Array(8).fill('---:'))
  const mib=v=>(v/1024).toFixed(2)
  const median=values=>{
    const sorted=values.slice().sort((a,b)=>a-b)
    return mib((sorted[1]+sorted[2])/2)
  }
  const deltas=[]
  for (const [id,name] of Object.entries(servers)) {
    const pair=providers.map(provider=>{
      const groups=targets.map(connections=>rounds.map(run=>{
        const a=rows.filter(t=>t.provider===provider && t.runtime==='match-'+id && t.run===run && t.connections===connections)
        check(a.length===1,name+' '+provider+' '+run+' '+connections)
        const t=a[0]
        check(t.workers===4 && t.idle_ms===300000 && t.rss_KiB>=t.pss_KiB && t.pss_KiB>0 &&
              t.rss_KiB>=t.private_KiB && t.private_KiB>0 && t.rss_KiB>=t.anonymous_KiB && t.anonymous_KiB>=0 &&
              t.rss_KiB>=t.crypto_mapping_KiB && t.crypto_mapping_KiB>0, name+' counters')
        return t
      }))
      const last=groups[2]
      const rss=g=>g.map(t=>t.rss_KiB)
      row(name,provider==='openssl'?'OpenSSL':'Nettle',...groups.map(g=>median(rss(g))),
          mib(Math.min(...rss(last)))+'–'+mib(Math.max(...rss(last))),
          ...['pss_KiB','private_KiB','crypto_mapping_KiB'].map(k=>median(last.map(t=>t[k]))),
          last.filter(t=>t.rss_KiB<7168).length+'/4')
      return last
    })
    deltas.push([name,...['rss_KiB','pss_KiB','private_KiB','anonymous_KiB','crypto_mapping_KiB'].map(k=>
      median(pair[0].map((t,i)=>t[k]-pair[1][i][k])))])
  }
  out.push('','## Paired differences at 4,096 connections','',
    'OpenSSL minus Nettle within each round, then the median difference in MiB. Metrics overlap and should be read separately.','')
  row('Server','RSS','PSS','Private','Anonymous','Mapping')
  row('---',...Array(5).fill('---:'))
  for (const values of deltas) row(...values)
  return out.join('\n')+'\n'
}
