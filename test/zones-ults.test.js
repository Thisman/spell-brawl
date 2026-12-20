import assert from 'node:assert/strict'
import {basic, ults} from '../client/catalog.js'
import {arena, areaAndDefense, checkCases, close} from '../test-support/combat.js'

const ultimate = id => ['dash', 'blink', 'rush', id]

// Both spells leave a fire field. A late arrival should burn without taking the blast.
function burningBlast(picks, slot, delay, damage, seconds) {
  const {match, p, q, act, tick} = arena(picks, [], [{x:16}])
  const late = match.players[2]
  act(p, slot)
  tick(delay - 1)
  assert.equal(q.hp, 120)
  tick()
  assert.equal(q.hp, 120 - damage)
  assert.ok(q.vy > 0 && q.vx > 0)
  assert.equal(late.hp, 120)
  late.x = 8
  tick()
  assert.equal(late.hp, 117)
  tick(seconds * 30 - 1)
  assert.equal(late.hp, 120 - seconds * 6)
  assert.equal(match.zones.length, 0)
}

checkCases([...areaAndDefense, ...ults], {
  veil() {
    const {match, p, q, act, tick} = arena(['veil'], ['ray'], [{x:-4, team:1}])
    act(p, 1)
    act(q, 0, {ax:-1})
    tick(20)
    assert.equal(p.hp, 120)
    assert.equal(match.players[2].hp, 114) // Projectile continued through the caster.
    tick(35)
    act(q, 1, {ax:-1})
    tick()
    assert.equal(p.hp, 106)

    const lava = arena(['veil'])
    lava.p.x = 25
    lava.act(lava.p, 1)
    lava.tick(8)
    assert.equal(lava.p.hp, 117)
  },

  ice() {
    const {match, p, q, act, tick} = arena(['ice'], [], [{x:11}])
    const outside = match.players[2]
    for (const player of match.players) act(player, null, {z:1})
    tick(10)
    act(p, 1, {d:4})
    act(q, null)
    act(outside, null)
    tick(10)
    // Both caster and foe keep sliding after releasing movement.
    assert.ok(p.vz > 4 && outside.vz < .2)
    close(q.vz, p.vz)
    tick(229)
    assert.equal(match.zones.length, 1)
    tick()
    assert.equal(match.zones.length, 0)
  },

  geyser() {
    burningBlast(['geyser'], 1, 24, 18, 3)
  },

  mine() {
    const {match, p, q, act, tick} = arena(['mine'], [], [{x:5, team:1}])
    act(p, 1, {d:5})
    tick(30)
    assert.equal(match.zones.length, 1, 'ally on the mine must not trigger it')
    assert.equal(q.hp, 120)
    act(q, null, {x:-1})
    tick(15)
    assert.equal(q.hp, 98)
    assert.ok(q.y > 0)
    assert.equal(match.players[2].hp, 120)
    assert.equal(match.zones.length, 0)
  },

  bomb() {
    const {match, p, q, act, tick} = arena(['bomb'], [], [{x:1}, {x:12}])
    act(p, 1, {d:6})
    tick(47)
    assert.equal(q.hp, 120)
    tick()
    const [, , left, outside] = match.players
    assert.deepEqual([left.hp, q.hp, outside.hp], [92, 92, 120])
    assert.ok(left.vx < 0 && q.vx > 0)
  },

  trail() {
    const {match, p, q, act, tick} = arena(['trail'])
    act(p, 1, {x:1})
    tick(15)
    assert.equal(q.hp, 120)
    for (let i = 0; i < 2; i++) {
      act(p, null, {x:1})
      tick(15)
    }
    assert.ok(p.x > q.x)
    assert.equal(q.hp, 117)
    tick(30)
    assert.equal(q.hp, 111, 'overlapping flames must not stack')
    assert.equal(p.hp, 120)
    tick(140)
    assert.equal(match.zones.length, 0)
  },

  portal() {
    const {p, q, act, tick} = arena(['portal'])
    act(p, 1)
    tick()
    assert.deepEqual([p.x, q.x], [0, 0])
    tick(15)
    assert.equal(q.x, 0, 'waiting at the exit must not cause another teleport')
    q.x = 3
    tick()
    q.x = 1
    tick()
    assert.equal(q.x, 8)
  },

  aegis() {
    const {p, q, act, tick} = arena(['aegis'], ['ray'])
    act(p, 1)
    act(q, 1, {ax:-1})
    tick()
    assert.equal(p.shield, 26 - 14)
    assert.equal(p.hp, 120)
    close(p.vx, -6 * .45)
    tick(151)
    assert.equal(p.shield, 0)
  },

  heal() {
    const {match, p, q, act, tick} = arena(['heal'], [], [{x:4, team:1}, {x:9, team:1}])
    for (const player of match.players) player.hp = 80
    act(p, 1, {d:4})
    tick(30)
    const [, , ally, outside] = match.players
    assert.deepEqual([p.hp, ally.hp, q.hp, outside.hp], [85, 85, 80, 80])
    tick(150)
    assert.deepEqual([p.hp, ally.hp, q.hp, outside.hp], [105, 105, 80, 80])
  },

  mirror() {
    const {p, q, act, tick} = arena(['mirror'])
    act(p, 1)
    act(q, 0, {ax:-1})
    tick(30)
    assert.deepEqual([p.hp, q.hp], [120, 114])
    assert.ok(q.x > 8)
    tick(46)
    act(q, 0, {ax:-1})
    tick(20)
    assert.deepEqual([p.hp, q.hp], [114, 114])
  },

  blackhole() {
    const {match, p, q, act, tick} = arena(ultimate('blackhole'), [], [{x:19}])
    q.x = 12
    act(p, 4)
    tick(119)
    assert.ok(Math.abs(q.x - 8) < .5)
    assert.equal(q.hp, 120)
    tick()
    assert.equal(q.hp, 86)
    assert.ok(q.vy > 0 && Math.abs(q.vx) > 20)
    const outside = match.players[2]
    assert.deepEqual([outside.x, outside.hp], [19, 120])
  },

  meteor() {
    burningBlast(ultimate('meteor'), 4, 51, 50, 5)
  },

  swarm() {
    const {match, p, q, act, tick} = arena(ultimate('swarm'))
    act(p, 4)
    tick()
    assert.equal(match.shots.length, 9)
    assert.ok(match.shots.some(s => s.vz > 0) && match.shots.some(s => s.vz < 0))
    tick(60)
    assert.equal(q.hp, 120 - 9 * 7, 'even the outer stars home in on the target')
    assert.equal(match.shots.length, 0)
  },

  tempest() {
    const {match, p, q, act, tick} = arena(ultimate('tempest'))
    act(p, 4, {x:1})
    tick(15)
    assert.equal(q.hp, 120)
    tick()
    assert.equal(q.hp, 115, 'the storm moves with its caster')
    assert.ok(q.vx > 0)
    tick(14)
    assert.equal(q.hp, 115)
    tick()
    assert.equal(q.hp, 110)
    tick(179)
    assert.equal(match.zones.length, 0)
  },

  quake() {
    const {match, p, q, act, tick} = arena(ultimate('quake'))
    q.x = 1
    act(p, 4)
    tick(10)
    for (const hp of [120, 104, 88]) {
      assert.equal(q.hp, hp)
      tick()
      assert.equal(q.hp, hp - 16)
      assert.ok(q.vy > 0)
      tick(29)
    }
    assert.equal(match.zones.length, 0)
  },

  sanctuary() {
    const {match, p, q, act, tick} = arena(ultimate('sanctuary'), ['ray'], [{x:3, team:1}])
    const ally = match.players[2]
    act(p, 4, {d:4})
    tick()
    act(q, 1, {ax:-1})
    act(p, 0)
    tick(15)
    assert.deepEqual([p.hp, ally.hp, q.hp], [120, 120, 114])
    tick(170)
    act(q, 1, {ax:-1})
    tick()
    assert.deepEqual([p.hp, ally.hp], [106, 106])
  },

  juggernaut() {
    const {p, act, tick} = arena(ultimate('juggernaut'))
    act(p, 4)
    tick()
    assert.equal(p.shield, 35)
    act(p, 0)
    tick()
    close(p.cd[0], basic.cd / 3)
    tick(210)
    assert.equal(p.shield, 0)
    act(p, 0)
    tick()
    close(p.cd[0], basic.cd)
  },

  solar() {
    const {match, p, q, act, tick} = arena(ultimate('solar'), [], [{x:21, z:1.9}, {x:12, z:3}])
    p.x = -20
    act(p, 4)
    tick()
    const [, , far, outside] = match.players
    assert.deepEqual([q.hp, far.hp, outside.hp], [84, 84, 120])
    assert.ok(q.vx > 30 && far.vx > 30)
  },

  shuffle() {
    const {match, p, q, act, tick} = arena(ultimate('shuffle'), [], [{x:16}, {x:17}, {x:3, team:1}])
    act(p, 4)
    act(q, 0)
    tick()
    assert.deepEqual(match.players.map(player => player.x), [8, 16, 0, 17, 3])
    assert.deepEqual(match.players.map(player => match.active(player, 'stun')), [false, true, true, false, false])
    assert.equal(q.shotCount, 0)
    tick(60)
    act(q, 0)
    tick()
    assert.equal(q.shotCount, 1)
  },

  blizzard() {
    const {match, p, q, act, tick} = arena(ultimate('blizzard'), [], [{x:19}, {x:20}])
    act(p, 4)
    act(q, null, {x:1, jump:true})
    tick(15)
    assert.deepEqual(match.players.map(player => player.hp), [120, 98, 98, 120])
    assert.deepEqual([q.x, q.y], [8, 0])
    tick(47)
    act(q, null, {x:1})
    tick()
    assert.ok(q.x > 8 && q.vx < 1, 'stun ends before the ice melts')
    assert.ok(match.active(p, 'ice'))
    tick(211)
    assert.equal(match.active(q, 'ice'), false)
  }
})
