import test from 'node:test'
import assert from 'node:assert/strict'
import {setup} from '../scripts/db.mjs'
import {exchange} from '../worker/api.js'
import {Online} from '../client/online.js'
import {setLanguage} from '../client/locale.js'
import {t as translate} from '../client/i18n.js'
function session(t){
 const db=setup()
 t.after(()=>db.close())
 let now=Date.now()/1000
 const call=(i,action,options={})=>exchange(db,{key:(i+1).toString(16).padStart(64,'0'),t:action,name:'Игрок '+i,...options},now)
 const tick=seconds=>now+=seconds
 return {call,tick,db}
}
test('Two clients in one room, cast, reconnect, finish in lava and play again',async t=>{
 const {call,tick}=session(t)
 const host=await call(0,'create',{fill:false})
 const {code}=host.room
 const guest=await call(1,'join',{code})
 assert.equal(guest.room.players.length,2)
 const guard=await call(1,'start',{code})
 assert.match(guard.error,/хост/)
 assert.equal(guard.messageKey,'error.hostOnly')
 assert.ok((await call(2,'resume',{code})).expired)
 await call(0,'start',{code})
 let r
 for(let i=0;i<7;i++){
   for(let j=0;j<2;j++){
    const a=await call(j,'sync',{code})
    assert.equal(a.room.choices.length,3)
    r=await call(j,'pick',{code,step:i,id:a.room.choices[0]})
    assert.equal(r.room.step,i+1)
   }
   tick(.22)
 }
 assert.equal(r.room.phase,'countdown')
 for(let i=0;i<4;i++){tick(.9);r=await call(1,'sync',{code});await call(0,'sync',{code})}
 assert.equal(r.room.phase,'play')
 tick(.08)
 r=await call(0,'sync',{code,move:{x:1,z:0},actions:[{seq:1,jump:true,cast:0,ax:0,az:-1}]})
 assert.equal(r.ack,1)
 assert.ok(r.frame.players[0].y>0)
 const replay=await call(1,'sync',{code,since:r.rev-1})
 assert.ok(replay.frame.events.find(e=>e.kind==='jump'))
 tick(.4)
 const resumed=await call(0,'resume',{code})
 assert.equal(resumed.id,host.id)
 assert.deepEqual(resumed.room.picks,r.room.picks)
 assert.equal(resumed.frame.events.length,0)
 for(let i=0;i<260&&r.room.phase!=='results';i++){
  tick(.1)
  await call(0,'sync',{code,move:{x:0,z:1,az:-1}})
  r=await call(1,'sync',{code})
 }
 assert.equal(r.room.phase,'results')
 assert.equal(r.frame.winner.id,guest.id)
 assert.equal((await call(0,'lobby',{code})).room.players.length,2)
 await call(0,'leave',{code})
 assert.equal((await call(1,'sync',{code})).room.host,guest.id)
 await call(1,'leave',{code})
 assert.equal((await call(0,'resume',{code})).expired,true)
})
test('Concurrent sessions join one 5v5 game, survive auto-pick and role migration',async t=>{
 const {call,tick}=session(t)
 const host=await call(0,'create',{mode:'teams'})
 const code=host.room.code
 const users=Array.from({length:9},(_,i)=>i+1)
 await Promise.all(users.map(i=>call(i,'join',{code})))
 const start=await call(0,'start',{code})
 assert.equal(start.room.players.length,10)
 assert.equal(start.room.players.filter(p=>p.team===1).length,5)
 assert((await call(11,'join',{code})).error)
 for(let i=0;i<76;i++){
  tick(2)
  await Promise.all(users.map(i=>call(i,'sync',{code})))
 }
 const r=await call(1,'sync',{code})
 assert.equal(r.room.phase,'play')
 assert.notEqual(r.room.host,host.id)
 assert(r.frame.players[0].bot)
 const restore=await call(0,'resume',{code})
 assert.equal(restore.id,host.id)
 assert(!restore.frame.players[0].bot)
 assert(restore.room.picks.length===7)
})
test('Stale rooms expire and their player rows are reclaimed',async t=>{
 const {call,tick,db}=session(t)
 const host=await call(0,'create')
 tick(121)
 const stale=await call(0,'resume',{code:host.room.code})
 assert.equal(stale.expired,true)
 assert.equal(stale.messageKey,'error.roomClosed')
 await call(1,'create')
 assert.equal(db.prepare('SELECT * FROM seats').bind().run().results.length,1)
})

test('A join error and connection quality can change language without a new request',async t=>{
 const {db}=session(t)
 const {promise,resolve}=Promise.withResolvers()
 const net=new Online(resolve,()=>{})
 t.after(()=>{net.reset();setLanguage('ru')})
 const fetch=t.mock.method(globalThis,'fetch',async(url,{body})=>Response.json(await exchange(db,JSON.parse(body))))
 net.send(JSON.stringify({t:'join',code:'ABCDE',name:'Player'}))
 const failure=await promise
 assert.equal(failure.messageKey,'error.roomMissing')
 assert.equal(translate(failure.messageKey),failure.message)
 net.others=['a','b']
 assert.equal(net.quality(),'Через сервер')
 setLanguage('en')
 assert.equal(translate(failure.messageKey),'Room not found. Check the code.')
 assert.equal(net.quality(),'Via server')
 net.links={stats:()=>({count:1,rtt:35})}
 assert.equal(net.quality(),'Direct 1/2 · 35 ms')
 setLanguage('ru')
 assert.equal(net.quality(),'Напрямую 1/2 · 35 мс')
 assert.equal(fetch.mock.callCount(),1)
})
