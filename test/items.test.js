import assert from 'node:assert/strict'
import {basic, items, spells, ults} from '../client/catalog.js'
import {arena, close, checkCases} from '../test-support/combat.js'

// Compare the first frame of the same push or pull before the targets diverge.
function impulse(spell, attacker = [], defender = []) {
  const {p,q,act,tick} = arena([spell,...attacker],defender)
  act(p,1)
  tick()
  return q.vx
}

checkCases(items,{
  heart() {
    const {p,q,act,tick} = arena(['heal','heart'])
    assert.equal(p.maxHp,q.maxHp+30)
    assert.equal(p.hp,150)
    p.hp = 145
    act(p,1,{d:1})
    tick(150)
    assert.equal(p.hp,150)
  },
  boots() {
    const {match,p,q,tick} = arena(['boots'])
    for (const player of [p,q]) match.input(player.id,{z:1})
    tick(12)
    assert.ok(q.z > 0)
    close(p.z,q.z*1.18)
  },
  feather() {
    const {match,p,q,tick} = arena(['feather'])
    const jump = player => match.input(player.id,{jump:true})
    jump(p); jump(q); tick(13)
    assert.ok(p.y > 0 && p.vy < 0)
    jump(p); jump(q); tick()
    assert.ok(p.vy > 0 && q.vy < 0)
    tick(12)
    jump(p); tick()
    assert.ok(p.y > 0 && p.vy < 0, 'no third jump')
    tick(20)
    assert.equal(p.y,0)
    jump(p); tick(13)
    jump(p); tick()
    assert.ok(p.vy > 0, 'landing restores the extra jump')
  },
  watch() {
    const picks = ['rush','mirror','aegis','sanctuary']
    const {p,act,tick} = arena([...picks,'watch'])
    for (let slot=0; slot<=4; slot++) act(p,slot)
    tick()
    close(p.cd[0],basic.cd)
    picks.forEach((id,i) => {
      const skill = [...spells,...ults].find(s => s.id === id)
      close(p.cd[i+1],skill.cd*.85)
    })
  },
  glove() {
    const {p,act,tick} = arena(['rush','glove'])
    act(p,1); act(p,0); tick()
    close(p.cd[1],spells.find(s => s.id === 'rush').cd)
    close(p.cd[0],basic.cd*.75)
    tick(17)
    act(p,0); tick()
    assert.equal(p.shotCount,1)
    act(p,0); tick()
    assert.equal(p.shotCount,2)
  },
  horn() {
    const normal = impulse('ray')
    assert.ok(normal > 0)
    close(impulse('ray',['horn']),normal*1.3)
  },
  anchor() {
    const push = impulse('ray'), pull = impulse('tether')
    assert.ok(push > 0 && pull < 0)
    close(impulse('ray',[],['anchor']),push*.65)
    close(impulse('tether',[],['anchor']),pull*.65)
  },
  glass() {
    const {p,q,act,tick} = arena(['dart','glass'])
    act(p,0); act(p,1); tick(15)
    close(q.hp,120-(6+8)*1.15)
    tick(120)
    close(q.hp,120-(6+8+16)*1.15)
  },
  fang() {
    const {p,q,act,tick} = arena(['ray','chain','dash','solar','fang'],['aegis'])
    p.hp = 50
    q.hp = 13
    act(q,1); tick()
    act(p,1); tick()
    assert.equal(q.shield,12)
    assert.equal(p.hp,50, 'blocked damage does not heal')
    act(p,2); tick()
    assert.equal(q.hp,10)
    close(p.hp,50+3*.15)
    act(p,4); tick()
    assert.equal(q.hp,0)
    close(p.hp,50+(3+10)*.15) // only HP lost, excluding overkill
  },
  moss() {
    const {p,q,act,tick} = arena(['aegis','moss'],['ray','chain'])
    act(q,1,{ax:-1}); tick()
    tick(179)
    assert.equal(p.hp,106)
    tick(2)
    assert.ok(p.hp > 106)
    const before = p.hp
    tick(30)
    close(p.hp,before+1.5)
    act(p,1); act(q,1,{ax:-1}); tick(30)
    assert.equal(p.shield,12)
    close(p.hp,before+3) // absorbing the full hit keeps regeneration running
    const recovered = p.hp
    act(q,2,{ax:-1}); tick(90)
    close(p.hp,recovered-3) // the remaining shield absorbs only 12 of 15
  },
  potion() {
    const {p,q,act,tick} = arena(['potion'],['ray','chain','rush','solar'])
    p.hp = 44
    act(q,1,{ax:-1}); tick()
    assert.equal(p.hp,30, 'exactly 25% does not trigger the potion')
    act(q,2,{ax:-1}); tick()
    assert.equal(p.hp,30-15+35)
    act(q,4,{ax:-1}); tick()
    assert.equal(p.hp,14, 'only once per match')

    const tank = arena(['heart','potion'],['ray'])
    tank.p.hp = 51
    tank.act(tank.q,1,{ax:-1}); tank.tick()
    assert.equal(tank.p.hp,37+35, 'the threshold uses the increased maximum HP')
  },
  cloak() {
    const {p,q,act,tick} = arena(['cloak'],['ray'])
    act(q,1,{ax:-1}); tick()
    assert.equal(p.hp,106)
    p.z = q.z = 25
    tick(31)
    assert.equal(q.hp,108)
    close(p.hp,106-12*.6)
  },
  plate() {
    const {p,q,act,tick} = arena(['ray'],['plate'])
    act(p,1); tick()
    close(q.hp,120-14*.85)
    q.z = 25
    tick(31)
    close(q.hp,120-14*.85-12) // lava ignores armour
  },
  lens() {
    const {match,p,q,act,tick} = arena(['lens'])
    p.x = -16; q.x = 16
    act(p,0); act(q,0,{ax:-1}); tick()
    const [fast,normal] = match.shots
    close(fast.vx,-normal.vx*1.35)
    close(fast.speed*fast.left,normal.speed*normal.left*1.35)
    tick(40)
    assert.equal(p.hp,120, 'normal bolt falls short at 32 m')
    assert.equal(q.hp,114)
  },
  spark() {
    const {p,q,act,tick} = arena(['scatter','spark'])
    act(p,1,{ax:-1}); tick() // the seven pellets are not basic attacks
    const distances = []
    for (const damage of [6,6,12,6,6,12]) {
      const {x,hp} = q
      act(p,0); tick(30)
      assert.equal(q.hp,hp-damage)
      distances.push(q.x-x)
    }
    assert.ok(distances[2] > distances[1] && distances[5] > distances[4])
  },
  plume() {
    const {match,p,q,tick} = arena(['plume'])
    for (let i=0;i<30;i++) {
      for (const player of [p,q]) match.input(player.id,{z:1,jump:i===0})
      tick()
      assert.ok(q.vz > 0)
      close(p.vz,q.vz*1.35)
    }
    for (const player of [p,q]) match.input(player.id,{z:1})
    tick(15)
    close(p.vz,q.vz,.01) // speed converges after the one-second boost
  }
})
