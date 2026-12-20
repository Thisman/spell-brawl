import { Match } from '../client/match.js'

// Player references use roster indices, never names or client-provided IDs.
// Events already carry scalar IDs, so they can be stored verbatim. Keep full
// simulation precision here; the rounded Match.snapshot() is for rendering.
function playerCopy(p) {
  return {...p, outfit:p.outfit ?? 0, picks:p.picks.slice(), cd:p.cd.slice(), buffs:{...p.buffs}, ai:{...p.ai}}
}
const copyEvents = events => events.map(e => ({...e}))

export function save(m) {
  const seat = new Map(m.players.map((p,i) => [p,i]))
  const index = p => seat.get(p)
  const players = m.players.map(p => {
    const row = playerCopy(p)
    row.casts = Array.from(p.casts, ([slot,aim]) => [slot,{...aim}])
    if (p.lastHit) row.lastHit = index(p.lastHit)
    if (p.poison) row.poison = {...p.poison,owner:index(p.poison.owner)}
    return row
  })
  // Projectiles and terrain can number in the hundreds during simultaneous
  // casts. Pack their hot fields once per row without repeating property names.
  // A null hit expiry encodes Infinity (one hit per outgoing/returning trip).
  const shots = m.shots.map(s => [
    s.id,index(s.owner),s.kind,s.spell,s.color,s.x,s.y,s.z,s.vx,s.vz,s.speed,s.r,
    s.damage,s.force,s.left,
    Array.from(s.hits,([q,t]) => [index(q),t === Infinity ? null : t]),
    s.bounces ?? null,s.returning ?? null,s.origin ?? null
  ])
  const zones = m.zones.map(z => [
    z.id,index(z.owner),z.spell,z.kind,z.x,z.z,z.r,z.duration,z.left,z.next,z.color,
    z.target ? index(z.target) : null,
    z.inside ? [z.x2,z.z2,Array.from(z.inside,index)] : null,z.origin ?? null
  ])
  return {version:1,map:m.map,seed:m.seed,mode:m.mode,time:m.time,radius:m.radius,serial:m.serial,
    winner:m.winner && {...m.winner},players,shots,zones,events:copyEvents(m.events)}
}

export function restore(data) {
  if (data.version !== 1) throw new Error('Unsupported Match data version')
  // Build every player first. Poison and last-hit credit can refer to each
  // other, even after death. Never mutate the saved room when hydrating.
  const players = data.players.map(playerCopy)
  const player = i => players[i]
  for (const p of players) {
    p.casts = new Map(p.casts.map(([slot,aim]) => [slot,{...aim}]))
    p.buffs = Object.assign(Object.create(null),p.buffs)
    if (p.lastHit != null) p.lastHit = player(p.lastHit)
    if (p.poison) p.poison = {...p.poison,owner:player(p.poison.owner)}
  }
  const shots = data.shots.map(([id,owner,kind,spell,color,x,y,z,vx,vz,speed,r,
    damage,force,left,hits,bounces,returning,origin]) => {
    const s = {id,owner:player(owner),kind,spell,color,x,y,z,vx,vz,speed,r,damage,force,left,
      hits:new Map(hits.map(([i,t]) => [player(i),t === null ? Infinity : t]))}
    if (origin != null) s.origin = origin
    if (bounces != null) s.bounces = bounces
    if (returning != null) s.returning = returning
    return s
  })
  const zones = data.zones.map(([id,owner,spell,kind,x,z,r,duration,left,next,color,target,portal,origin]) => {
    const area = {id,owner:player(owner),spell,kind,x,z,r,duration,left,next,color}
    if (origin != null) area.origin = origin
    if (target != null) area.target = player(target)
    if (portal) {
      area.x2 = portal[0]; area.z2 = portal[1]
      area.inside = new Set(portal[2].map(player))
    }
    return area
  })
  const {mode,time,radius,serial,winner} = data
  return Object.assign(Object.create(Match.prototype),{
    map:data.map||'arena',mode,time,radius,serial,seed:data.seed,winner:winner && {...winner},random:Math.random,
    players,shots,zones,events:copyEvents(data.events)
  })
}
