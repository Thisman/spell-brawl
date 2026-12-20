import test from 'node:test'
import assert from 'node:assert/strict'
import {ults} from '../client/catalog.js'
import {arena, close} from '../test-support/combat.js'

// Sample the first impact, before the different impulses change the next collision.
// Centring the Black Hole on its target isolates the blast from the initial pull.
function firstImpact(id, attacker, defender) {
  const ult = ults.some(s => s.id === id)
  const picks = ult ? ['blink','rush','dash',id] : [id]
  const {match, p, q, act, tick} = arena([...picks,...attacker],defender)
  q.x = 4
  if (defender.includes('aegis')) {
    act(q,1)
    tick()
  }
  act(p,id === 'bolt' ? 0 : ult ? 4 : 1,{d:4})
  for (let i=0; i<120; i++) {
    tick()
    if (match.events.some(e => e.kind === 'hit' && e.spell === id && e.target === q.id && e.push)) {
      return {speed:Math.hypot(q.vx,q.vz),lift:q.y > 0 ? q.vy + 24/30 : 0}
    }
  }
  assert.fail('No knockback from '+id)
}

test('Basic shots, spells and ultimates share the same push and launch multipliers', () => {
  for (const id of ['bolt','dash','leap','recoil','repulse','fireball','scatter','ray','boomerang',
    'rock','frost','dart','ricochet','geyser','mine','bomb','blackhole','meteor','swarm','tempest','quake','solar']) {
    const normal = firstImpact(id,[],[])
    assert.ok(normal.speed > 0,id)
    for (const [attacker,defender,factor] of [
      [['horn'],[],1.3],
      [[],['anchor'],.65],
      [['horn'],['aegis','anchor'],1.3*.45*.65]
    ]) {
      const boosted = firstImpact(id,attacker,defender)
      close(boosted.speed,normal.speed*factor)
      close(boosted.lift,normal.lift*factor)
    }
  }
})

test('A bolt and a beam add their knockback on impact and slide farther on ice', () => {
  const slide = ice => {
    const {p, q, act, tick} = arena(['ray','ice','horn'])
    if (ice) act(p,2)
    act(p,0)
    tick(9)
    assert.equal(q.hp,120)
    act(p,1)
    tick()
    assert.equal(q.hp,120-14-6)
    close(q.vx,(3.8+6)*1.3)
    tick(15)
    return q.x-8
  }
  assert.ok(slide(true) > slide(false))
})

test('Horn leaves Hook, Tether and both vortex pulls unchanged', () => {
  for (const id of ['hook','tether','vortex','blackhole']) {
    const pull = items => {
      const ult = id === 'blackhole'
      const picks = ult ? ['blink','rush','dash',id] : [id]
      const {p, q, act, tick} = arena([...picks,...items])
      act(p,ult ? 4 : 1,{d:4})
      tick(10)
      assert.ok(q.x < 8,id)
      return [q.x,q.vx,q.vy]
    }
    assert.deepEqual(pull(['horn']),pull([]),id)
  }
})

test('Recoil adds range without cutting a Leap short or consuming another jump', () => {
  for (const gear of [[],['anchor','horn','plume']]) {
    const {match, p, q, act, tick} = arena(['leap','recoil','aegis',...gear])
    q.x = 15
    if (gear.length) act(p,3)
    act(p,1)
    tick()
    act(p,2,{ax:-1})
    tick()
    close(p.vx,8+24)
    assert.equal(match.events.filter(e => e.kind === 'jump').length,1)
    tick(27)
    assert.ok(p.y > 0)
    assert.equal(q.hp,120)
    tick()
    assert.equal(p.y,0)
    assert.ok(p.x > 14 && p.x < 16)
    assert.equal(q.hp,104)
  }
})

test('An impulse carries through a portal once, with its remaining speed and original owner', () => {
  for (const slot of [0,2]) {
    const {match, p, q, act, tick} = arena(['portal','ray','horn'],['anchor'])
    q.x = 8.5
    act(p,1,{d:10})
    tick()
    act(p,slot)
    for (let i=0; i<20 && q.hp===120; i++) tick()
    assert.ok(q.x > 8.6 && q.x < 10)
    const speed = q.vx*Math.exp(-3.6/30)
    tick()
    close(q.vx,speed)
    close(q.x,speed/30)
    assert.equal(q.lastHit,p)
    tick(8)
    assert.equal(match.events.filter(e => e.kind==='blink' && e.owner===q.id).length,1)
  }
})

test('Blink can still clear an enemy push', () => {
  const {p, q, act, tick} = arena(['ray'],['blink'])
  act(p,1)
  tick()
  assert.ok(q.vx > 0)
  act(q,1,{ax:-1})
  tick()
  assert.equal(q.vx,0)
})

test('A forced portal transfer earns lava credit, later entry keeps the actual pusher', () => {
  for (const entry of ['opening','walk','ray']) {
    const {match, p, q, act, tick} = arena(['portal'],[],[{x:12,team:1,picks:['ray']}])
    const ally = match.players[2]
    p.x = 25
    q.x = entry === 'opening' ? 16 : 14.5
    q.hp = entry === 'ray' ? 16 : 2
    act(p,1,{ax:-1,d:9})
    tick()
    if (entry === 'ray') act(ally,1)
    if (entry === 'walk') act(q,null,{x:1})
    tick(15)
    assert.equal(q.alive,false)
    const death = match.events.find(e => e.kind === 'death')
    const owner = entry === 'opening' ? p.id : entry === 'ray' ? ally.id : null
    assert.equal(death.owner,owner,entry)
    assert.equal(death.spell,entry === 'opening' ? 'portal' : entry === 'ray' ? 'ray' : null)
  }
})
