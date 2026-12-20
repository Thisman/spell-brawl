import { DEFAULT_MAP } from './maps.js'
import { Match } from './match.js'
import { botOutfit, normalizeOutfit } from './outfit.js'
import { spells, ults, items } from './catalog.js'

const decks = [spells, spells, spells, ults, items, items, items]
const bots = ['Гречка', 'Чародед', 'Магистр Жмых', 'Пончик', 'Пельмень', 'Кусь', 'Фокусник', 'Мангал', 'Шлёп']
const now = () => performance.now() / 1000

function offer(picks) {
  const deck = decks[picks.length]
  if (!deck) return []
  const pool = deck.map(card => card.id).filter(id => !picks.includes(id))
  return Array.from({ length:3 }, () => pool.splice(Math.floor(Math.random() * pool.length), 1)[0])
}

// Local fallback for quick play only. Emit the same events as the room server,
// and run the very same fixed-step Match implementation as multiplayer.
export async function solo(name, skin, receive, mode = 'ffa', outfit = 0) {
  const id = 'local', code = 'SOLO'
  const players = [name, ...bots].map((label, index) => {
    const picks = []
    if (index) while (picks.length < decks.length) picks.push(offer(picks)[0])
    return { id:index ? 'bot-' + index : id, name:label, skin:index ? index % 6 : skin,
      outfit:index ? botOutfit(index) : normalizeOutfit(outfit),
      team:mode === 'teams' ? index%2+1 : 0, bot:!!index, picks }
  })
  const picks = players[0].picks
  let choices = offer(picks)
  let phase = 'draft', deadline = 0, updateAt = 0, frameAt = 0, tickAt = 0, match
  let clock, launch
  const socket = {
    readyState:1,
    close() {
      socket.readyState = 3
      clearTimeout(launch)
      clearInterval(clock)
      match = null
    },
    send(raw) {
      if (socket.readyState !== 1) return
      let m
      try { m = JSON.parse(raw) } catch { return }
      if (m?.t === 'input') {
        if (phase === 'play') match.input(id, m)
        return
      }
      // Deliver replies after the current UI operation has finished.
      setTimeout(() => {
        if (socket.readyState !== 1) return
        if (m?.t === 'leave' || m?.t === 'lobby') {
          socket.close()
          receive({ t:'left' })
        } else if (m?.t === 'ping') {
          receive({ t:'pong', ms:m.ms })
        } else if (m?.t === 'pick' && phase === 'draft' &&
                   m.step === picks.length && choices.includes(m.id)) {
          const time = now()
          pick(time >= deadline ? choices[0] : m.id, time)
        }
      }, 0)
    }
  }

  function room(time) {
    updateAt = time + (phase === 'draft' ? 1 : .25)
    receive({
      t:'room', phase, code, host:id, mode, map:DEFAULT_MAP, fill:true, quick:true,
      players:players.map(({ picks, ...p }) => ({ ...p, online:true, ready:picks.length })),
      picks:[...picks], choices:[...choices], step:picks.length, left:Math.max(0, deadline - time)
    })
  }
  function frame(time) {
    const state = match.snapshot()
    receive({ ...state, t:'state' })
    if (state.winner && socket.readyState === 1) {
      phase = 'results'
      clearInterval(clock)
      match = null
      room(time)
    }
  }
  function pick(key, time) {
    picks.push(key)
    choices = offer(picks)
    if (choices.length) {
      deadline = time + 20
      room(time)
    } else {
      match = new Match(players, mode)
      phase = 'countdown'
      deadline = time + 3
      room(time)
      if (match) frame(time)
    }
  }
  function update() {
    const time = now()
    if (phase === 'draft' || phase === 'countdown') {
      if (time < deadline) {
        if (time >= updateAt) room(time)
        return
      }
      if (phase === 'draft') return pick(choices[0], time)
      phase = 'play'
      tickAt = frameAt = time
      room(time)
    }
    if (!match) return
    tickAt = Math.max(tickAt, time - .25)
    while (tickAt + 1 / 30 <= time) {
      match.step(1 / 30)
      tickAt += 1 / 30
    }
    if (time >= frameAt) {
      frameAt = Math.max(time, frameAt + 1 / 20)
      frame(time)
    }
  }
  launch = setTimeout(() => {
    const time = now()
    deadline = time + 20
    clock = setInterval(update, 10)
    receive({ t:'welcome', code, id })
    if (socket.readyState === 1) room(time)
  }, 0)
  return socket
}
