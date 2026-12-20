import {basic,spells,ults,items} from './catalog.js'
export const book=Object.fromEntries([basic,...spells,...ults,...items].map(c=>[c.id,c]))
export const $=s=>document.querySelector(s)
export const $$=s=>document.querySelectorAll(s)
export const esc=s=>String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[c])
export const keys=['ЛКМ','Q','E','F','R']
export const clamp=(n,lo,hi)=>Math.max(lo,Math.min(n,hi))
export const clock=s=>Math.floor(Math.ceil(s)/60)+':'+String(Math.ceil(s)%60).padStart(2,'0')
