import {Metrics} from './metrics.js'
import {items} from './card-data.js'
import cardsRu from './locales/cards.ru.js'

const counter=115218575
const revision='0.6.1'
const storageKey='spellbrawl.metrics.4'
const noop=()=>{}

// Never pass room URLs, player IDs, display names or rejoin tokens to ym().
export function startMetrica(){
  if(!['spell-brawl.arcane-orbit-5779.chatgpt.site','spell-brawl-mage-arena.arcane-orbit-5779.chatgpt.site'].includes(location.hostname))return noop
  try{
    const ym=window.ym=window.ym||function(){(ym.a=ym.a||[]).push(arguments)}
    ym.l=Date.now()
    const script=document.createElement('script')
    script.async=true
    script.referrerPolicy='no-referrer'
    script.src='https://mc.yandex.ru/metrika/tag.js?id='+counter
    ym(counter,'init',{ssr:true,webvisor:false,clickmap:false,trackLinks:false,
      accurateTrackBounce:false,trackHash:false,trackForms:false,disableCookies:true,
      referrer:'',url:location.origin+'/',params:{'Игра':{'Версия':revision}}})
    document.head.appendChild(script)
    // Metrica deduplicates rapid repetitions of a goal. Pace only the pick
    // events. Aggregate draft totals are sent immediately, independently.
    const queue=[]
    let next=0
    function sendPick(){
      const wait=next-Date.now()
      if(wait>0){setTimeout(sendPick,wait);return}
      const choice=queue.shift()
      try{window.ym(counter,'reachGoal','sb_pick',choice)}catch{}
      next=Date.now()+1100
      if(queue.length)setTimeout(sendPick,1100)
    }
    return (goal,params)=>{
      try{
        if(goal==='sb_pick'){
          if(queue.push(params)===1)sendPick()
        }else if(goal)window.ym(counter,'reachGoal',goal,params)
        else window.ym(counter,'params',params)
      }catch{}
    }
  }catch{return noop}
}

function context(r){
  return {'Карта':r.map==='ruins'?'Руины':r.map==='isles'?'Острова':'Арена',
    'Режим':r.mode==='teams'?'5 на 5':'Каждый за себя',
    'Игра':r.solo?'Соло':r.humans>1?'С друзьями':'Комната с ботами',
    'Людей':r.humans,'Ботов':r.bots,'Версия':revision}
}

function connection(r){
  const a=r.net,quality={}
  if(a.fps)quality.FPS=a.fps
  if(a.samples)Object.assign(quality,{'Сервер, мс':a.ping,'P95 сервера':a.p95,'Колебания, мс':a.jitter})
  if(a.directSamples)Object.assign(quality,{'Напрямую, мс':a.directPing,'P95 напрямую':a.directP95})
  if(!r.solo&&r.humans>1)quality['Прямые связи, %']=a.directPct
  return quality
}

// Reports keep the same card labels regardless of the player's UI language.
const cardName=id=>cardsRu['card.'+id+'.name']
const names=ids=>ids.map(cardName)
const passive=new Set(items.map(item=>item.id))
// Keep the dashboard's original keys for spells and ultimates. Separate
// passives before sending so even new items never enter the spell rankings.
function counts(ids,spellLabel,itemLabel,value=1){
  const skills={},gear={}
  for(const id of ids){
    const row=passive.has(id)?gear:skills,name=cardName(id)
    row[name]=(row[name]||0)+value
  }
  return {[spellLabel]:skills,[itemLabel]:gear}
}

// Group by metric before card so the report can rank all skills by sum or mean.
// Keep requests small, including when URL-encoding Cyrillic names.
function groups(send,values){
  for(const [label,rows] of Object.entries(values)){
    let chunk={}
    for(const [key,value] of Object.entries(rows)){
      if(encodeURIComponent(JSON.stringify({[label]:{...chunk,[key]:value}})).length>1500){
        send(null,{[label]:chunk})
        chunk={}
      }
      chunk[key]=value
    }
    if(Object.keys(chunk).length)send(null,{[label]:chunk})
  }
}

function draft(send,r){
  groups(send,{...counts(r.offers.flat(),'Выпало','Выпало предметов'),
    ...counts(r.picks,'Выбрано','Выбрано предметов')})
}

function battle(send,r){
  const combat={'Место':r.place,'Секунд':r.duration,'Выживание':r.survival,
    'За кругом':r.outside,'Выбито':r.kills,'Смертей':r.deaths,'Урон':r.damage,
    'Получено':r.taken,'Лава':r.lava,'Лечение':r.healing,'Отбрасываний':r.pushes,'Прыжки':r.jumps}
  const skills=Object.entries(r.skills)
  const bySkill=key=>Object.fromEntries(skills.map(([id,s])=>[cardName(id),s[key]]))
  groups(send,{'Соединение':connection(r),'Бой':combat,
    'Применения':bySkill('casts'),'Попадания':bySkill('hits'),'Урон способностей':bySkill('damage'),
    'Убийства способностями':bySkill('kills'),'Отбрасывания':bySkill('pushes')})
  if(r.outcome!=='left'){
    // Each completed player round contributes 0 or 100. The report's mean
    // yields the win rate for every chosen spell, ultimate and passive item.
    const result=r.outcome==='win'?100:0
    groups(send,{...counts(r.picks,'Победы с картой, %','Победы с предметом, %',result),
      'Победы со сборкой, %':{[names(r.picks).sort().join(' · ')]:result}})
  }
}

export class Telemetry{
  constructor(goal){
    this.goal=goal
    this.metrics=new Metrics()
    this.active=false
    this.finished=false
    this.played=false
    this.lobby=false
  }
  resume(){
    try{
      const saved=JSON.parse(sessionStorage.getItem(storageKey))
      if(saved&&this.metrics.restore(saved.metrics)){
        this.active=true
        this.played=!!saved.played
        this.lobby=true
        this.goal(null,{'Соединение':{'Переподключение':'Да'}})
      }
    }catch{}
  }
  room(r,id,solo){
    if(r.phase==='lobby'){
      if(!this.lobby){
        this.goal('sb_room',{'Комната':{'Роль':r.host===id?'Хост':'Гость'}})
        this.lobby=true
      }
      if(this.active)this.clear()
      return
    }
    if(this.finished&&r.phase==='draft')this.clear()
    if(!this.active&&r.phase==='results')return
    this.active=true
    const m=this.metrics,before=m.picks.length
    m.room(r,id,solo)
    for(let i=before;i<m.picks.length;i++){
      const choices=m.offers[i]
      if(!choices?.length)continue
      this.goal('sb_pick',{'Выбор карты':{'Шаг':i+1,'Карта':cardName(m.picks[i]),
        'Секунд':m.draft[i],'Варианты':names(choices).join(' · ')}})
    }
    if(!this.played&&r.phase==='play'){
      this.played=true
      const report=m.report()
      this.goal('sb_round_start',{'Матч':context(report)})
      draft(this.goal,report)
      if(!m.solo&&m.humans>1)this.goal('sb_pvp')
    }
  }
  frame(state){
    if(this.active&&!this.finished&&this.metrics.frame(state))this.finish()
  }
  sample(values){
    if(this.active&&!this.finished)this.metrics.network(values)
  }
  checkpoint(){
    if(!this.active||this.finished)return
    const metrics=this.metrics.save()
    if(metrics)try{sessionStorage.setItem(storageKey,JSON.stringify({metrics,played:this.played}))}catch{}
  }
  finish(){
    if(!this.active||this.finished)return
    const report=this.metrics.report()
    if(!report)return
    this.finished=true
    this.forget()
    const outcome={left:'Выход',win:'Победа',draw:'Ничья',loss:'Поражение'}[report.outcome]
    this.goal(report.outcome==='left'?'sb_exit':'sb_round_end',
      {'Итог':{'Исход':outcome,'Этап':this.played?'Бой':'Выбор карт','Режим':context(report)['Режим']}})
    if(!this.played)draft(this.goal,report)
    else battle(this.goal,report)
    if(report.outcome==='win')this.goal('sb_win')
  }
  forget(){
    try{sessionStorage.removeItem(storageKey)}catch{}
  }
  clear(){
    this.forget()
    this.metrics.reset()
    this.finished=this.played=this.active=false
  }
  exit(){
    this.finish()
    this.clear()
    this.lobby=false
  }
}
