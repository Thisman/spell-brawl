import assert from 'node:assert/strict'
import {basic} from '../client/catalog.js'
import {arena, checkCases, close, combatSpells} from '../test-support/combat.js'

// Run across the incoming projectile's path so knockback cannot affect the measured speed.
function checkThreeSecondPace(match, tick, player, multiplier) {
  const run = speed => {
    match.input(player.id, {z:1})
    tick(15) // Allow time for acceleration.
    close(player.vz, speed, .02)
  }
  run(6.4 * multiplier)
  tick(55)
  run(6.4 * multiplier)
  tick(7)
  run(6.4)
}

checkCases([basic, ...combatSpells], {
  bolt() {
    const {match, p, q, act, tick} = arena([], [], [{x:12}])
    act(p, 0)
    tick(6)
    assert.equal(q.hp, 120)
    act(p, 0) // Still on cooldown.
    tick(17)
    assert.equal(q.hp, 114)
    assert.ok(q.x > 8)
    assert.equal(match.players[2].hp, 120)
  },

  dash() {
    const {match, p, q, act, tick} = arena(['dash'], [], [{x:3}, {x:4, z:3}, {x:10}])
    act(p, 1, {d:2})
    tick()
    assert.equal(p.x, 8)
    assert.deepEqual(match.players.map(a => a.hp), [120, 110, 110, 120, 120])
    assert.ok(q.x > 8 && match.players[2].x > 3)
  },

  blink() {
    for (const [d, expected] of [[5, 5], [20, 11]]) {
      const {p, q, act, tick} = arena(['blink'])
      act(p, 1, {d})
      tick()
      assert.equal(p.x, expected)
      assert.equal(q.hp, 120)
    }
  },

  rewind() {
    const {p, act, tick} = arena(['rewind', 'blink'])
    p.hp = 90
    act(p, 1)
    tick()
    act(p, 2)
    tick(118)
    assert.equal(p.x, 8)
    assert.equal(p.hp, 90)
    tick()
    assert.equal(p.x, 0)
    assert.equal(p.hp, 102)
  },

  leap() {
    const {match, p, q, act, tick} = arena(['leap'], [], [{x:5}])
    act(p, 1, {d:16})
    tick(29)
    assert.ok(p.y > 0)
    assert.equal(q.hp, 120)
    tick()
    close(p.x, 10)
    assert.equal(p.y, 0)
    assert.equal(q.hp, 104)
    assert.ok(q.y > 0 && q.vx < 0)
    assert.equal(match.players[2].hp, 120)
  },

  rush() {
    const {match, p, q, act, tick} = arena(['rush'], ['frost'])
    act(q, 1, {ax:-1})
    tick(12)
    assert.equal(p.hp, 108)
    act(p, 1)
    checkThreeSecondPace(match, tick, p, 1.75) // Full haste despite the frost hit.
  },

  recoil() {
    const {p, q, act, tick} = arena(['recoil'])
    act(p, 1)
    tick()
    assert.ok(p.x < 0 && p.y > 0)
    assert.equal(q.hp, 120)
    tick(10)
    assert.equal(q.hp, 102)
    assert.ok(q.x > 8)
    assert.equal(p.hp, 120)
  },

  hook() {
    const {match, p, q, act, tick} = arena(['hook'], [], [{x:12}])
    act(p, 1)
    tick(9)
    assert.equal(q.hp, 110)
    assert.ok(q.x < 8 && q.y > 0 && match.active(q, 'root'))
    tick(25)
    assert.ok(q.x > 0 && q.x < 3)
    assert.equal(match.players[2].hp, 120)

    const far = arena(['hook'])
    far.p.x = -20
    far.act(far.p, 1)
    far.tick(30)
    assert.equal(far.q.hp, 120)
  },

  swap() {
    const {match, p, q, act, tick} = arena(['swap'], [], [{x:14}])
    p.x = -13
    act(p, 1)
    tick()
    assert.equal(p.cd[1], 0) // No target within 19 m.
    p.x = 0
    act(p, 1)
    tick()
    assert.deepEqual([p.x, q.x, match.players[2].x], [8, 0, 14])
  },

  tether() {
    const {p, q, act, tick} = arena(['tether', 'blink'], ['blink'])
    q.x = 5
    act(p, 1)
    tick(10)
    assert.equal(q.x, 5)
    act(p, 2, {ax:-1})
    tick(30)
    assert.ok(q.x < 0)
    tick(111)
    const before = q.x
    act(q, 1, {d:11})
    tick(15)
    close(q.x, before + 11) // Link expired after 5 s.
  },

  repulse() {
    const {match, p, q, act, tick} = arena(['repulse'], [], [{x:-5}, {x:7}])
    q.x = 6
    act(p, 1)
    tick()
    assert.deepEqual(match.players.map(a => a.hp), [120, 108, 108, 120])
    assert.ok(q.vx > 0 && match.players[2].vx < 0)
  },

  vortex() {
    const {match, p, q, act, tick} = arena(['vortex'], [], [{x:-1}, {x:11}])
    act(p, 1, {d:4})
    tick(10)
    assert.ok(q.x < 8 && match.players[2].x > -1)
    assert.equal(match.players[3].x, 11)
    assert.equal(p.x, 0)
    tick(80)
    assert.equal(match.zones.length, 0)
    assert.equal(q.hp, 120)
  },

  rootfield() {
    const {match, p, q, act, tick} = arena(['rootfield'])
    act(p, 1)
    act(q, 0, {ax:-1, x:-1, jump:true})
    tick(12)
    assert.equal(q.hp, 111)
    assert.equal(q.x, 8)
    assert.equal(q.y, 0)
    assert.equal(p.hp, 114) // A rooted player can still shoot.
    tick(40)
    match.input(q.id, {x:-1, jump:true})
    tick()
    assert.ok(q.x < 8 && q.y > 0)
  },

  mute() {
    const {p, q, act, tick} = arena(['mute'], ['blink'])
    q.x = 6
    act(p, 1)
    act(q, 1)
    act(q, 0, {ax:-1})
    tick(10)
    assert.equal(q.x, 6)
    assert.equal(q.cd[1], 0)
    assert.equal(p.hp, 114)
    tick(81)
    act(q, 1)
    tick()
    assert.equal(q.x, 14)
  },

  fireball() {
    // Test both detonation paths, hitting a second enemy off the flight line.
    for (const contact of [true, false]) {
      const {match, p, q, act, tick} = arena(['fireball'], [], [{x:8, z:2}, {x:8, z:4}])
      if (!contact) q.z = -2
      act(p, 1, {d:contact ? 20 : 8})
      tick(15)
      assert.deepEqual(match.players.map(a => a.hp), [120, 102, 102, 120])
      assert.ok(match.players[2].vz > 0)
    }
  },

  scatter() {
    const {p, q, act, tick} = arena(['scatter'])
    q.x = 1
    act(p, 1)
    tick()
    assert.equal(q.hp, 120 - 7 * 6)
    assert.ok(q.vx > 0)
    const fan = arena(['scatter'], [], [{x:8, z:4}, {x:8, z:-4}, {x:15, z:2.4}])
    fan.act(fan.p, 1)
    fan.tick(25)
    assert.deepEqual(fan.match.players.map(a => a.hp), [120, 114, 114, 114, 120])
  },

  ray() {
    const {match, p, act, tick} = arena(['ray'], [], [{x:18}, {x:20}, {x:-14}, {x:0, z:2}])
    p.x = -12
    act(p, 1)
    tick()
    assert.deepEqual(match.players.map(a => a.hp), [120, 106, 106, 120, 120, 120])
  },

  chain() {
    const {match, p, act, tick} = arena(['chain'], [], [5, 10, 15, 20].map(z => ({x:8, z})))
    act(p, 1)
    tick()
    assert.deepEqual(match.players.map(a => a.hp), [120, 105, 105, 105, 105, 120])

    const gap = arena(['chain'], [], [{x:8, z:8}, {x:8, z:17}])
    gap.act(gap.p, 1)
    gap.tick()
    assert.deepEqual(gap.match.players.map(a => a.hp), [120, 105, 105, 120])
  },

  boomerang() {
    const {match, p, q, act, tick} = arena(['boomerang'])
    act(p, 1)
    tick(25)
    assert.equal(q.hp, 108)
    assert.ok(q.vx > 0)
    tick(35)
    assert.equal(q.hp, 96)
    assert.ok(q.vx < 0)
    assert.equal(match.shots.length, 0)
  },

  rock() {
    const {match, p, q, act, tick} = arena(['rock'], [], [{x:13, z:1.5}, {x:8, z:3}])
    act(p, 1)
    tick(45)
    assert.deepEqual(match.players.map(a => a.hp), [120, 100, 100, 120])
    assert.ok(q.x > 13 && match.players[2].x > 16)
  },

  frost() {
    const {match, p, q, act, tick} = arena(['frost'])
    act(p, 1)
    tick(12)
    assert.equal(q.hp, 108)
    checkThreeSecondPace(match, tick, q, .45)
  },

  dart() {
    const {p, q, act, tick} = arena(['dart'])
    act(p, 1)
    tick(8)
    assert.equal(q.hp, 112)
    for (let i = 1; i <= 4; i++) {
      tick(29)
      assert.equal(q.hp, 112 - (i - 1) * 4)
      tick()
      assert.equal(q.hp, 112 - i * 4)
    }
    tick(30)
    assert.equal(q.hp, 96)
  },

  ricochet() {
    const {p, q, act, tick} = arena(['ricochet'])
    act(p, 1)
    tick(20)
    assert.equal(q.hp, 108)
    assert.ok(q.vx > 0)
    tick(35)
    assert.equal(q.hp, 96)
    assert.ok(q.vx < 0)
    // A grazing shot travels far enough to reach the bounce cap.
    const edge = arena(['ricochet'])
    edge.p.z = 23
    edge.act(edge.p, 1)
    edge.tick(180)
    assert.equal(edge.match.events.filter(e => e.kind === 'burst' && e.spell === 'ricochet').length, 4)
  }
})
