import test from 'node:test'
import assert from 'node:assert/strict'
import {arena} from '../test-support/combat.js'
import {save, restore} from '../worker/codec.js'

test('Rush leaves continuous fire even when running farther than one patch per timer interval', () => {
  const {match, p, q, act, tick} = arena(['trail','rush'])
  q.x = 5.3 // Between the old timer samples at 3.42 m and 7.15 m.
  act(p,1)
  act(p,2,{x:1})
  tick(12)
  act(p,null,{x:1})
  tick(10)
  assert.ok(p.x > 7)
  assert.equal(q.hp,117)
  const patches = match.zones
  for (let i=1; i<patches.length; i++) {
    assert.ok(patches[i].x - patches[i-1].x <= patches[i].r * 2)
  }
  assert.ok(patches.length <= 5, 'running should not spawn a zone every tick')
})

test('Dash extends an active trail across its path without stacking overlapping fire', () => {
  const {match, p, q, act, tick} = arena(['trail','dash'])
  q.x = 4
  q.z = 1.6 // Inside the trail, just outside the dash hitbox.
  act(p,1)
  tick()
  act(p,2)
  tick()
  assert.equal(q.hp,117)
  assert.equal(p.x,8)
  assert.ok(match.zones.length <= 5)
  q.x = 3
  q.z = 0
  tick(30)
  assert.equal(q.hp,111, 'one burn per half-second even between two patches')
  tick(60)
  assert.equal(q.hp,102, 'a crossed patch burns for exactly three seconds')
  assert.equal(p.hp,120)
})

test('A same-tick dash only burns the path when Trail was cast first', () => {
  for (const trailFirst of [true,false]) {
    const {p, q, act, tick} = arena(['trail','dash'])
    q.x = 4
    q.z = 1.6
    for (const slot of trailFirst ? [1,2] : [2,1]) act(p,slot)
    tick(3)
    assert.equal(q.hp,trailFirst ? 117 : 120)
  }
})

test('Turning into a dash leaves fire along the dash rather than a diagonal shortcut', () => {
  const {p, q, act, tick} = arena(['trail','dash'])
  act(p,1,{z:1})
  tick(8)
  q.x = 4
  q.z = p.z + 1.6
  act(p,2)
  tick()
  assert.equal(q.hp,117)
})

test('Blink, enemy Swap and portals resume the trail at the exit without burning the gap', () => {
  for (const spell of ['blink','swap','portal']) {
    const {match, p, q, act, tick} = arena(['trail','blink'], [spell], [{x:4}])
    act(p,1)
    tick()
    if (spell === 'blink') act(p,2)
    else act(q,1,{ax:-1})
    tick(16)
    assert.equal(p.x,8,spell)
    const patches = match.zones.filter(z => z.spell === 'trail')
    assert.ok(patches.some(z => z.x === 0) && patches.some(z => z.x === 8),spell)
    assert.equal(match.players[2].hp,120,spell)
  }
})

test('Resuming a moving trail from a checkpoint preserves patch positions and damage', () => {
  const {match, p, act, tick} = arena(['trail','rush'])
  act(p,1)
  act(p,2,{x:1})
  tick(6)
  match.snapshot()
  const resumed = restore(JSON.parse(JSON.stringify(save(match))))
  for (const sim of [match,resumed]) {
    for (let i=0; i<30; i++) {
      sim.input(p.id,{x:1})
      sim.step(1/30)
    }
  }
  assert.ok(match.players[1].hp < 120)
  assert.deepEqual(resumed.snapshot(),match.snapshot())
})
