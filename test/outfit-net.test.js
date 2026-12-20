import test from 'node:test'
import assert from 'node:assert/strict'
import {setup} from '../scripts/db.mjs'
import {exchange} from '../worker/api.js'
import {create,apply,advance,view} from '../worker/room.js'
import {save,restore} from '../worker/codec.js'
import {Match} from '../client/match.js'
import {solo} from '../client/offline.js'
import {frameOf,readFrame} from '../client/inputs.js'
import {Prediction} from '../client/prediction.js'

const outfits=state=>state.players.map(p=>p.outfit)

test('Same-color players keep separate outfits through storage, prediction, reconnect and rematch',async t=>{
  const db=setup()
  t.after(()=>db.close())
  let code,now=100
  const send=(i,action,options={})=>exchange(db,{
    key:String(i).repeat(64),code,t:action,name:'Mage '+i,skin:3,direct:true,protocol:2,...options
  },now)
  const host=await send(1,'create',{fill:false,outfit:14})
  code=host.room.code
  const guest=await send(2,'join',{outfit:63})
  const check=state=>assert.deepEqual(state.players.map(p=>[p.id,p.skin,p.outfit]),
    [[host.id,3,14],[guest.id,3,63]])
  check(guest.room)
  check((await send(1,'start')).room)
  now+=70 // Auto-pick all seven rounds without expiring the room.
  await send(1,'sync')
  now+=70
  check((await send(1,'sync')).frame)
  now+=1
  await send(2,'sync')
  now+=2.2
  const live=await send(1,'sync')
  check(live.sim)
  const prediction=new Prediction(host.id,0)
  check(prediction.accept(live,0,10))
  const packet=frameOf(1,live.round,{x:1,z:0,outfit:0},[])
  assert.ok(!('outfit' in packet))
  prediction.remote(guest.id,readFrame({...packet,outfit:0},live.round),11)
  const preview=prediction.render(110,1/60)
  assert.ok(preview.players[1].x>0)
  check(preview)
  now+=1
  const away=await send(1,'sync',{protocol:1})
  assert.ok(away.frame.players[1].bot)
  check(away.frame)
  const back=await send(2,'resume',{outfit:7})
  assert.equal(back.sim.players[1].bot,false)
  check(back.room)
  check(back.sim)
  const room=JSON.parse(db.prepare('SELECT state FROM rounds WHERE code=?').bind(code).run().results[0].state)
  check(room)
  check(room.last)
  const match=restore(room.match)
  check(match)
  match.remove(guest.id)
  room.match=save(match)
  const tick=()=>advance(room,room.players.map(({id})=>({id,seen:now})),now)
  tick()
  assert.equal(room.phase,'results')
  apply(room,host.id,{t:'lobby'},now)
  apply(room,host.id,{t:'start'},now)
  now+=140
  tick()
  assert.equal(room.phase,'countdown')
  check(room.last)
})

test('Missing, invalid and pre-outfit values use the default without extra RNG calls',()=>{
  const room=create('ARENA',0)
  for(const outfit of [undefined,64,-1,1.5,'1',{}]){
    const id=String(room.players.length)
    apply(room,id,{t:'join',name:id,outfit},0)
  }
  delete room.players[0].outfit
  const defaults=room.players.map(()=>0)
  assert.deepEqual(outfits(view(room,'0')),defaults)
  let draws=0
  const match=new Match(room.players,'ffa',()=>{draws++;return .5})
  assert.equal(draws,3*room.players.length)
  const legacy=save(match)
  for(const player of legacy.players)delete player.outfit
  assert.deepEqual(outfits(restore(legacy).snapshot()),defaults)
})

test('Solo and hosted games use the same deterministic bot outfits',{timeout:3000},async t=>{
  const room=create('ARENA',0)
  apply(room,'a',{t:'join',mode:'teams',name:'A',outfit:37},0)
  apply(room,'a',{t:'start'},0)
  const expected=outfits(view(room,'a'))
  assert.equal(expected[0],37)
  assert.equal(new Set(expected.slice(1)).size,9)
  let finish
  const frame=new Promise(resolve=>{finish=resolve})
  const socket=await solo('A',1,m=>{
    if(m.t==='room'){
      assert.deepEqual(outfits(m),expected)
      if(m.choices.length)socket.send(JSON.stringify({t:'pick',step:m.step,id:m.choices[0]}))
    }
    if(m.t==='state')finish(m)
  },'teams',37)
  t.after(()=>socket.close())
  assert.deepEqual(outfits(await frame),expected)
})
