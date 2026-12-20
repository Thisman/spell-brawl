import test from 'node:test'
import assert from 'node:assert/strict'
import {Match} from '../client/match.js'
import {Prediction} from '../client/prediction.js'
import {save,restore} from '../worker/codec.js'
import {exchange} from '../worker/api.js'
import {setup} from '../scripts/db.mjs'
import {Online} from '../client/online.js'

function setupMatch(){
  const players=['A','B'].map(id=>({id,name:id,skin:0,bot:false,picks:['dash','ice','ray','swarm','moss','glove','lens']}))
  const match=new Match(players)
  match.seed=94029
  const predictor=new Prediction('A',0)
  predictor.packet(2,0)
  const base=predictor.accept({sim:save(match),cursor:2,age:0,ack:0},0,250)
  predictor.render(250,1/60)
  return {match,predictor,base}
}
const move={x:1,z:0,ax:0,az:-1,d:8}
const run=(p,ms)=>p.render(ms,1/60)
test('WASD, jump, firing, spells and cooldown react before the 250ms round trip',()=>{
  const {match,predictor:p,base}=setupMatch()
  const original=JSON.stringify(base)
  const input={...move,seq:1,jump:true,cast:0}
  p.input(move,input,251)
  const preview=run(p,272)
  assert.ok(preview.players[0].x>0)
  assert.ok(preview.players[0].y>0)
  assert.equal(preview.shots.length,1)
  assert.ok(preview.players[0].cd[0]>0)
  assert.deepEqual(preview.events.map(e=>e.kind),['shoot','jump'])
  p.input(move,{...move,seq:2,cast:1},273)
  assert.ok(run(p,306).players[0].z<10)
  p.input(move,{...move,seq:3,cast:2},310)
  assert.equal(run(p,346).zones[0].kind,'ice')
  p.input(move,{...move,seq:4,cast:4},351)
  assert.equal(run(p,384).shots.filter(s=>s.kind==='swarm').length,9)
  assert.equal(JSON.stringify(base),original)
  assert.equal(match.time,0)
  assert.equal(match.shots.length,0)
})
test('Server corrections do not double-play pending or acknowledged casts',()=>{
  const {match,predictor:p}=setupMatch()
  const action={...move,seq:1,cast:0,jump:true}
  p.input(move,action,260)
  assert.equal(run(p,301).events.length,2)
  match.step(1/30)
  p.accept({sim:save(match),cursor:2,age:0,ack:0},75,335)
  assert.equal(run(p,338).events.length,0)
  p.packet(3,350)
  match.input('A',action)
  match.step(1/30)
  const ack=match.snapshot()
  p.accept({sim:save(match),cursor:3,age:0,ack:1},350,561)
  assert.equal(p.events(ack.events).length,0)
  assert.equal(run(p,562).shots.length,1)
  assert.equal(p.pending.length,0)
  assert.equal(p.events([{kind:'hit',owner:'A',target:'B'}]).length,1)
})
test('A speculative kill never declares a death or a winner',()=>{
  const {match,predictor:p}=setupMatch()
  match.players[1].z=14; match.players[1].hp=1
  p.accept({sim:save(match),cursor:2,ack:0},0,250)
  p.input(move,{...move,seq:1,cast:3},252)
  const preview=run(p,301)
  assert.equal(preview.players[1].alive,true)
  assert.equal(preview.players[1].hp,1)
  assert.ok(!preview.events.some(e=>['death','hit'].includes(e.kind)))
})
test('Restoring state continues the same bot decisions',()=>{
  const {match}=setupMatch()
  match.setBot('B',true)
  const other=restore(JSON.parse(JSON.stringify(save(match))))
  for(let n=0;n<200;n++) {match.step(1/30);other.step(1/30)}
  assert.equal(JSON.stringify(match.snapshot()),JSON.stringify(other.snapshot()))
})
test('Overlapping requests never duplicate effects or roll back the latest controls',async t=>{
  const db=setup()
  t.after(()=>db.close())
  let cursor=0,time=2500,code
  const call=(i,action,values={})=>exchange(db,{protocol:2,cursor:++cursor,t:action,key:String(i).repeat(64),name:'A'+i,code,...values},time)
  code=(await call(1,'create',{fill:false})).room.code
  await call(2,'join')
  await call(1,'start')
  for(let n=0;n<7;n++){
    time+=.3
    for(const i of [1,2]){
      const {room}=await call(i,'sync')
      await call(i,'pick',{step:n,id:room.choices[0]})
    }
  }
  // Keep the second player online through the countdown. Otherwise a bot
  // takes over after 3s and can independently jump during this assertion.
  time+=2.9
  await call(2,'sync')
  time+=.2
  const play=await call(1,'sync')
  assert.ok(play.sim)
  assert.equal(play.sim.players[1].bot,false)
  time+=.1
  const a=await call(1,'sync',{since:play.rev,move,actions:[{...move,jump:true,seq:1,cast:0}]})
  const newer=cursor
  time+=.12
  const b=await call(1,'sync',{since:play.rev,cursor:newer-1,move:{x:-1,z:0}})
  assert.equal(b.cursor,newer)
  assert.equal(b.sim.players[0].moveX,1)
  assert.equal(b.ack,1)
  let jumps=0
  const net=new Online(m=>{jumps+=m.events?.filter(e=>e.kind==='jump'&&e.owner===play.id).length||0},()=>{})
  net.id=play.id
  for(const response of [play,a,b])net.consume({t:'sync'},false,response,50,250)
  assert.equal(jumps,1)
  assert.ok(!JSON.stringify(b).includes('1'.repeat(64)))
})
test('A 450ms gap between server checkpoints does not stall new inputs',()=>{
  const {predictor:p}=setupMatch()
  run(p,689)
  p.input(move,{...move,seq:1,jump:true},700)
  const frame=run(p,712)
  assert.ok(frame.players[0].y>0)
  assert.equal(frame.events.filter(e=>e.kind==='jump').length,1)
  const afterOutage=run(p,2000)
  assert.equal(run(p,10000).players[0].x,afterOutage.players[0].x)
})
test('A release carries a short tap until the press has been acknowledged',()=>{
  const {predictor:p,match}=setupMatch()
  p.input(move,null,255)
  p.packet(3,260)
  p.input({x:0,z:0},null,288)
  assert.equal(p.packet(4,290).tap.cursor,3)
  p.accept({sim:save(match),cursor:4,age:0,ack:0},290,450)
  assert.equal(p.packet(5,460).tap,undefined)
})
