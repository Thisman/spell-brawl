// Original Button Sounds sprites by Josh Comeau, MIT. See fonts/LICENSE-button-sounds.txt.
// Each take starts at an integer second (starting at 1). Release follows at +200 ms.
const takes = { 'hi75-soft': 7, 'ps5-dull': 7, 'sd-resonant': 6 }
const samples = {}
const previous = {}
// Share the same downloads between the loader and the first user gesture.
const requests = Object.keys(takes).map(loadSprite)

async function loadSprite(key) {
  const controller = new AbortController()
  let timer
  const deadline = new Promise(resolve => {
    timer = setTimeout(() => {
      controller.abort()
      resolve()
    }, 3800)
  })
  async function read() {
    const url = new URL('./audio/' + key + '.mp3', import.meta.url)
    const res = await fetch(url, { signal: controller.signal })
    if (!res.ok) {
      controller.abort()
      return
    }
    return [key, await res.arrayBuffer()]
  }
  try {
    return await Promise.race([read(), deadline])
  } catch { /* button() synthesizes missing samples. */ }
  finally { clearTimeout(timer) }
}

export async function prepareAudio() {
  await Promise.all(requests)
}

let ctx, master, mix, hiss, volume = 0.6
export function setVolume(value) {
  if (!Number.isFinite(value)) return
  volume = Math.min(1, Math.max(0, value))
  if (master) master.gain.setTargetAtTime(volume, ctx.currentTime, 0.008)
}

export function unlock() {
  const Audio = window.AudioContext || window.webkitAudioContext
  if (!Audio) return
  if (!ctx) {
    try { ctx = new Audio({ latencyHint: 'interactive' }) } catch { return }
    master = ctx.createGain()
    master.gain.value = volume
    master.connect(ctx.destination)
    // Keep simultaneous spells from becoming much louder than a solo cast.
    mix = ctx.createDynamicsCompressor()
    mix.threshold.value = -10
    mix.knee.value = 7
    mix.ratio.value = 8
    mix.attack.value = 0.002
    mix.release.value = 0.13
    mix.connect(master)
    hiss = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate)
    const data = hiss.getChannelData(0)
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1
    for (const request of requests) request.then(async entry => {
      if (!entry) return
      const [key, bytes] = entry
      try { samples[key] = await ctx.decodeAudioData(bytes) } catch { /* Unsupported codec. */ }
    })
  }
  if (ctx.state === 'suspended' || ctx.state === 'interrupted') ctx.resume().catch(() => {})
}

function envelope(when, level, length, attack) {
  const gain = ctx.createGain()
  gain.gain.setValueAtTime(0, when)
  gain.gain.linearRampToValueAtTime(level, when + attack)
  gain.gain.exponentialRampToValueAtTime(0.0001, when + length)
  gain.gain.linearRampToValueAtTime(0, when + length + 0.005)
  gain.connect(mix)
  return gain
}

function tone(when, hz, end, length, level, type = 'sine', attack = 0.006) {
  const osc = ctx.createOscillator()
  osc.type = type
  osc.frequency.setValueAtTime(hz, when)
  osc.frequency.exponentialRampToValueAtTime(end, when + length * 0.78)
  osc.connect(envelope(when, level, length, attack))
  osc.start(when)
  osc.stop(when + length + 0.01)
}

function swish(when, hz, end, length, level, attack = 0.012) {
  const src = ctx.createBufferSource()
  src.buffer = hiss
  const filter = ctx.createBiquadFilter()
  filter.type = 'bandpass'
  filter.Q.value = 0.85
  filter.frequency.setValueAtTime(hz, when)
  filter.frequency.exponentialRampToValueAtTime(end, when + length * 0.75)
  src.connect(filter)
  filter.connect(envelope(when, level, length, attack))
  src.start(when, Math.random() * 0.1, length + 0.01)
}

function chime(when, hz, level, length = 0.46) {
  tone(when, hz, hz, length, level)
  tone(when, hz * 2.01, hz * 2, length * 0.55, level * 0.29)
}

function button(when, key, level, rate, release = false) {
  if (!samples[key]) {
    tone(when, 490 * rate, 130 * rate, 0.09, level * 0.42, 'triangle', 0.002)
    return
  }
  // Random takes without immediate repetitions.
  let take = 1 + Math.floor(Math.random() * takes[key])
  if (previous[key] === take) take = take % takes[key] + 1
  previous[key] = take
  const src = ctx.createBufferSource()
  src.buffer = samples[key]
  src.playbackRate.value = rate
  const gain = ctx.createGain()
  gain.gain.value = level
  src.connect(gain)
  gain.connect(mix)
  src.start(when, take + (release ? 0.2 : 0), 0.18)
}

const last = new Map()
const cooldown = { hurt: 160, hit: 75, zone: 1300, shoot: 68, death: 190, ult: 170 }

export function play(name) {
  if (!ctx || !volume || document.hidden) return
  const now = performance.now()
  if (now - (last.get(name) ?? -Infinity) < (cooldown[name] || 40)) return
  last.set(name, now)
  const t = ctx.currentTime
  const pitch = 0.95 + Math.random() * 0.1
  switch (name) {
    case 'click':
      button(t, 'hi75-soft', 0.42, 0.91)
      button(t + 0.056, 'hi75-soft', 0.24, 1.05, true)
      break
    case 'back':
      button(t, 'ps5-dull', 0.4, 0.74, true)
      tone(t, 290, 146, 0.14, 0.105)
      break
    case 'pick':
      button(t, 'sd-resonant', 0.46, 1, true)
      chime(t, 659, 0.115, 0.3)
      chime(t + 0.057, 988, 0.085)
      break
    case 'join':
      chime(t, 440, 0.14, 0.28)
      chime(t + 0.085, 659, 0.13)
      break
    case 'ready':
      button(t, 'sd-resonant', 0.4, 0.98)
      chime(t, 587, 0.11)
      chime(t + 0.075, 880, 0.13)
      break
    case 'count':
      tone(t, 178, 86, 0.18, 0.24)
      chime(t, 523, 0.105, 0.28)
      break
    case 'start':
      swish(t, 720, 3400, 0.52, 0.21, 0.085)
      tone(t + 0.07, 188, 54, 0.56, 0.32)
      ;[523, 784, 1047].forEach((hz, i) => chime(t + i * 0.05, hz, 0.145, 0.82))
      break
    case 'win':
      ;[392, 523, 659, 784, 1047].forEach((hz, i) => {
        chime(t + i * 0.125, hz, 0.18, i === 4 ? 1.7 : 0.67)
        tone(t + i * 0.125, hz / 2, hz / 2, 0.76, 0.14, 'triangle')
      })
      break
    case 'lose':
      ;[392, 349, 294, 196].forEach((hz, i) => {
        tone(t + i * 0.17, hz, hz * 0.98, 0.84, 0.13, 'triangle')
        tone(t + i * 0.17, hz / 2, hz / 2, 0.94, 0.15)
      })
      break
    case 'jump':
      tone(t, 183 * pitch, 543 * pitch, 0.23, 0.145, 'triangle')
      swish(t, 510, 1550, 0.24, 0.21)
      break
    case 'shoot':
      tone(t, 525 * pitch, 93, 0.205, 0.145, 'triangle')
      swish(t, 2850, 510, 0.18, 0.18)
      break
    case 'cast':
      tone(t, 220 * pitch, 760, 0.33, 0.128, 'triangle', 0.054)
      swish(t, 540, 2550, 0.36, 0.31, 0.073)
      chime(t + 0.089, 880 * pitch, 0.062)
      break
    case 'ice':
      swish(t, 4800, 1300, 0.5, 0.16)
      ;[1175, 1568, 2349, 1760].forEach((hz, i) => chime(t + 0.038 * i, hz, 0.052))
      break
    case 'fire':
      swish(t, 320, 1750, 0.74, 0.58, 0.095)
      tone(t, 183, 47, 0.52, 0.245, 'triangle')
      for (let i = 0; i < 6; i++) swish(t + i * 0.046, 3000 * pitch, 900, 0.078, 0.13, 0.002)
      break
    case 'shock':
      for (let i = 0; i < 4; i++) {
        const when = t + i * 0.038
        swish(when, 3700, 550, 0.105, 0.23, 0.003)
        tone(when, 260 * pitch, 86 + i * 48, 0.15, 0.075, 'sawtooth')
      }
      break
    case 'warp':
      swish(t, 350, 3600, 0.3, 0.21, 0.112)
      tone(t, 193, 1280, 0.21, 0.168, 'sine', 0.102)
      tone(t + 0.13, 960, 118, 0.32, 0.11)
      break
    case 'hit':
      swish(t, 2020, 390, 0.16, 0.27, 0.002)
      tone(t, 226 * pitch, 73, 0.2, 0.23, 'triangle', 0.003)
      break
    case 'hurt':
      swish(t, 1180, 105, 0.32, 0.48)
      tone(t, 184 * pitch, 51, 0.32, 0.32, 'triangle')
      tone(t + 0.022, 112, 52, 0.25, 0.2)
      break
    case 'death':
      swish(t, 2130, 220, 0.72, 0.35)
      tone(t, 434, 56, 0.87, 0.2, 'triangle')
      tone(t + 0.035, 581, 84, 0.78, 0.14)
      break
    case 'zone':
      for (const d of [0, 0.165]) tone(t + d, 134, 73, 0.27, 0.25, 'triangle')
      break
    case 'ult':
      tone(t, 138, 575, 0.31, 0.22, 'triangle', 0.129)
      swish(t, 430, 3620, 0.39, 0.37, 0.153)
      tone(t + 0.188, 162, 46, 0.85, 0.36)
      swish(t + 0.188, 2450, 145, 0.85, 0.34)
      ;[392, 588, 784].forEach(hz => chime(t + 0.2, hz, 0.103, 1.22))
      break
  }
}
