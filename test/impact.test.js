import test from 'node:test'
import assert from 'node:assert/strict'
import {Match} from '../client/match.js'
import {Prediction} from '../client/prediction.js'
import {frameOf} from '../client/inputs.js'
import {save} from '../worker/codec.js'

const cast=(slot=1,extra={})=>({x:0,z:0,ax:1,az:0,d:8,seq:1,cast:slot,...extra})
const step=(match,count)=>{for(let i=0;i<count;i++)match.step(1/30)}
const render=(p,time)=>p.render(time,1/60)
function setup({local='A',first='ray',hp=120,shield=0,dist=4}={}){
  const world=new Match(['A','B','C'].map(id=>({id,name:id,bot:false,picks:[first,'hook','blink','solar']})))
  const [a,b]=world.players
  a.x=a.z=b.z=0
  b.x=dist
  b.hp=hp
  b.shield=shield
  if(shield)world.buff(b,'shield',4)
  const p=new Prediction(local,0)
  const sync=(at,ack=0)=>p.accept({sim:save(world),ack:local==='A'?ack:0,acks:{A:ack,B:0,C:0}},at,at)
  const send=(m=cast(),at=1)=>local==='A'?p.input(m,m,at):p.remote('A',frameOf(m.seq,1,m,[m]),at)
  sync(0)
  render(p,0)
  return {p,world,a,b,sync,send}
}
for(const local of ['A','B','C']){
  test('Same first-frame impact for attacker, victim and spectator '+local,()=>{
    const {p,send,b}=setup({local})
    send()
    const frame=render(p,12)
    const target=frame.players[1]
    assert.equal(target.hp,106)
    assert.equal(p.sim.players[1].hp,106)
    assert.equal(b.hp,120)
    assert.ok(target.x>4.19&&target.vx===6&&target.pushX>5)
    assert.equal(target.z,0)
    assert.equal(frame.events.filter(e=>e.kind==='contact'&&e.target==='B').length,1)
    assert.equal(frame.events.some(e=>e.kind==='death'),false)
  })
}
test('A shield absorbs part of the damage and attenuates the impulse immediately',()=>{
  const {p,send}=setup({local:'B',shield:8})
  send()
  const frame=render(p,10)
  const victim=frame.players[1]
  assert.equal(victim.hp,114)
  assert.equal(victim.shield,0)
  assert.ok(Math.abs(victim.vx-6*.45)<1e-6)
  const hit=frame.events.find(e=>e.kind==='contact')
  assert.equal(hit.blocked,8)
  assert.equal(hit.damage,6)
})
test('Server acknowledgement before projectile contact cannot briefly refill HP or shield',()=>{
  for(const shield of [0,20]){
    const {p,world,send,sync}=setup({shield})
    const action=cast(0)
    send(action)
    const early=render(p,210)
    const target=early.players[1]
    assert.equal(target.hp,shield?120:114)
    assert.equal(target.shield,shield?14:0)
    assert.ok(target.vx>0)
    assert.equal(early.events.filter(e=>e.kind==='contact').length,1)
    // An older server sample acknowledges firing, not hitting.
    step(world,3)
    world.input('A',action)
    step(world,1)
    sync(211,1)
    const stale=render(p,213)
    assert.equal(stale.players[1].hp,target.hp)
    assert.equal(stale.players[1].shield,target.shield)
    assert.ok(!stale.events.some(e=>e.kind==='contact'))
    assert.equal(render(p,310).events.filter(e=>e.kind==='contact').length,0)
    step(world,6)
    const confirmed=world.snapshot()
    sync(350,1)
    const hits=p.events(confirmed.events,false,350).filter(e=>e.kind==='hit')
    assert.equal(hits.length,1)
    assert.equal(hits[0].seen,true)
    const last=render(p,355)
    assert.equal(last.players[1].hp,target.hp)
    assert.equal(last.players[1].shield,target.shield)
    assert.equal(p.impacts.size,0)
    assert.ok(last.players[1].vx<=3.8)
  }
})
test('A predicted lethal impact still allows movement, with death and kill credit reserved for the server',()=>{
  const {p,world,send,sync}=setup({hp:4})
  send()
  const hit=render(p,17)
  assert.equal(hit.players[1].hp,1)
  assert.ok(hit.players[1].alive)
  assert.ok(hit.players[1].x>4)
  assert.equal(hit.players[0].kills,0)
  assert.equal(p.sim.winner,null)
  assert.ok(!hit.events.some(e=>e.kind==='death'))
  world.input('A',cast())
  step(world,2)
  sync(80,1)
  const final=render(p,90)
  assert.equal(final.players[1].hp,0)
  assert.equal(final.players[1].alive,false)
  assert.equal(final.players[0].kills,1)
})
test('A checkpoint overruling an obstructed hit releases speculative damage',()=>{
  const {p,world,send,sync,b}=setup()
  send()
  assert.equal(render(p,16).players[1].hp,106)
  world.buff(b,'phase',2)
  world.input('A',cast())
  step(world,4)
  sync(135,1)
  assert.equal(render(p,138).players[1].hp,120)
})
test('Hook launches toward its owner and applies airborne and root physics',()=>{
  const {p,send}=setup({local:'B',dist:8})
  send(cast(2))
  const q=render(p,270).players[1]
  assert.equal(q.hp,110)
  assert.ok(q.x<8&&q.vx<0&&q.pushX<0)
  assert.ok(q.y>0&&q.vy>0)
  assert.equal(q.root,true)
})
test('A short teleport or swap bypasses correction smoothing on both characters',()=>{
  const {p,send,sync}=setup({local:'B',first:'swap',dist:2})
  sync(1)
  send(cast(),2)
  const [a,b]=render(p,8).players
  assert.equal(a.x,2)
  assert.equal(b.x,0)
})
test('Overlapping scatter shots have independent contact keys and one damage application per projectile',()=>{
  const {p,world,send,sync}=setup({first:'scatter',dist:1})
  send()
  const frame=render(p,19)
  const contacts=frame.events.filter(e=>e.kind==='contact')
  assert.equal(contacts.length,7)
  assert.equal(new Set(contacts.map(e=>e.strike)).size,7)
  assert.equal(frame.players[1].hp,120-7*6)
  sync(22)
  const replay=render(p,29)
  assert.equal(replay.players[1].hp,120-7*6)
  assert.equal(replay.events.filter(e=>e.kind==='contact').length,0)
  world.input('A',cast())
  step(world,1)
  sync(35,1)
  assert.equal(render(p,36).players[1].hp,120-7*6)
})
test('A delayed checkpoint must not rewind a high-speed launch or fire its impact twice',()=>{
  const {p,world,send,sync}=setup()
  send(cast(4))
  let last=0,contacts=0
  for(let t=16;t<420;t+=16){
    if(t===240){
      step(world,5)
      sync(t,0)
    }
    const frame=render(p,t)
    const q=frame.players[1]
    contacts+=frame.events.filter(e=>e.kind==='contact').length
    assert.ok(q.x>=last-.01,'rewound at '+t+' from '+last+' to '+q.x)
    assert.equal(q.hp,84)
    last=q.x
  }
  assert.equal(contacts,1)
})
