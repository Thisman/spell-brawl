import test from 'node:test'
import assert from 'node:assert/strict'
import { setImmediate } from 'node:timers/promises'

test('Audio readiness waits for all three bodies and reuses the downloads', async t => {
  const pending = new Map()
  const fetch = t.mock.method(globalThis, 'fetch', async url => ({
    ok: true,
    arrayBuffer: () => new Promise(resolve => pending.set(url.pathname.split('/').pop(), resolve))
  }))
  const { prepareAudio } = await import('../client/sound.js?success')
  let ready = false
  const done = Promise.all([prepareAudio(), prepareAudio()]).then(() => { ready = true })
  await setImmediate()
  assert.deepEqual([...pending.keys()].sort(), ['hi75-soft.mp3', 'ps5-dull.mp3', 'sd-resonant.mp3'])
  pending.get('hi75-soft.mp3')(new ArrayBuffer(16))
  pending.get('ps5-dull.mp3')(new ArrayBuffer(16))
  await setImmediate()
  assert.equal(ready, false)
  pending.get('sd-resonant.mp3')(new ArrayBuffer(16))
  await done
  await prepareAudio()
  assert.equal(fetch.mock.callCount(), 3)
})

test('Stalled connections and response bodies abort within four seconds', async t => {
  t.mock.timers.enable({ apis: ['setTimeout'] })
  const signals = []
  t.mock.method(globalThis, 'fetch', async (url, { signal }) => {
    signals.push(signal)
    if (signals.length === 1) return new Promise(() => {})
    if (signals.length === 2) return { ok: true, arrayBuffer: () => new Promise(() => {}) }
    return { ok: true, arrayBuffer: async () => new ArrayBuffer(16) }
  })
  const { prepareAudio } = await import('../client/sound.js?timeout')
  const done = prepareAudio()
  await setImmediate()
  assert.deepEqual(signals.map(s => s.aborted), [false, false, false])
  t.mock.timers.tick(4000)
  await done
  assert.deepEqual(signals.map(s => s.aborted), [true, true, false])
})

test('Missing sprites allow startup and synthesized clicks after unlock', async t => {
  const fetch = t.mock.method(globalThis, 'fetch', async url => {
    if (url.pathname.endsWith('hi75-soft.mp3')) throw Error('offline')
    if (url.pathname.endsWith('ps5-dull.mp3')) return { ok: false }
    return { ok: true, arrayBuffer: async () => { throw Error('read failed') } }
  })
  let contexts = 0, tones = 0
  const param = { setValueAtTime() {}, linearRampToValueAtTime() {}, exponentialRampToValueAtTime() {} }
  globalThis.document = { hidden: false }
  globalThis.window = { AudioContext: class {
    constructor() { contexts++ }
    createGain() { return { gain: param, connect() {} } }
    createDynamicsCompressor() {
      return { threshold: {}, knee: {}, ratio: {}, attack: {}, release: {}, connect() {} }
    }
    createBuffer() { return { getChannelData: () => new Float32Array(2) } }
    createOscillator() { return { frequency: param, connect() {}, start() { tones++ }, stop() {} } }
  }}
  t.after(() => { delete globalThis.window; delete globalThis.document })
  const { prepareAudio, play, unlock } = await import('../client/sound.js?offline')
  await prepareAudio()
  assert.equal(contexts, 0)
  unlock()
  play('hover')
  assert.equal(tones, 0)
  play('click')
  assert.equal(tones, 2)
  assert.equal(fetch.mock.callCount(), 3)
})
