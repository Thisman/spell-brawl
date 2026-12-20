import {DEFAULT_MAP, islandDistance, islandSpawn, resolvePillars, wallRange, steerMap} from './maps.js'
import { basic, spells, ults } from './card-data.js'
import ru from './locales/network.ru.js'
import { normalizeOutfit } from './outfit.js'

const skills = Object.fromEntries([basic, ...spells, ...ults].map(s => [s.id, s]))
const TAU = Math.PI * 2
const boomerangRange = 17
const clamp = (x, lo, hi) => Math.min(hi, Math.max(lo, x))
const gap = (a, b) => Math.hypot(a.x - b.x, a.z - b.z)
const clean = v => typeof v === 'number' && Number.isFinite(v) ? clamp(v, -100, 100) : 0
const round = v => Math.round(v * 100) / 100
const pos = p => ({ x: round(p.x), y: round(p.y || 0), z: round(p.z) })
const other = p => ({ x2: round(p.x), y2: round(p.y || 0), z2: round(p.z) })
const direction = (x, z) => {
  const len = Math.hypot(x, z)
  return len < 1e-6 ? [0, 0] : [x / len, z / len]
}
const aliveStatus = ['haste', 'slow', 'phase', 'ice', 'stun', 'silence', 'root', 'reflect', 'rage']
const has = (p, id) => p.picks.includes(id)
const hostile = (a, b) => a !== b && (!a.team || a.team !== b.team)
const color = spell => skills[spell].color
const edgeColor = '#ff465d'

// Time is measured exclusively by server ticks. No client can supply positions,
// damage, cooldowns or timestamps. Bots and humans use the same action path.
export class Match {
  constructor(players, mode = 'ffa', random = Math.random, map = DEFAULT_MAP) {
    this.map = map
    this.mode = mode
    this.random = random
    this.time = 0
    this.radius = 24
    this.serial = 0
    this.winner = null
    this.shots = []
    this.zones = []
    this.events = []
    this.players = players.map((player, index) => {
      const {id, name, skin, team, bot, picks} = player
      let angle = TAU * index / players.length
      if (mode === 'teams') {
        const teammates = players.filter(q => q.team === team)
        angle = (team === 1 ? 0 : Math.PI) + (teammates.indexOf(player) - (teammates.length - 1) / 2) * .46
      }
      const hp = picks.includes('heart') ? 150 : 120
      let x = Math.sin(angle)*17, z = Math.cos(angle)*17
      if (map === 'isles') {
        const mates = mode === 'teams' ? players.filter(q => q.team === team) : players
        const spawn = islandSpawn(mates.indexOf(player), mates.length, mode === 'teams' ? team : 0)
        x = spawn.x; z = spawn.z
      }
      const [ax,az] = direction(-x,-z)
      return {
        id, name, skin, outfit:normalizeOutfit(player.outfit), team: mode === 'teams' ? team : 0, bot, picks, hp, maxHp: hp,
        x, z, y: 0, ax, az, alive: true, kills: 0,
        vx: 0, vz: 0, vy: 0, walkX: 0, walkZ: 0, pushX: 0, pushZ: 0,
        cd: [0, 0, 0, 0, 0], shield: 0, shotCount: 0, lastDamage: 0,
        moveX: 0, moveZ: 0, lastInput: 0, jump: false, jumped: 0, casts: new Map(),
        buffs: Object.create(null), ai: {think: random() * .42, cast: 1.8 + random() * 2.4, ultimate: 18 + random() * 15}
      }
    })
  }

  input(id, input) {
    const p = this.players.find(q => q.id === id)
    if (!p || p.bot || !p.alive || this.winner || !input) return
    this.control(p, input)
  }

  control(p, { x, z, ax, az, d, jump, cast, seq }) {
    x = clean(x); z = clean(z)
    const len = Math.max(1, Math.hypot(x, z))
    p.moveX = x / len; p.moveZ = z / len
    const [dx, dz] = direction(clean(ax), clean(az))
    if (dx || dz) { p.ax = dx; p.az = dz }
    p.lastInput = this.time
    if (jump) { p.jump = true; p.jumpSeq = seq }
    if (Number.isInteger(cast) && cast >= 0 && cast <= 4) {
      p.casts.set(cast, {seq, ax: p.ax, az: p.az, d: clamp(clean(d) || 14, 1, 36)})
    }
  }

  setBot(id, on) {
    const p = this.players.find(q => q.id === id)
    if (!p) return
    p.bot = !!on
    p.casts.clear()
    p.moveX = p.moveZ = 0
    p.jump = false
    p.ai.think = 0
  }

  remove(id) {
    const p = this.players.find(q => q.id === id)
    if (p?.alive && !this.winner) {
      this.kill(p, null)
      this.checkWinner()
    }
  }

  checkWinner() {
    const alive = this.players.filter(p => p.alive)
    // Keep legacy snapshot names stable. The UI renders team and draw labels locally.
    if (!alive.length) this.winner = {id:null, team:0, name:ru['results.draw']}
    else if (this.mode === 'teams' && alive.every(p => p.team === alive[0].team)) {
      const team = alive[0].team
      this.winner = {id:null, team, name:ru[team === 1 ? 'team.blue' : 'team.red']}
    } else if (this.mode === 'ffa' && alive.length === 1) {
      this.winner = {id:alive[0].id, team:0, name:alive[0].name}
    }
  }

  // Events are drained by snapshot once per broadcast, not once per socket.
  emit(kind, point, tint, data = {}) {
    const event = {kind, ...pos(point), color:tint, ...data}
    if (this.actionSeq && ['cast','beam','blink','burst','shoot'].includes(kind)) event.seq = this.actionSeq
    this.events.push(event)
  }
  line(p, q, spell, kind = 'beam') {
    this.emit(kind, {...p, y:(p.y || 0) + 1}, color(spell), {owner:p.id, spell, ...other({...q, y:(q.y || 0) + 1})})
  }
  burst(p, spell, at, r) {
    this.emit('burst', at, color(spell), {r, owner:p.id, spell})
  }
  // Distinguish each bolt in a volley independently of world serials. The
  // same input produces the same key during remote preview and confirmation.
  origin(){
    if(this.actionSeq)return 'a'+this.actionSeq+'.'+this.child++
    if(this.source)return this.source+'.child'
  }
  zone(p, spell, kind, at, r, duration, params = {}) {
    const zone = {id:++this.serial, origin:this.origin()||'z'+this.serial, owner:p, spell, kind, x:at.x, z:at.z, r, duration,
      left:duration, next:this.time, color:color(spell), ...params}
    this.zones.push(zone)
    return zone
  }
  leaveTrail(p, corner = false) {
    if (!this.active(p,'trail')) return
    // Keep the normal cadence at walking speed, fill longer runs and dashes.
    // A fresh trail or a teleport starts at the player's current position.
    const dx = p.nextTrail ? p.x - (p.trailX ?? p.x) : 0
    const dz = p.nextTrail ? p.z - (p.trailZ ?? p.z) : 0
    const distance = Math.hypot(dx,dz), radius = 1.65, spacing = 2.2
    // Sample the turn before a dash so the trail doesn't cut across the corner.
    if (this.time < p.nextTrail && distance < (corner ? spacing/2 : spacing)) return
    // At 1.5 spacings (one patch diameter) we round up to two patches.
    const count = Math.max(1,Math.round(distance / spacing))
    for (let i=0; i<count; i++) {
      this.zone(p,'trail','fire',{x:p.x - dx*i/count, z:p.z - dz*i/count},radius,3)
    }
    p.trailX = p.x; p.trailZ = p.z
    p.nextTrail = this.time + .32
  }
  buff(p, status, seconds) {
    p.buffs[status] = Math.max(p.buffs[status] || 0, this.time + seconds)
  }
  active(p, status) {
    // Tick accumulation must not extend an effect by a frame at its deadline.
    return p.buffs[status] > this.time + 1e-6
  }
  health(p, amount, show = false) {
    if (!p.alive || p.hp >= p.maxHp) return
    const heal = Math.min(amount, p.maxHp - p.hp)
    p.hp += heal
    p.healed = (p.healed||0)+heal
    if (show) this.emit('heal', p, '#76ff96', {owner:p.id, amount:Math.round(heal), applied:heal})
  }
  kill(q, p) {
    // Match.preview is set only by client-side extrapolation. Death, score
    // and end-of-round are authoritative, even if a pending shot is lethal.
    if(this.preview){q.hp=1;return}
    q.alive = false
    q.hp = 0
    q.vx = q.vz = q.vy = 0
    if (p && p !== q) p.kills++
    this.emit('death', q, p ? '#ffb058' : edgeColor, {owner:p?.id ?? null, target:q.id, spell:p?q.creditSpell:null})
  }

  // Basic attacks and spells use the same impulse. Horn amplifies outgoing
  // knockback only. Resistance applies to enemy pushes and pulls, never recoil.
  shove(p, q, kind, x, z, lift = 0) {
    const power = kind === 'push' && has(p,'horn') ? 1.3 : 1
    const scale = p === q ? 1 : power * (has(q,'anchor') ? .65 : 1) * (q.shield > 0 ? .45 : 1)
    q.pushX += x * scale
    q.pushZ += z * scale
    if (lift > 0) q.vy = Math.max(q.vy,lift * scale)
  }
  // Lava can finish a player after a hit, a pull or a forced teleport.
  credit(p, q, spell) {
    q.lastHit = p
    q.creditSpell = spell
    q.creditUntil = this.time + 5
  }
  hit(p, q, spell, damage, dx = 0, dz = 0, force = 0, lift = 0) {
    if (!q.alive || (p && (!hostile(p, q) || this.active(q, 'phase')))) return false
    let blocked=0
    if (p) {
      if (force || lift) this.shove(p,q,'push',dx*force,dz*force,lift)
      damage *= (has(p,'glass') ? 1.15 : 1) * (has(q,'plate') ? .85 : 1)
      blocked = Math.min(q.shield, damage)
      damage -= blocked
      q.shield -= blocked
      this.credit(p,q,spell)
    }
    const applied=Math.min(q.hp,damage)
    if (applied > 0) {
      q.lastDamage = this.time
      if (p && has(p,'fang')) this.health(p, applied * .15)
    }
    q.hp -= damage
    // Replayed hazards keep their ordinal even if a contact shifts by a tick.
    const strike=this.source||(this.actionSeq?'instant'+this.actionSeq:
      !p?'lava'+(q.lavaOrdinal=(q.lavaOrdinal||0)+1):
      spell==='dart'?'dot'+(q.dotOrdinal=(q.dotOrdinal||0)+1):
      'tick'+(q.hitOrdinal=(q.hitOrdinal||0)+1))
    this.emit('hit', q, p ? color(spell) : edgeColor,
      {owner:p?.id ?? null, target:q.id, damage:Math.round(damage),strike,spell,applied,blocked,push:!!(force||lift||spell==='hook')})
    if (q.hp <= 0) this.kill(q, p || (q.creditUntil > this.time ? q.lastHit : null))
    else if (q.hp < q.maxHp * .25 && has(q,'potion') && !q.usedPotion) {
      q.usedPotion = true
      this.health(q, 35, true)
    }
    return true
  }
  enemies(p, at, r) {
    return this.players.filter(q => q.alive && hostile(p,q) && gap(at,q) <= r && !this.active(q,'phase'))
  }
  along(p, ax, az, range, width) {
    if (this.map === 'ruins') range = wallRange(p,ax,az,range)
    const ahead = q => (q.x - p.x) * ax + (q.z - p.z) * az
    return this.enemies(p,p,range + .5)
      .filter(q => ahead(q) >= 0 && Math.abs((q.x - p.x)*az - (q.z - p.z)*ax) < width + .55)
      .sort((a,b) => ahead(a) - ahead(b))
  }
  blast(p, spell, at, r, damage, force, lift = 0) {
    this.burst(p, spell, at, r)
    for (const q of this.enemies(p,at,r + .35)) {
      const [dx,dz] = direction(q.x - at.x, q.z - at.z)
      this.hit(p,q,spell,damage,dx || (!dz ? p.ax : 0),dz || (!dx ? p.az : 0),force,lift)
    }
  }
  teleport(p, at, spell) {
    this.line(p, at, spell, 'blink')
    if (this.active(p,'trail')) p.nextTrail = 0
    p.x = at.x; p.z = at.z
    if (this.map === 'ruins') resolvePillars(p)
    p.walkX = p.walkZ = 0
    // A gate passes on the existing impulse without applying modifiers twice.
    if (spell !== 'portal') p.pushX = p.pushZ = 0
  }
  shoot(p, spell, kind, ax, az, speed, range, r, damage, force, params = {}) {
    if ((kind === 'bolt' || kind === 'scatter') && has(p,'lens')) {
      speed *= 1.35
      range *= 1.35
    }
    // Input numbers are per player. Keep the original shooter's seat in the
    // key so a stolen projectile cannot alias the reflector's own volley.
    const id = ++this.serial, action = this.origin()
    const origin = action ? action + '.' + this.players.indexOf(p) : 's'+id
    this.shots.push({id, origin, owner:p, kind, spell, color:color(spell),
      x:p.x, y:1.04 + p.y, z:p.z, vx:ax*speed, vz:az*speed, speed, r, damage, force,
      left:range/speed, hits:new Map(), ...params})
  }

  canJump(p, leap = false) {
    if (this.active(p,'stun') || this.active(p,'root')) return false
    // The spell has its own cooldown and can start in mid-air.
    return leap || p.y <= 0 || (has(p,'feather') && p.jumped < 2)
  }
  startJump(p, seq, leap = false) {
    p.jump = false // Space and Leap in one tick spend just one jump.
    p.jumped = p.y <= 0 ? 1 : 2
    p.vy = leap ? 12 : 9.5
    if (leap) {
      p.y = 0
      p.leap = 'aimed'
    } else if (p.leap) {
      // Feather restores steering but keeps the landing strike armed.
      p.leap = 'steered'
    }
    this.emit('jump',p,'#ffe9cc',{owner:p.id,seq})
    if (has(p,'plume')) this.buff(p,'boost',1)
  }

  cast(p, slot, {ax, az, d}) {
    if (p.cd[slot] > 1e-6 || this.active(p,'stun') || (slot && this.active(p,'silence'))) return
    const id = slot ? p.picks[slot - 1] : 'bolt'
    if (!skills[id]) return
    if (id === 'leap' && !this.canJump(p,true)) return
    const offset = n => ({x:p.x + ax * n, z:p.z + az * n})
    const aim = (limit = 24) => offset(Math.min(limit,d))
    let target, group
    if (['swap','tether','chain'].includes(id)) {
      target = this.along(p,ax,az,id === 'chain' ? 23 : 19,1.3)[0]
      if (!target) return
    }
    if (id === 'shuffle') {
      group = [p,...this.enemies(p,p,16)]
      if (group.length === 1) return
    }
    const rageFactor = 1/3
    p.cd[slot] = slot ? skills[id].cd * (has(p,'watch') ? .85 : 1)
      : basic.cd * (has(p,'glove') ? .75 : 1) * (this.active(p,'rage') ? rageFactor : 1)
    if (slot) this.emit('cast',p,color(id),{owner:p.id,spell:id})

    switch (id) {
      case 'bolt': {
        if (!p.bot) this.emit('shoot',p,color(id),{owner:p.id,spell:id})
        const bonus = (++p.shotCount % 3 === 0 && has(p,'spark')) ? 2 : 1
        this.shoot(p,id,'bolt',ax,az,23,28,.26*bonus,6*bonus,3.8*bonus)
        break
      }
      case 'dash': {
        const dest = offset(this.map === 'ruins' ? wallRange(p,ax,az,8,.53) : 8)
        for (const q of this.along(p,ax,az,8,1)) this.hit(p,q,id,10,ax,az,17,5)
        this.line(p,dest,id)
        this.leaveTrail(p,true)
        p.x = dest.x; p.z = dest.z
        this.leaveTrail(p)
        p.pushX = p.pushZ = 0
        break
      }
      case 'blink': this.teleport(p,aim(11),id); break
      case 'rewind': this.zone(p,id,'marker',p,1.4,4); break
      case 'leap':
        this.startJump(p,this.actionSeq,true)
        p.walkX = ax * Math.min(d,10); p.walkZ = az * Math.min(d,10)
        p.pushX = p.pushZ = 0
        break
      case 'rush': this.buff(p,'haste',3); break
      case 'veil': this.buff(p,'phase',1.8); break
      case 'recoil':
        this.shoot(p,id,'rocket',ax,az,26,27,.56,18,16)
        this.shove(p,p,'recoil',-ax*24,-az*24,6)
        break
      case 'hook': this.shoot(p,id,'hook',ax,az,31,26,.55,10,0); break
      case 'swap':
      case 'shuffle': {
        if (id === 'swap') group = [p,target]
        const spots = group.map(q => ({x:q.x,z:q.z}))
        group.forEach((q,i) => {
          this.teleport(q,spots[(i+1) % spots.length],id)
          if (q === p) return
          this.credit(p,q,id)
          if (id === 'shuffle') this.buff(q,'stun',2)
        })
        break
      }
      case 'tether': this.zone(p,id,'link',p,0,5,{target}); break
      case 'repulse': this.blast(p,id,p,6,12,31,7); break
      case 'vortex': this.zone(p,id,'vortex',aim(),6,3); break
      case 'rootfield':
        this.burst(p,id,aim(),3.6)
        for (const q of this.enemies(p,aim(),3.6)) {
          this.buff(q,'root',1.7)
          this.hit(p,q,id,9)
        }
        break
      case 'mute':
        this.burst(p,id,p,7)
        for (const q of this.enemies(p,p,7)) this.buff(q,'silence',3)
        break
      case 'fireball': this.shoot(p,id,id,ax,az,18,Math.min(26,d),.54,18,13); break
      case 'scatter':
      case 'swarm': {
        const ultimate = id === 'swarm'
        const n = ultimate ? 4 : 3
        for (let i=-n; i<=n; ++i) {
          const a = i * (ultimate ? .45 : .16)
          const dx = ax*Math.cos(a) - az*Math.sin(a), dz = ax*Math.sin(a) + az*Math.cos(a)
          this.shoot(p,id,id,dx,dz,ultimate ? 14 : 22,ultimate ? 42 : 13,.25,ultimate ? 7 : 6,4)
        }
        break
      }
      case 'ray':
      case 'solar': {
        const solar = id === 'solar', max = solar ? 56 : 30
        const range = this.map === 'ruins' ? wallRange(p,ax,az,max) : max
        this.line(p,offset(range),id)
        for (const q of this.along(p,ax,az,range,solar ? 2 : .5)) this.hit(p,q,id,solar ? 36 : 14,ax,az,solar ? 34 : 6,solar ? 7 : 0)
        break
      }
      case 'chain': {
        const visited = new Set()
        let from = p
        while (target && visited.size < 4) {
          this.line(from,target,id)
          this.hit(p,target,id,15)
          visited.add(target)
          from = target
          target = this.enemies(p,from,8).filter(q => !visited.has(q)).sort((a,b) => gap(a,from) - gap(b,from))[0]
        }
        break
      }
      case 'boomerang': this.shoot(p,id,id,ax,az,19,boomerangRange,.59,12,7); break
      case 'rock': this.shoot(p,id,'boulder',ax,az,11,26,1.28,20,25); break
      case 'frost': this.shoot(p,id,id,ax,az,22,25,.45,12,5); break
      case 'dart': this.shoot(p,id,id,ax,az,30,27,.35,8,2); break
      case 'ricochet': this.shoot(p,id,id,ax,az,24,142,.56,12,8,{bounces:4}); break
      case 'ice': this.zone(p,id,'ice',aim(),6,8); break
      case 'geyser': this.zone(p,id,id,aim(),3.4,.8); break
      case 'mine': this.zone(p,id,id,aim(10),1.6,18); break
      case 'bomb': this.zone(p,id,id,aim(),5,1.6); break
      case 'trail': this.buff(p,'trail',4); p.nextTrail = 0; break
      case 'portal': {
        const end = offset(clamp(d,5,21))
        this.zone(p,id,id,p,1.4,7,{x2:end.x,z2:end.z,inside:new Set([p])})
        break
      }
      case 'aegis':
      case 'juggernaut': {
        const berserk = id === 'juggernaut'
        if (berserk) {
          // A bolt fired just before rage keeps its progress at the new rate.
          if (!this.active(p,'rage')) p.cd[0] *= rageFactor
          this.buff(p,'rage',7)
        }
        p.shield = Math.max(p.shield,berserk ? 35 : 26)
        this.buff(p,'shield',berserk ? 7 : 5)
        break
      }
      case 'heal': this.zone(p,id,id,aim(12),4.8,5); break
      case 'mirror': this.buff(p,'reflect',2.5); break
      case 'blackhole': this.zone(p,id,'vortex',aim(),10,4); break
      case 'meteor': this.zone(p,id,id,aim(30),7,1.7); break
      case 'tempest': this.zone(p,id,'storm',p,6,7); break
      case 'quake':
        for (let i=0; i<3; ++i) this.zone(p,id,id,p,8,.35+i)
        break
      case 'sanctuary': this.zone(p,id,'shield',p,5,6); break
      case 'blizzard': {
        const point = aim()
        this.zone(p,id,'ice',point,11,9)
        for (const q of this.enemies(p,point,11)) {
          this.hit(p,q,id,22)
          this.buff(q,'stun',2)
        }
        break
      }
    }
  }

  advanceShot(s, dt) {
    const {owner:p, kind, spell, speed} = s
    if (kind === 'swarm' || s.returning) {
      const target = s.returning ? p : this.enemies(p,s,25).sort((a,b) => gap(a,s) - gap(b,s))[0]
      if (target) {
        if (s.returning && gap(p,s) < .9) return false
        const current = Math.atan2(s.vz,s.vx)
        const desired = Math.atan2(target.z - s.z,target.x - s.x)
        const delta = Math.atan2(Math.sin(desired-current),Math.cos(desired-current))
        const next = current + (s.returning ? delta : clamp(delta,-4*dt,4*dt))
        s.vx = Math.cos(next)*speed; s.vz = Math.sin(next)*speed
      }
    }
    let distance = Math.min(dt,s.left)
    if (this.map === 'ruins') {
      const travel = wallRange(s,s.vx/speed,s.vz/speed,distance*speed,s.r*.7)
      if (travel < distance*speed) {
        distance = travel/speed
        s.left = 0
        if (kind !== 'fireball') this.burst(p,spell,{x:s.x+s.vx*distance,y:s.y,z:s.z+s.vz*distance},.85)
      }
    }
    const sx = s.x, sz = s.z
    s.x += s.vx * distance; s.z += s.vz * distance
    s.y += (1.04 - s.y) * Math.min(1,dt*6)
    s.left -= dt
    if (kind === 'ricochet' && Math.hypot(s.x,s.z) > this.radius && s.bounces && this.radius > 1) {
      const [nx,nz] = direction(s.x,s.z)
      const into = nx*s.vx + nz*s.vz
      if (into > 0) {
        s.x = nx * this.radius; s.z = nz * this.radius
        s.vx -= 2*into*nx; s.vz -= 2*into*nz
        s.bounces--
        this.burst(p,spell,s,1)
      }
    }
    for (const q of this.players) {
      if (!q.alive || !hostile(p,q) || s.hits.get(q) > this.time) continue
      if (q.y > s.y + s.r || q.y + 1.8 < s.y - s.r) continue
      // Test the swept segment so that faster attacks cannot skip over a target.
      const k = clamp(((q.x-sx)*s.vx + (q.z-sz)*s.vz) / (speed*speed),0,distance)
      if (Math.hypot(q.x-sx-k*s.vx,q.z-sz-k*s.vz) > .55 + s.r) continue
      if (this.active(q,'reflect')) {
        this.burst(q,'mirror',s,1.5)
        // A returning boomerang is already heading towards its former owner.
        if (!s.returning) { s.vx *= -1; s.vz *= -1 }
        if (kind === 'boomerang') {
          s.returning = false
          s.left = boomerangRange/speed
        } else s.left = Math.max(s.left,1)
        s.owner = q
        s.hits.clear()
        return true
      }
      if (this.active(q,'phase')) continue
      if (kind === 'fireball') { s.left = 0; break }
      // Like a knockback, the pull uses the shield strength before this hit.
      if (kind === 'hook') {
        this.line(p,q,spell)
        const d = gap(p,q), scale = Math.max(0,d-1.6) * 3.45 / Math.max(d,.01)
        q.pushX = q.pushZ = 0
        this.shove(p,q,'pull',(p.x-q.x)*scale,(p.z-q.z)*scale,3)
        this.buff(q,'root',.48)
      }
      this.hit(p,q,spell,s.damage,s.vx/speed,s.vz/speed,s.force,kind === 'boulder' ? 6 : 0)
      if (kind === 'frost') this.buff(q,'slow',3)
      else if (kind === 'dart') q.poison = {owner:p, left:4, next:this.time+1}
      if (!['boomerang','boulder','ricochet'].includes(kind)) return false
      s.hits.set(q,kind === 'ricochet' ? this.time + .5 : Infinity)
    }
    if (s.left > 1e-6) return true
    if (kind === 'fireball') this.blast(p,spell,s,3,s.damage,s.force,4)
    if (kind === 'boomerang' && !s.returning) {
      s.returning = true; s.left = 2.3; s.hits.clear()
      return true
    }
    return false
  }

  advanceZone(z,dt) {
    const {owner:p, target, kind, spell, r} = z
    // Child zones first run on the next frame. Count pulses from that frame.
    const opening = z.left === z.duration
    if (opening) z.next = this.time
    const pulse = z.next <= this.time + 1e-6
    if (pulse) z.next += .5
    z.left -= dt
    if (kind === 'link' || kind === 'storm' || kind === 'quake') {
      if (!p.alive) return false
      z.x = p.x; z.z = p.z
    }
    switch (kind) {
      case 'link': {
        if (!target.alive) return false
        const d = gap(p,target)
        if (d > 5 && !this.active(target,'phase')) {
          const gain = dt * Math.min(11 * (d-5),115)/d
          this.shove(p,target,'pull',(p.x-target.x)*gain,(p.z-target.z)*gain)
          this.credit(p,target,spell)
        }
        break
      }
      case 'storm':
        if (pulse) this.blast(p,spell,z,r,5,4)
        break
      case 'shield':
      case 'heal':
      case 'ice':
        for (const q of this.players) {
          if (!q.alive || gap(q,z) > r) continue
          if (kind === 'ice' && q.y < .08) this.buff(q,'ice',.08)
          else if (!hostile(p,q)) {
            if (kind === 'shield') this.buff(q,'phase',.08)
            if (kind === 'heal' && pulse) this.health(q,2.5,true)
          }
        }
        break
      case 'portal': {
        const far = {x:z.x2,z:z.z2}
        for (const q of this.players) {
          if (!q.alive) continue
          const end = gap(q,z) <= r ? far : gap(q,far) <= r ? z : null
          // Trigger only on entry. A stationary player at the exit should not
          // bounce endlessly between the two gates or another nearby pair.
          if (!end) { z.inside.delete(q); continue }
          if (!z.inside.has(q) && !this.active(q,'portalLock')) {
            this.teleport(q,end,spell)
            // Opening a gate under an enemy forces a transfer just like Swap.
            // Later entries keep any existing credit, e.g. for a push into it.
            if (opening && hostile(p,q) && !this.active(q,'phase')) this.credit(p,q,spell)
            this.buff(q,'portalLock',.2)
          }
          z.inside.add(q)
        }
        break
      }
      case 'vortex':
        for (const q of this.enemies(p,z,r)) {
          const d = Math.max(gap(q,z),1)
          const strength = spell === 'blackhole' ? 62 : 34
          this.shove(p,q,'pull',(z.x-q.x)*dt*strength/d,(z.z-q.z)*dt*strength/d)
          this.credit(p,q,spell)
        }
        break
      case 'mine':
        if (this.enemies(p,z,r).some(q => q.y < .6)) {
          this.blast(p,spell,z,3.8,22,17,12)
          return false
        }
        break
      case 'fire':
        if (pulse) {
          for (const q of this.enemies(p,z,r)) {
            if (q.y > .7 || this.active(q,'burn')) continue
            this.hit(p,q,spell,3)
            this.buff(q,'burn',.44) // overlapping flames do not stack
          }
        }
        break
    }
    if (z.left > 1e-6) return true
    switch (spell) {
      case 'geyser':
      case 'meteor': {
        if (kind === 'fire') break
        const big = spell === 'meteor'
        this.blast(p,spell,z,r,big ? 50 : 18,big ? 28 : 9,big ? 9 : 15)
        this.zone(p,spell,'fire',z,r,big ? 5 : 3)
        break
      }
      case 'blackhole': this.blast(p,spell,z,r,34,32,8); break
      case 'bomb': this.blast(p,spell,z,r,28,21,6); break
      case 'quake': this.blast(p,spell,z,r,16,10,9); break
      case 'rewind':
        if (p.alive) { this.teleport(p,z,spell); this.health(p,12,true) }
        break
    }
    return false
  }

  move(p,dt) {
    const onGround = p.y <= 0
    const staggered = this.active(p,'stun') || this.active(p,'root')
    if (p.jump && this.canJump(p)) this.startJump(p,p.jumpSeq)
    p.jump = false
    const haste = this.active(p,'haste')
    const pace = 6.4 * (has(p,'boots') ? 1.18 : 1) * (this.active(p,'boost') ? 1.35 : 1)
      * (haste ? 1.75 : this.active(p,'slow') ? .45 : 1)
    const steering = staggered ? 28 : this.active(p,'ice') ? .88 : onGround ? 13 : 7
    const traction = 1 - Math.exp(-dt*steering)
    const speed = staggered || this.time - p.lastInput > .5 ? 0 : pace
    if (p.leap && p.leap !== 'steered') {
      // The fixed arc lasts a full second. Save the running boost for when
      // movement resumes, without changing the aimed landing point.
      if (this.active(p,'boost')) p.buffs.boost += dt
    } else {
      p.walkX += (speed*p.moveX - p.walkX) * traction
      p.walkZ += (speed*p.moveZ - p.walkZ) * traction
    }
    p.vx = p.walkX + p.pushX; p.vz = p.walkZ + p.pushZ
    p.x = clamp(p.x + p.vx*dt,-58,58); p.z = clamp(p.z + p.vz*dt,-58,58)
    if (this.map === 'ruins') resolvePillars(p)
    const drag = Math.exp(-dt * (this.active(p,'ice') ? 1.35 : 3.6))
    p.pushX *= drag; p.pushZ *= drag
    p.y += (p.vy - 12*dt)*dt
    p.vy -= 24*dt
    if (p.y <= 1e-6) {
      p.y = p.vy = p.jumped = 0
      if (p.leap) {
        p.leap = false
        this.blast(p,'leap',p,4,16,15,9)
      }
    }
    this.leaveTrail(p)
    if (p.poison?.next <= this.time + 1e-6) {
      this.hit(p.poison.owner,p,'dart',4)
      p.poison.next++
      if (--p.poison.left <= 0) p.poison = null
    }
    if (!p.alive) return
    p.outside = this.radius <= 0 || Math.hypot(p.x,p.z) > this.radius ||
      (this.map === 'isles' && p.y <= 0 && islandDistance(p.x,p.z)>0)
    if (p.outside) {
      p.exposure = (p.exposure || 0) + dt
      if (p.exposure >= .25) {
        p.exposure -= .25
        const dps = 12 + Math.max(0,this.time-180)*.75
        this.hit(null,p,null,dps * .25 * (has(p,'cloak') ? .6 : 1))
      }
    }
    if (this.time - p.lastDamage >= 6 && has(p,'moss')) this.health(p,1.5*dt)
  }

  bot(p) {
    const {ai} = p
    if (this.time < ai.think) return
    const rng = this.seed == null ? this.random : () => {
      // Restored checkpoints replay the same bot decisions on either side.
      this.seed = (Math.imul(this.seed,1664525) + 1013904223) >>> 0
      return this.seed / 4294967296
    }
    ai.think = this.time + .16 + rng() * .18
    const nearest = this.enemies(p,p,150).sort((a,b) => gap(a,p)-gap(b,p))[0]
    const foe = nearest || {x:0,z:0,vx:0,vz:0}
    const distance = gap(foe,p)
    const radial = Math.hypot(p.x,p.z)
    const [inX,inZ] = direction(-p.x,-p.z)
    const [dx,dz] = direction(foe.x-p.x,foe.z-p.z)
    if (!ai.turn || rng() < .14) ai.turn = rng()<.5 ? -1 : 1
    let x = dx, z = dz
    const retreat = radial > this.radius - 3
    if (retreat) { x = inX; z = inZ }
    else if (distance < 16) {
      const advance = clamp((distance - 10) / 5,-.9,.9)
      x = dx * advance + dz * ai.turn * .7
      z = dz * advance - dx * ai.turn * .7
    }
    if (this.map !== 'arena') [x,z] = steerMap(this.map,p,x,z,ai.turn)
    const lead = Math.min(.65,distance / 23) * (.2 + rng()*.7)
    const err = (rng()-.5) * (1.15 + distance*.27)
    let [ax,az] = direction(foe.x-p.x + lead*foe.vx + dz*err,foe.z-p.z + lead*foe.vz - dx*err)
    let d = distance, cast = -1
    if (this.time >= ai.cast && nearest) {
      const options = []
      for (let i=1;i<=4;i++) {
        if (p.cd[i] > 0) continue
        const spell = p.picks[i-1]
        if (['dash','blink','leap','rush'].includes(spell) && !retreat && distance < 8) continue
        if (['heal','rewind'].includes(spell) && p.hp > p.maxHp*.8) continue
        if (['recoil','swap'].includes(spell) && radial > this.radius-7) continue
        if (['repulse','mute','quake','tempest'].includes(spell) && distance > 7) continue
        if (['scatter','shuffle','tether','swap','trail'].includes(spell) && distance > 13) continue
        if (distance > 24 && !retreat && !['rush','dash','blink','leap','solar'].includes(spell)) continue
        if (i===4 && this.time < ai.ultimate) continue
        options.push(i)
      }
      if (options.length && (retreat || rng() < .49)) {
        cast = options[Math.floor(rng()*options.length)]
        const spell = p.picks[cast-1]
        if (retreat && ['dash','blink','leap'].includes(spell)) { ax = inX; az = inZ; d = 10 }
        if (spell === 'heal') d = 1
      } else if (distance < 25 && p.cd[0] <= 0) cast = 0
      if (cast >= 0) ai.cast = this.time + 1.65 + rng()*2.35
    }
    this.control(p,{x,z,ax,az,d,jump:rng()<.04,cast})
  }

  step(dt) {
    if (this.winner || !(dt > 0)) return
    this.time += dt
    this.radius = clamp(24 - Math.max(0,this.time-90) * .2,0,24)
    for (const p of this.players) {
      if (!p.alive) continue
      if (!this.active(p,'shield')) p.shield = 0
      for (let i=0;i<5;i++) p.cd[i] = Math.max(0,p.cd[i]-dt)
      if (p.bot) this.bot(p)
      for (const [slot,aim] of p.casts) {
        this.child = 0
        this.actionSeq = aim.seq || (p.bot ? 'b'+Math.round(this.time*30)+'-'+slot : 0)
        this.cast(p,slot,aim)
        this.actionSeq = 0
      }
      p.casts.clear()
    }
    // Spawned zones (e.g. the fire under a meteor) first tick next frame.
    const zones = this.zones
    this.zones = []
    for (const zone of zones) {
      this.source=(zone.origin||'z'+zone.id)+'.'+Math.round((zone.duration-zone.left)*30)
      if(this.advanceZone(zone,dt))this.zones.push(zone)
    }
    this.shots = this.shots.filter(s => {
      this.source=(s.origin||'s'+s.id)+'.'+(s.returning?'back':s.bounces??0)
      return this.advanceShot(s,dt)
    })
    this.source=undefined
    for (const p of this.players) if (p.alive) this.move(p,dt)
    this.checkWinner()
  }

  snapshot() {
    const events = this.events
    this.events = []
    const players = this.players.map(p => {
      const {id,name,skin,outfit,team,bot,maxHp,alive,picks,kills} = p
      const state = {id,name,skin,outfit,team,bot,...pos(p),ax:round(p.ax),az:round(p.az),
        vx:round(p.vx),vz:round(p.vz),hp:Math.ceil(p.hp),maxHp,alive,picks,cd:p.cd.map(round),kills}
      if (p.healed) state.healed=round(p.healed)
      if (p.shield>0) state.shield = Math.ceil(p.shield)
      if (p.outside) state.outside = true
      for (const status of aliveStatus) if (this.active(p,status)) state[status] = true
      return state
    })
    const shots = this.shots.map(s => ({id:s.id,owner:s.owner.id,kind:s.kind,spell:s.spell,
      ...pos(s),vx:round(s.vx),vz:round(s.vz),r:s.r,color:s.color}))
    const zones = this.zones.map(z => {
      const zone = {id:z.id,owner:z.owner.id,kind:z.kind,spell:z.spell,x:round(z.x),z:round(z.z),
        r:z.r,color:z.color,left:round(z.left),duration:z.duration}
      if (z.target) zone.target = z.target.id
      if (z.kind === 'portal') {zone.x2 = round(z.x2); zone.z2 = round(z.z2)}
      return zone
    })
    return {map:this.map,time:round(this.time),radius:round(this.radius),players,shots,zones,events,winner:this.winner}
  }
}
