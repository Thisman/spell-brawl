import test from 'node:test'
import assert from 'node:assert/strict'
import {setup} from '../scripts/db.mjs'
import {exchange} from '../worker/api.js'
import {readFrame,frameOf} from '../client/inputs.js'
import {Prediction} from '../client/prediction.js'
import {Match} from '../client/match.js'
import {save,restore} from '../worker/codec.js'

test('Signaling is private, opt-out respected, outbox idempotent and expires',async t=>{
  const db=setup()
  t.after(()=>db.close())
  let code,now=2500
  const send=(i,action,options={})=>exchange(db,{key:String(i).repeat(64),code,t:action,name:'Игрок '+i,direct:true,...options},now)
  code=(await send(1,'create')).room.code
  const b=await send(2,'join')
  const c=await send(3,'join',{direct:false})
  const signal=(to,nonce)=>({to,nonce,data:{t:'offer',s:'private-sdp',g:'012345'}})
  const out=[signal(b.id,'x'),signal(c.id,'y')]
  await send(1,'signal',{out})
  assert.equal((await send(2,'signal')).inbox.length,0)
  await send(1,'start')
  await send(1,'signal',{out})
  await send(1,'signal',{out})
  await send(4,'signal',{out})
  assert.equal((await send(3,'signal')).inbox.length,0)
  const {inbox}=await send(2,'signal')
  assert.equal(inbox.length,1)
  assert.equal(inbox[0].data.s,'private-sdp')
  assert.equal((await send(2,'signal',{read:inbox[0].n})).inbox.length,0)
  assert.ok(!JSON.stringify(await send(2,'sync')).includes('private-sdp'))
  await send(1,'signal',{out:[signal(b.id,'z')]})
  now+=26
  assert.equal((await send(2,'signal')).inbox.length,0)
})

test('Only valid current-round inputs can reach local physics',()=>{
  const move={x:.4,z:0,ax:0,az:1,d:8}
  const bad={round:4,n:1,...move,x:999,health:-1,damage:50,id:'other',actions:[
    {seq:1,jump:true,cast:0,kill:true}, {seq:2,cast:9},null
  ]}
  const f=readFrame(bad,4)
  assert.ok(!('damage' in f||'health' in f||'id' in f))
  assert.equal(f.x,1)
  assert.equal(f.actions.length,1)
  assert.ok(!('kill' in f.actions[0]))
  assert.equal(readFrame(bad,5),null)
  assert.equal(readFrame({...bad,n:NaN},4),null)
})

test('Identical sequence numbers on two peers remain independent and render once',()=>{
  const world=new Match(['a','b'].map(id=>({id,bot:false,picks:[]})))
  const pred=new Prediction('a',0)
  const sim=save(world)
  pred.accept({sim,ack:0,acks:{a:0,b:0}},0,200)
  pred.render(200,1/60)
  const action={x:1,z:0,ax:0,az:1,d:20,jump:true,cast:0,seq:1}
  pred.input(action,action,210)
  pred.remote('b',frameOf(3,10,action,[action]),211)
  pred.remote('b',frameOf(2,10,action,[action]),212)
  pred.remote('b',frameOf(4,10,action,[action]),213)
  const early=pred.render(223,1/60)
  assert.equal(early.events.filter(e=>e.kind==='jump').length,2)
  assert.equal(early.shots.length,2)
  assert.ok(early.players[1].y>0)
  assert.equal(pred.events(early.events,false,224).length,0)
  pred.accept({sim,ack:1,acks:{a:1,b:1}},235,255)
  pred.remote('b',frameOf(5,10,action,[action]),260)
  assert.equal(pred.render(278,1/60).shots.length,0)
})

test('A hit applies HP and knockback in the same frame and confirms exactly once',()=>{
  const match=new Match(['a','b'].map(id=>({id,bot:false,picks:[]})))
  match.players[1].z=13
  const pred=new Prediction('a',0)
  const act={x:0,z:0,ax:0,az:-1,d:12,jump:false,cast:0,seq:1}
  pred.accept({sim:save(match),ack:0},0,0)
  pred.input(act,act,1)
  const preview=pred.render(210,1/60)
  assert.equal(preview.events.filter(e=>e.kind==='contact').length,1)
  assert.equal(preview.players[1].hp,114)
  assert.ok(preview.players[1].vz<0)
  assert.equal(match.players[1].hp,120)
  match.input('a',act)
  match.step(1/30)
  const replay=restore(JSON.parse(JSON.stringify(save(match))))
  for(let i=0;i<6;i++)replay.step(1/30)
  const hits=pred.events(replay.snapshot().events).filter(e=>e.kind==='hit')
  assert.equal(hits.length,1)
  assert.ok(hits[0].seen)
  assert.equal(replay.players[1].hp,114)
})
