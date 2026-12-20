import test from 'node:test'
import assert from 'node:assert/strict'
import {basic} from '../client/catalog.js'
import {Prediction} from '../client/prediction.js'
import {save, restore} from '../worker/codec.js'
import {arena, close} from '../test-support/combat.js'

test('Plume grants the same second of running after Leap as after Space', () => {
  for (const leap of [false, true]) {
    const {match, p, q, act, tick} = arena(['leap','plume'], ['leap'])
    if (leap) {
      act(p,1,{d:10, jump:true, seq:7})
      act(q,1,{d:10})
      tick(30)
      close(p.x,10)
      close(q.x,18)
      assert.equal(p.y,0)
      close(p.z,q.z)
      assert.deepEqual(match.events.filter(e => e.owner === p.id && e.kind === 'jump').map(e => e.seq),[7])
    }
    for (let i=0; i<30; i++) {
      for (const player of [p,q]) act(player,null,{z:1, jump:!leap && i===0})
      tick()
      assert.ok(q.vz > 0)
      close(p.vz,q.vz*1.35)
    }
    for (let i=0; i<15; i++) {
      for (const player of [p,q]) act(player,null,{z:1})
      tick()
      assert.equal(match.active(p,'boost'),false)
    }
    close(p.vz,6.4,.01)
  }
})

test('Feather redirects Leap once, refreshes Plume and moves the single landing hit', () => {
  const {match, p, q, act, tick} = arena(['leap','feather','plume'], [], [{x:5,z:8}])
  const redirected = match.players[2]
  act(p,1,{jump:true,seq:1})
  tick(16)
  assert.ok(p.y > 0 && p.vy < 0)
  act(p,null,{jump:true,z:1,seq:2})
  tick()
  assert.ok(p.vy > 0 && p.vz > 0)
  tick(12)
  act(p,null,{jump:true,z:1,seq:3})
  tick()
  assert.ok(p.vy < 0 && p.y > 0)
  assert.deepEqual(match.events.filter(e => e.kind === 'jump').map(e => e.seq),[1,2])
  assert.deepEqual([q.hp,redirected.hp],[120,120])
  for (let i=0; i<16; i++) {
    act(p,null,{z:1})
    tick()
  }
  close(p.vz,6.4*1.35,.03)
  assert.ok(p.y > 0)
  tick(15)
  assert.equal(p.y,0)
  assert.deepEqual([q.hp,redirected.hp],[120,104])
  assert.equal(match.events.filter(e => e.kind === 'burst' && e.spell === 'leap').length,1)
})

test('Root blocks both jumps without spending cooldown, silence blocks only the spell', () => {
  for (const control of ['rootfield','mute']) {
    const {match, p, q, act, tick} = arena([control], ['leap','plume'])
    q.x = 6
    act(p,1,{d:6})
    tick()
    act(q,1,{jump:true})
    tick()
    assert.equal(q.cd[1],0)
    assert.equal(q.y > 0,control === 'mute')
    assert.equal(match.active(q,'boost'),control === 'mute')
    tick(90)
    act(q,1)
    tick()
    assert.ok(q.y > 0 && q.cd[1] > 0)
  }
})

test('Recoil and enemy launches are not voluntary jumps', () => {
  const {match, p, q, act, tick} = arena(['recoil','repulse','plume'], ['plume'])
  q.x = 4
  act(p,1)
  act(p,2)
  tick()
  for (const player of [p,q]) {
    assert.ok(player.y > 0)
    assert.equal(match.active(player,'boost'),false)
  }
  assert.ok(!match.events.some(e => e.kind === 'jump'))
})

test('Casting Leap in mid-air does not restore a spent Feather or grant another landing hit', () => {
  const {match, p, q, act, tick} = arena(['leap','feather'])
  act(p,null,{jump:true})
  tick(12)
  act(p,null,{jump:true})
  tick()
  act(p,1)
  tick(16)
  act(p,null,{jump:true})
  tick()
  assert.ok(p.vy < 0)
  tick(13)
  assert.equal(p.y,0)
  assert.equal(q.hp,104)
  assert.equal(match.events.filter(e => e.kind === 'jump').length,3)
})

test('Leap prediction plays one jump and a mid-flight checkpoint keeps the landing and boost', () => {
  const {match, p, tick} = arena(['leap','plume'])
  const action = {cast:1,ax:1,az:0,x:0,z:0,d:8,seq:1}
  const prediction = new Prediction(p.id,0)
  prediction.accept({sim:save(match),ack:0},0,0)
  prediction.input(action,action,1)
  const preview = prediction.render(10,1/60)
  assert.deepEqual(preview.events.map(e => e.kind),['cast','jump'])
  match.input(p.id,action)
  tick(15)
  assert.deepEqual(prediction.events(match.snapshot().events,false,500),[])
  const resumed = restore(JSON.parse(JSON.stringify(save(match))))
  for (let i=0; i<30; i++) {
    for (const sim of [match,resumed]) {
      sim.input(p.id,{z:1})
      sim.step(1/30)
    }
  }
  assert.deepEqual(resumed.snapshot(),match.snapshot())
  assert.equal(resumed.players[1].hp,104)
  close(resumed.players[0].vz,6.4*1.35,.02)
})

test('Rush, Boots and Plume multiply after Leap without extending the flight', () => {
  const {p, act, tick} = arena(['leap','rush','boots','plume'])
  act(p,2)
  act(p,1,{d:10})
  tick(30)
  close(p.x,10)
  for (let i=0; i<15; i++) {
    act(p,null,{z:1})
    tick()
  }
  close(p.vz,6.4*1.18*1.35*1.75,.03)
})

test('Leap damage, life steal and launch use the same modifiers as a direct hit', () => {
  const {p, q, act, tick} = arena(['leap','glass','fang','horn'], ['plate','anchor'])
  p.hp = 80
  act(p,1)
  tick(30)
  const damage = 16 * 1.15 * .85
  close(q.hp,120-damage)
  close(p.hp,80+damage*.15)
  close(Math.hypot(q.vx,q.vz),15*1.3*.65)
  close(q.vy,9*1.3*.65 - 24/30)
})

test('Both shields and Anchor reduce pulls, Horn only amplifies the Black Hole explosion', () => {
  for (const shield of [1,4]) {
    const {p, q, act, tick} = arena(['blink','rush','dash','blackhole','horn'],
      ['aegis','rush','dash','juggernaut','anchor'])
    act(q,shield)
    act(p,4,{d:4})
    tick()
    const resistance = .65*.45
    close(q.vx,-62/30*resistance)
    tick(119)
    // The vertical impulse comes only from the explosion, even when it breaks the shield.
    close(q.vy,8*1.3*resistance-24/30)
  }
})

test('A shield still weakens the Hook pull on the hit that breaks it', () => {
  const {p, q, act, tick} = arena(['chain','hook'], ['aegis'])
  act(q,1)
  tick()
  act(p,1)
  act(p,0)
  tick(15)
  assert.equal(q.shield,5)
  act(p,2)
  for (let i=0; i<15 && q.shield>0; i++) tick()
  assert.equal(q.hp,115)
  assert.ok(q.vx < 0)
  close(q.vy,3*.45 - 24/30)
})

test('Reflected poison uses the new owner for the initial hit and all four ticks', () => {
  const {match, p, q, act, tick} = arena(['dart'], ['mirror','glass','fang'])
  q.hp = 80
  act(q,1)
  act(p,1)
  tick(145)
  close(p.hp,120-24*1.15)
  close(q.hp,80+24*1.15*.15)
  assert.deepEqual(match.events.filter(e => e.kind === 'hit').map(e => e.owner),Array(5).fill(q.id))
})

test('Glove stacks with Juggernaut and Spark counts only bolts, even during rage', () => {
  const {p, q, act, tick} = arena(['dash','blink','rush','juggernaut','glove','spark'])
  act(p,4)
  for (let i=0; i<3; i++) {
    act(p,0)
    tick()
    close(p.cd[0],basic.cd*.75/3)
    tick(6)
  }
  tick(20)
  assert.equal(q.hp,120-6-6-12)
})

test('Rootfield holds a running target through the delayed Bomb blast', () => {
  for (const root of [false,true]) {
    const {p, q, act, tick} = arena(['rootfield','bomb'])
    if (root) act(p,1)
    act(p,2)
    for (let i=0; i<48; i++) {
      act(q,null,{z:1})
      tick()
    }
    assert.equal(q.hp,root ? 120-9-28 : 120)
  }
})

test('Swap and Shuffle give the caster five seconds of kill credit after displacement into lava', () => {
  for (const [spell,slot] of [['swap',1],['shuffle',4]]) {
    for (const lethal of [true,false]) {
      const {match, p, q, act, tick} = arena(['swap','blink','rush','shuffle'])
      p.x = 25
      q.x = 16
      q.hp = lethal ? 3 : 66
      act(p,slot,{ax:-1})
      tick(180)
      assert.equal(q.alive,false)
      assert.equal(p.kills,lethal ? 1 : 0)
      const death = match.events.find(e => e.kind === 'death')
      assert.equal(death.spell,lethal ? spell : null)
    }
  }
})
