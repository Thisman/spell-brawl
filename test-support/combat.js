import test from 'node:test'
import assert from 'node:assert/strict'
import {spells} from '../client/catalog.js'
import {Match} from '../client/match.js'

// Every spell belongs to exactly one suite, independent of catalogue order.
const arenaOrDefense = s => s.category === 'Арена' || s.category === 'Защита'
export const combatSpells = spells.filter(s => !arenaOrDefense(s))
export const areaAndDefense = spells.filter(arenaOrDefense)

export function checkCases(entries, cases) {
  assert.deepEqual(Object.keys(cases).sort(), entries.map(s => s.id).sort(),
    'Every catalogue entry needs a matching combat test')
  for (const {id, name} of entries) test(`${name} (${id})`, cases[id])
}

export function close(actual, expected, epsilon = 1e-6) {
  assert.ok(Math.abs(actual - expected) <= epsilon, `Expected ${expected} ± ${epsilon}, got ${actual}`)
}

// Fixed positions, no bots. Queue actions before ticking to exercise simultaneous inputs.
export function arena(picks = [], enemyPicks = [], extraPlayers = []) {
  const seats = [{x:0, picks, team:1}, {x:8, picks:enemyPicks, team:2}, ...extraPlayers]
  const roster = seats.map(({picks = [], team = 2}, i) => ({id:String(i), name:String(i), team, picks}))
  const match = new Match(roster, 'teams', () => .5)
  match.players.forEach((player, i) => {
    player.x = seats[i].x ?? 0
    player.z = seats[i].z ?? 0
  })
  const [p, q] = match.players
  function act(player, slot, options = {}) {
    match.input(player.id, {ax:1, az:0, d:8, cast:slot, ...options})
  }
  function tick(n = 1) {
    for (let i = 0; i < n; i++) match.step(1/30)
  }
  return {match, p, q, act, tick}
}
