import test from 'node:test'
import assert from 'node:assert/strict'
import {basic, spells} from '../client/catalog.js'
import {Prediction} from '../client/prediction.js'
import {arena, close} from '../test-support/combat.js'
import {save, restore} from '../worker/codec.js'

test('Lens extends all seven Scatter sparks without turning the volley into basic attacks', () => {
  for (const [lens, distance, damage] of [[false,17,0], [true,17,6], [true,19,0]]) {
    const gear = lens ? ['lens','spark','glove'] : ['spark','glove']
    const {match, p, q, act, tick} = arena(['scatter','dash','rush','swarm',...gear])
    q.x = distance
    act(p,1)
    tick()
    assert.equal(p.cd[1],spells.find(s => s.id === 'scatter').cd)
    assert.equal(p.shotCount,0)
    assert.equal(match.shots.length,7)
    for (const pellet of match.shots) {
      close(Math.hypot(pellet.vx,pellet.vz),lens ? 29.7 : 22)
      close(pellet.speed*(pellet.left+1/30),lens ? 17.55 : 13)
    }
    tick(20)
    assert.equal(q.hp,120-damage)
    act(p,4)
    tick()
    assert.equal(match.shots.length,9)
    for (const star of match.shots) close(star.speed,14)
  }
})

test('Juggernaut and Glove shorten the bolt cooldown regardless of same-frame input order', () => {
  for (const order of [[0,4], [4,0]]) {
    const {p, act, tick} = arena(['dash','blink','rush','juggernaut','glove'])
    for (const slot of order) act(p,slot)
    tick()
    close(p.cd[0],basic.cd*.75/3)
    tick(5)
    act(p,0)
    tick()
    assert.equal(p.shotCount,1)
    act(p,0)
    tick()
    assert.equal(p.shotCount,2)
  }
})

test('Starting rage accelerates only the remaining time on an existing basic cooldown', () => {
  const {p, act, tick} = arena(['dash','blink','rush','juggernaut','glove'])
  act(p,0)
  act(p,1)
  tick(6)
  act(p,4)
  tick()
  close(p.cd[0],(basic.cd*.75-6/30)/3)
  close(p.cd[1],5-6/30)
})

test('Mirror steals a returning Boomerang for both passes, including after a checkpoint', () => {
  const {match, p, q, act, tick} = arena(['boomerang'], ['mirror','glass','fang'])
  q.hp = 80
  act(p,1,{seq:7})
  tick(30)
  assert.equal(q.hp,68)
  const origin = match.shots[0].origin
  assert.ok(match.shots[0].returning)
  act(q,1)
  for (let i=0; i<15 && match.shots[0]?.owner===p; i++) tick()
  const shot = match.shots[0]
  assert.equal(shot.owner,q)
  assert.equal(shot.origin,origin)
  assert.ok(!shot.returning && shot.vx < 0)
  close(shot.left*shot.speed,17)
  const resumed = restore(JSON.parse(JSON.stringify(save(match))))
  for (const sim of [match,resumed]) {
    for (let i=0; i<90; i++) sim.step(1/30)
    assert.equal(sim.shots.length,0)
    const hits = sim.events.filter(e => e.kind === 'hit' && e.target === p.id)
    assert.deepEqual(hits.map(e => e.owner),[q.id,q.id])
    assert.notEqual(hits[0].strike,hits[1].strike)
    close(sim.players[0].hp,120-2*12*1.15)
    close(sim.players[1].hp,68+2*12*1.15*.15)
  }
})

test('Mirror intercepts projectiles before Veil or Sanctuary lets them pass through', () => {
  for (const phaseSlot of [2,4]) {
    for (const reflect of [false,true]) {
      const {match, p, q, act, tick} = arena([], ['mirror','veil','dash','sanctuary'], [{x:16}])
      act(q,phaseSlot,{d:1})
      if (reflect) act(q,1)
      act(p,0)
      tick(30)
      assert.equal(q.hp,120)
      assert.equal(p.hp,reflect ? 114 : 120)
      assert.equal(match.players[2].hp,reflect ? 120 : 114)
    }
  }
})

test('A reflected and a friendly bolt with equal input numbers produce separate contacts', () => {
  const {match, p, q, act, tick} = arena([],['mirror','veil'])
  act(q,1,{seq:1})
  act(q,2,{seq:2})
  act(q,0,{seq:3,ax:-1})
  act(p,0,{seq:3})
  tick(30)
  assert.equal(p.hp,108)
  const prediction = new Prediction(q.id,0)
  prediction.accept({sim:save(match),ack:3},0,0)
  const contacts = prediction.events(match.events,true,1).filter(e => e.kind === 'contact')
  assert.equal(contacts.length,2)
  assert.equal(prediction.events(match.events,true,2).length,0)
})
