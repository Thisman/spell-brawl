import {drawItem} from './item-art.js'
import {drawSpell} from './spell-art.js'
import {items} from './catalog.js'

const passive = new Set(items.map(item=>item.id))
const cache = new Map()
// The small originals are generated once per card. A single bitmap serves
// draft, spellbook, pause and both parts of the combat HUD, with no fetches.
function sprite(id,w,h,paint) {
  if(!cache.has(id)){
    const c=document.createElement('canvas')
    c.width=w;c.height=h
    const g=c.getContext('2d')
    g.imageSmoothingEnabled=false
    paint(g,id)
    cache.set(id,c.toDataURL())
  }
  return cache.get(id)
}
export function illustration(card){
  const id=card.id
  const src=sprite(id,48,48,passive.has(id)?drawItem:drawSpell)
  return `<img class="pixel-icon" alt="" draggable="false" src="${src}">`
}
