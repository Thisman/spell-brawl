import test from 'node:test'
import assert from 'node:assert/strict'
import {solo} from '../client/offline.js'
import {Match} from '../client/match.js'
import {pillars,islandDistance} from '../client/maps.js'
import {save,restore} from '../worker/codec.js'
import {create,apply,view} from '../worker/room.js'

const roster=n=>Array.from({length:n},(_,i)=>({id:String(i),name:'Mage '+i,team:i%2+1,skin:i%6,picks:['dash','ray','blink','meteor','boots','cloak','glove']}))
function step(m,n){for(let i=0;i<n;i++)m.step(1/30)}

test('Both modes place all players on unique safe ground on every island layout',()=>{
  for(const mode of ['teams','ffa'])for(let n=2;n<=10;n++){
    const m=new Match(roster(n),mode,()=>.5,'isles')
    for(const a of m.players){
      assert.ok(islandDistance(a.x,a.z)<-1)
      assert.ok(Math.hypot(a.x,a.z)<24)
      for(const b of m.players)if(a!==b)assert.ok(Math.hypot(a.x-b.x,a.z-b.z)>2)
    }
    assert.equal(restore(save(m)).snapshot().map,'isles')
  }
})

test('Bridge is safe, mist deals damage, and a jump clears the gap',()=>{
  const m=new Match(roster(2),'ffa',()=>.5,'isles')
  const a=m.players[0]
  Object.assign(a,{x:1.75,z:13.6})
  step(m,10)
  assert.equal(a.hp,120)
  a.x=3;step(m,10)
  assert.ok(a.hp<120 && a.outside)
  const hp=a.hp
  m.input(a.id,{jump:true,z:-1})
  step(m,12)
  assert.equal(a.hp,hp)
  assert.equal(a.outside,false)
  step(m,30)
  assert.ok(islandDistance(a.x,a.z)<0)
  assert.equal(a.hp,hp)
  m.time=185;step(m,10)
  assert.ok(a.outside && a.hp<hp)
})

test('Ruins stop movement, dash, beams and fast projectiles but allow teleportation',()=>{
  const m=new Match(roster(2),'ffa',()=>.5,'ruins')
  const [a,b]=m.players
  Object.assign(a,{x:5,z:2.8});Object.assign(b,{x:13,z:2.8})
  const cast=slot=>{m.input(a.id,{ax:1,az:0,cast:slot,d:10});step(m,1)}
  cast(2);cast(0);step(m,20)
  assert.equal(m.shots.length,0)
  assert.equal(b.hp,120)
  cast(1)
  assert.ok(a.x<8.5)
  for(let i=0;i<30;i++){m.input(a.id,{x:1});step(m,1)}
  assert.ok(a.x<8.5)
  cast(3)
  assert.ok(a.x>12)
  for(const w of pillars)assert.ok(Math.hypot(a.x-w.x,a.z-w.z)>=w.r+.529)
})

test('New and previously saved rooms always draft into the original arena',()=>{
  const r=create('ABC12',0)
  for(const id of ['a','b'])apply(r,id,{t:'join',name:id,fill:false,map:'ruins'},0)
  assert.equal(r.map,'arena')
  assert.throws(()=>apply(r,'b',{t:'settings',map:'arena'},0),/хост/)
  assert.throws(()=>apply(r,'a',{t:'settings',map:'isles'},0),/только Арена/)
  r.map='ruins' // Lobby saved by an older release.
  assert.equal(view(r,'b').map,'arena')
  apply(r,'a',{t:'start'},0)
  r.map='isles'
  assert.equal(view(r,'a').map,'arena')
  assert.throws(()=>apply(r,'a',{t:'settings',map:'ruins'},0),/лобби/)
  for(let step=0;step<7;step++)for(const id of ['a','b']){
    apply(r,id,{t:'pick',step,id:view(r,id).choices[0]},step+1)
  }
  assert.equal(r.phase,'countdown')
  assert.equal(r.map,'arena')
  assert.equal(r.last.map,'arena')
  assert.equal(restore(r.match).map,'arena')
  delete r.match.map
  assert.equal(restore(r.match).map,'arena')
})

test('Reconnecting keeps an active map in sync until the host returns to the lobby',()=>{
  const r=create('DEST1',0)
  for(const id of ['a','b'])apply(r,id,{t:'join',name:id},0)
  r.phase='play'
  r.map='ruins'
  r.match=save(new Match(roster(2),'ffa',()=>.5,'ruins'))
  r.last=restore(r.match).snapshot()
  assert.equal(view(r,'a').map,'ruins')
  r.phase='results'
  r.match=null
  assert.equal(view(r,'b').map,'ruins')
  apply(r,'a',{t:'lobby'},11)
  assert.equal(view(r,'a').map,'arena')
  assert.equal(r.map,'arena')
})

test('Quick play in both modes ignores a legacy fifth map argument', {timeout:3000}, async ()=>{
  for(const mode of ['ffa','teams']){
    let socket,finish
    const firstFrame=new Promise(resolve=>{finish=resolve})
    const rooms=[]
    socket=await solo('Mage',0,m=>{
      if(m.t==='room'){
        rooms.push(m)
        if(m.choices.length)socket.send(JSON.stringify({t:'pick',step:m.step,id:m.choices[0]}))
      }
      if(m.t==='state')finish(m)
    },mode,'isles')
    try{
      const state=await firstFrame
      assert.equal(state.map,'arena')
      assert.equal(state.players.length,10)
      assert.ok(rooms.length>=8 && rooms.every(r=>r.map==='arena'&&r.mode===mode))
    }finally{socket.close()}
  }
})

test('10 bots finish matches on both new maps, including checkpoint replay',()=>{
  for (const map of ['isles','ruins'])for(const mode of ['ffa','teams']){
    const bots=roster(10).map(p=>({...p,bot:true}))
    const a=new Match(bots,mode,()=>.2,map)
    a.seed=555
    step(a,75)
    const b=restore(JSON.parse(JSON.stringify(save(a))))
    step(a,90);step(b,90)
    assert.deepEqual(JSON.parse(JSON.stringify(b.snapshot())),JSON.parse(JSON.stringify(a.snapshot())))
    step(b,7600)
    assert.ok(b.winner)
    assert.ok(b.players.every(p=>Number.isFinite(p.hp+p.x+p.z)))
  }
})
