import {t} from './i18n.js'
import {onLanguageChange} from './locale.js'
import {botNames} from './bots.js'
import {basic,spells,ults,items} from './catalog.js'
export const book=Object.fromEntries([basic,...spells,...ults,...items].map(c=>[c.id,c]))
export const $=s=>document.querySelector(s)
export const $$=s=>document.querySelectorAll(s)
export const esc=s=>String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[c])
export const keys=[t('key.lmb'),'Q','E','F','R']
onLanguageChange(()=>keys[0]=t('key.lmb'))

// A disconnected human can be controlled by AI, so check the seat as well.
export function playerName(p){
  if(!p.bot||!p.id.startsWith('bot-'))return p.name
  const i=botNames.indexOf(p.name)
  if(i>=0)return t('bot.'+i)
  const number=p.name.match(/ (\d+)$/)?.[1]
  return number?t('bot.number',{number}):p.name
}
export const clamp=(n,lo,hi)=>Math.max(lo,Math.min(n,hi))
export const clock=s=>Math.floor(Math.ceil(s)/60)+':'+String(Math.ceil(s)%60).padStart(2,'0')
