// The loader and the game share language state, even with storage disabled.
const preference='spellbrawl.language'
export function getLanguage(){
  if(typeof window==='undefined')return 'ru'
  try{
    const saved=window.localStorage.getItem(preference)
    if(saved==='ru'||saved==='en')return saved
  }catch{}
  return new URLSearchParams(window.location?.search).get('lang')==='en'?'en':'ru'
}
export let language=getLanguage()
const listeners=new Set()
export function onLanguageChange(refresh){
  listeners.add(refresh)
}
export function setLanguage(next){
  if((next!=='ru'&&next!=='en')||next===language)return
  language=next
  try{globalThis.window?.localStorage.setItem(preference,next)}catch{}
  for(const refresh of listeners)refresh()
}
export function format(template,params={}){
  return template.replace(/\{(\w+)\}/g,(token,key)=>params[key]??token)
}
export function translator(russian,english){
  const ru=Object.assign(Object.create(null),...russian)
  const en=Object.assign(Object.create(null),...english)
  return (key,params)=>{
    const text=(language==='en'?en[key]:ru[key])??ru[key]??key
    return params?format(text,params):text
  }
}
