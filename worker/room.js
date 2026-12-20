import { DEFAULT_MAP } from '../client/maps.js'
import { Match } from '../client/match.js'
import { botOutfit, normalizeOutfit } from '../client/outfit.js'
import { spells, ults, items } from '../client/catalog.js'
import { save, restore } from './codec.js'

const decks = [spells, spells, spells, ults, items, items, items]
const names = ['Гречка', 'Чародед', 'Магистр Жмых', 'Пончик', 'Пельмень', 'Кусь', 'Фокусник', 'Мангал', 'Шлёп']
const modes = ['ffa','teams']
const pickTime = 20, countdown = 3, hz = 30
const random = length => Math.floor(Math.random() * length)
const requireRule = (valid, message) => { if (!valid) throw new Error(message) }

// All times are authoritative Unix seconds. The returned object is directly
// JSON-serializable. The transport owns authentication, locking and event replay.
export function create(code, now) {
  return { code, now, phase:'lobby', host:null, mode:'ffa', map:DEFAULT_MAP, fill:true,
    players:[], startAt:0, tickAt:0, match:null, last:null }
}

function add(room, id, name, skin, outfit, bot, now) {
  let team = 0
  if (room.mode === 'teams') {
    const blue = room.players.filter(p => p.team === 1).length
    team = blue * 2 > room.players.length ? 2 : 1
  }
  room.players.push({ id, name, skin, outfit, team, bot, online:true, seen:now, seq:0,
    picks:[], choices:[], deadline:0 })
}

function elect(room, now) {
  const host = room.players.find(p => p.id === room.host)
  if (host && (host.online || now - host.seen < 8)) return
  const next = room.players.find(p => !p.bot && p.online)
  if (next) room.host = next.id
  else if (!host) room.host = room.players.find(p => !p.bot)?.id ?? null
}

function offer(p, now) {
  const deck = decks[p.picks.length]
  p.choices = []
  p.deadline = 0
  if (!deck) return
  const pool = deck.map(card => card.id).filter(id => !p.picks.includes(id))
  for (let n=0; n<3; n++) p.choices.push(pool.splice(random(pool.length), 1)[0])
  p.deadline = now + pickTime
}

function start(room, now) {
  if (room.fill) {
    const free = names.filter(name => !room.players.some(p => p.name === name))
    let i = 0
    while (room.players.length < 10) {
      let id
      do { id = 'bot-' + ++i } while (room.players.some(p => p.id === id))
      const name = free.shift() || 'Бот ' + (room.players.length + 1)
      const index = room.players.length
      add(room, id, name, index % 6, botOutfit(index), true, now)
    }
  }
  room.phase = 'draft'
  for (const p of room.players) {
    p.picks = []
    offer(p, now)
    while (p.bot && p.choices.length) {
      p.picks.push(p.choices[random(3)])
      offer(p, now)
    }
  }
}

function snapshot(room, match) {
  room.last = match.snapshot()
  if (room.last.winner) {
    room.phase = 'results'
    room.match = null
  } else room.match = save(match)
}

function ready(room, now) {
  if (room.players.some(p => p.picks.length !== decks.length)) return
  // A draft stored by a previous release can still carry an old map choice.
  room.map = DEFAULT_MAP
  const match = new Match(room.players, room.mode)
  match.seed = Math.floor(Math.random()*4294967296)
  for (const p of room.players) if (!p.online) match.setBot(p.id, true)
  room.phase = 'countdown'
  room.startAt = room.tickAt = now + countdown
  snapshot(room, match)
}

function remove(room, p, now) {
  room.players.splice(room.players.indexOf(p), 1)
  if (!room.players.some(x => !x.bot)) {
    Object.assign(room, create(room.code, now))
    return
  }
  elect(room, now)
  if (room.phase === 'draft') ready(room, now)
  else if (room.match) {
    const match = restore(room.match)
    match.remove(p.id)
    snapshot(room, match)
  }
}

// Only server-authenticated id selects the sender. m.id is a card ID for picks.
export function apply(room, id, m, now) {
  now = Math.max(room.now, now)
  const p = room.players.find(q => q.id === id)
  if (m?.t === 'join') {
    requireRule(id != null && !p, 'Этот игрок уже в комнате')
    requireRule(room.phase === 'lobby', 'Бой уже начался. Дождитесь следующего раунда.')
    requireRule(room.players.length < 10, 'В комнате уже 10 игроков')
    const name = typeof m.name === 'string'
      ? [...m.name.normalize().replace(/[\p{C}<>]/gu, '').trim().replace(/\s+/gu, ' ')].slice(0,16).join('')
      : ''
    requireRule(name.length > 0, 'Введите имя мага')
    if (!room.players.length) {
      room.host = id
      room.mode = modes.includes(m.mode) ? m.mode : 'ffa'
      room.fill = m.fill !== false
    }
    const skin = Number.isInteger(m.skin) ? Math.min(5, Math.max(0, m.skin)) : 0
    add(room, id, name, skin, normalizeOutfit(m.outfit), false, now)
    room.players.at(-1).direct=m.direct===true
    room.now = now
    return
  }
  requireRule(p && !p.bot, 'Сессия истекла. Зайдите в комнату заново.')
  const lobby = room.phase === 'lobby'
  if (['start','settings','lobby'].includes(m?.t))
    requireRule(id === room.host, 'Управлять комнатой может только хост')
  switch (m?.t) {
    case 'leave':
      remove(room, p, now)
      room.now = now
      return
    case 'team':
      requireRule(lobby && room.mode === 'teams' && [1,2].includes(m.team), 'Сейчас нельзя сменить команду')
      requireRule(room.players.filter(q => q !== p && q.team === m.team).length < 5, 'Команда уже полная')
      p.team = m.team
      break
    case 'direct':
      requireRule(lobby,'Настройки доступны только в лобби')
      p.direct=m.direct===true
      break
    case 'settings':
      requireRule(lobby, 'Настройки доступны только в лобби')
      requireRule(m.mode === undefined || modes.includes(m.mode), 'Неизвестный режим')
      requireRule(m.fill === undefined || typeof m.fill === 'boolean', 'Некорректная настройка ботов')
      requireRule(m.map === undefined || m.map === DEFAULT_MAP, 'Сейчас доступна только Арена')
      if (m.fill !== undefined) room.fill = m.fill
      if (m.mode && m.mode !== room.mode) {
        room.mode = m.mode
        room.players.forEach((q,i) => { q.team = m.mode === 'teams' ? i % 2 + 1 : 0 })
      }
      break
    case 'start':
      requireRule(lobby, 'Раунд уже начался')
      requireRule(room.fill || room.mode !== 'teams' || room.players.length === 10,
        'Для 5 на 5 нужно 10 игроков. Можно добавить ботов.')
      requireRule(room.fill || room.players.length >= 2,
        'Нужен ещё хотя бы один игрок. Можно добавить ботов.')
      start(room, now)
      break
    case 'pick':
      requireRule(room.phase === 'draft' && m.step === p.picks.length && p.choices.includes(m.id)
        && p.deadline > now, 'Выберите одну из текущих карт')
      p.picks.push(m.id)
      offer(p, now)
      ready(room, now)
      break
    case 'lobby':
      requireRule(room.phase === 'results', 'Раунд ещё не завершён')
      room.players = room.players.filter(q => !q.bot)
      for (const q of room.players) { q.picks=[]; q.choices=[]; q.deadline=0 }
      room.phase = 'lobby'
      room.map = DEFAULT_MAP
      room.match = room.last = null
      room.startAt = room.tickAt = 0
      break
    default:
      throw new Error('Неизвестная команда')
  }
  room.now = p.seen = now
  p.online = true
}

function presence(room, peers, now) {
  let active = false
  for (const p of room.players) {
    if (p.bot) continue
    const seen = peers.get(p.id)?.seen
    if (Number.isFinite(seen)) p.seen = Math.max(p.seen, Math.min(seen, now))
    p.online = now - p.seen < 3
    if (p.online) active = true
  }
  if (!active && room.players.every(p => p.bot || now - p.seen >= 120)) {
    Object.assign(room, create(room.code, now))
    return
  }
  if (active && (room.phase === 'lobby' || room.phase === 'results'))
    room.players = room.players.filter(p => p.bot || now - p.seen < 90)
  elect(room, now)
}

function control(room, match, peers, now) {
  for (const p of room.players) {
    if (p.bot) continue
    const peer = peers.get(p.id)
    const fresh = p.online && peer && now - peer.seen <= .5
    const accepting = fresh && room.phase === 'play' && match && !match.winner
    for (const event of peer?.actions ?? []) {
      if (!Number.isSafeInteger(event.seq) || event.seq <= p.seq) continue
      // Consume expired actions too, so reconnecting cannot replay an old cast.
      p.seq = event.seq
      if (accepting) match.input(p.id, event)
    }
    if (room.phase === 'play' && p.online && match) {
      let move=accepting&&peer.move?peer.move:{x:0,z:0}
      if (accepting && peer.cursor) {
        if(peer.tap && peer.tap.cursor>(p.cursor||0) && !move.x && !move.z)
          move={...move,x:peer.tap.x,z:peer.tap.z}
        p.cursor = peer.cursor
        p.packetAt = peer.seen
      }
      match.input(p.id,move)
    }
  }
}

export function advance(room, peers, now) {
  now = room.now = Math.max(room.now, now)
  const online = new Map(peers.map(peer => [peer.id, peer]))
  presence(room, online, now)
  if (room.last?.events.length) room.last = { ...room.last, events:[] }
  if (room.phase === 'draft') {
    let lastPick = 0
    for (const p of room.players) while (p.choices.length && p.deadline <= now) {
      lastPick = Math.max(lastPick, p.deadline)
      p.picks.push(p.choices[0])
      offer(p, p.deadline)
    }
    if (lastPick) ready(room, lastPick)
  }
  if (room.phase === 'countdown' && now >= room.startAt) room.phase = 'play'
  if (!room.match) {
    control(room, null, online, now)
    return
  }

  const match = restore(room.match)
  let changed = false
  for (const p of room.players) {
    if (p.bot) continue
    const actor = match.players.find(x => x.id === p.id)
    if (actor && actor.bot !== !p.online) {
      match.setBot(p.id, !p.online)
      changed = true
    }
  }
  // Integrate at 30 Hz, keeping the fractional remainder between requests.
  // Limit catch-up to two seconds, with fresh input affecting at most the last
  // 100 ms of history. Earlier ticks use their previously known controls.
  const due = Math.max(0, Math.floor((now - room.tickAt) * hz + 0.0001))
  const steps = Math.min(due, 2 * hz)
  room.tickAt += due / hz
  for (let i=3; i<steps && !match.winner; i++) match.step(1 / hz)
  control(room, match, online, now)
  for (let i=0; i<Math.min(steps, 3) && !match.winner; i++) match.step(1 / hz)
  if (steps || changed || match.winner) snapshot(room, match)
  else if (room.phase === 'play') room.match = save(match) // retain pending casts until next tick
}

export function view(room, id, now = room.now) {
  const me = room.players.find(p => p.id === id && !p.bot)
  requireRule(me, 'Сессия истекла. Зайдите в комнату заново.')
  const { code, phase, host, mode, fill } = room
  const deadline = phase === 'draft' ? me.deadline : phase === 'countdown' ? room.startAt : 0
  return { t:'room', code, phase, host, mode, fill, map:room.match?.map ?? room.last?.map ?? DEFAULT_MAP, quick:false,
    players:room.players.map(({id,name,skin,outfit=0,team,online,bot,picks,direct}) =>
      ({id,name,skin,outfit,team,online,bot,direct:!!direct,ready:picks.length})),
    picks:[...me.picks], choices:[...me.choices], step:me.picks.length, left:Math.max(0, deadline - now) }
}
