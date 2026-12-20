import {illustration} from './art.js'
import {icon} from './icons.js'
import {skins} from './mage.js'
import {slots,piece} from './outfit.js'
import {outfitIcon} from './outfit-art.js'
import {book,keys,esc,clock,playerName} from './common.js'
import {spells,ults,items,basic} from './catalog.js'
import {t,seconds} from './i18n.js'

export const button=(a,label,ic,style='')=>`<button class="btn ${style}" data-a="${a}">${ic?icon(ic):''}${label}</button>`
export const small=(a,ic,title)=>`<button class="square" title="${title}" aria-label="${title}" data-a="${a}">${icon(ic)}</button>`
export const dialog=(title,body,style='')=>`<section class="panel ${style}" role="dialog" aria-modal="true" aria-label="${title}"><header><h2>${title}</h2>${small('close','x',t('action.close'))}</header>${body}</section>`

function modeButtons(mode,action,disabled=false){
  return [['ffa','swords'],['teams','users']].map(([key,ic])=>
    `<button class="tab ${mode===key?'on':''}" data-a="${action}" data-id="${key}" aria-pressed="${mode===key}" ${disabled?'disabled':''}>${icon(ic,19)}${t('mode.'+key)}</button>`
  ).join('')
}
export function settings(mode) {
  return dialog(t('mode.title'),`
    <div class="row switches solo-mode">${modeButtons(mode,'local')}</div>
    ${button('close',t('action.done'),'','gold')}`,'game-settings')
}

export function wardrobe(skin,outfit){
  const rows=slots.map(({name,styles},slot)=>{
    const active=piece(outfit,slot)
    const options=styles.map((style,i)=>
      `<button data-a="piece" data-id="${i}" title="${style}" aria-label="${style}" aria-pressed="${i===active}">${outfitIcon(slot,i,skins[skin])}<i>${icon('check')}</i></button>`
    ).join('')
    return `<div class="gear" role="group" aria-label="${name}" data-slot="${slot}">
      <div class="gear-label"><b>${name}</b><span aria-live="polite">${styles[active]}</span></div>
      <div class="gear-options">
        <button data-a="cycle" data-id="-1" aria-label="${t('wardrobe.previous',{slot:name})}">${icon('chevron-left')}</button>
        ${options}
        <button data-a="cycle" data-id="1" aria-label="${t('wardrobe.next',{slot:name})}">${icon('chevron-right')}</button>
      </div>
    </div>`
  }).join('')
  return `<section class="fitting" role="dialog" aria-modal="true" aria-label="${t('wardrobe.title')}">
    <div class="panel wardrobe">
      <header><h2>${icon('sparkles')}${t('wardrobe.title')}</h2>${small('close','x',t('wardrobe.close'))}</header>
      ${rows}
      <footer>${button('close',t('action.cancel'))}${button('save-outfit',t('action.save'),'check','gold')}</footer>
    </div>
    <div id="turntable"></div>
    <div class="turn-buttons">
      ${small('turn-left','chevron-left',t('wardrobe.left'))}
      ${button('turn-around',t('wardrobe.turn'),'rotate-cw')}
      ${small('turn-right','chevron-right',t('wardrobe.right'))}
    </div>
  </section>`
}

function avatar(p){
  const palette=skins[p.skin]||skins[0]
  const label=[palette[4],...slots.map(({styles},i)=>styles[piece(p.outfit,i)])].join(' · ')
  return `<span class="avatar" style="--s:${palette[0]}" title="${label}" role="img" aria-label="${label}">${outfitIcon(0,piece(p.outfit,0),palette)}</span>`
}
const teamName=team=>t(team===1?'team.blue':'team.red')

export function lobby(room,id){
  const host=room.host===id,teams=room.mode==='teams',myTeam=room.players.find(p=>p.id===id)?.team
  const side=(list,team=0)=>`<div class="roster side${team}">${team?`<div class="team-title">${teamName(team)}<button data-a="team" data-id="${team}" ${team===myTeam?'disabled':''}>${team===myTeam?t('room.yourTeam'):t('room.switchTeam')+' '+icon('arrow-right',15)}</button></div>`:''}
  ${Array.from({length:5},(_,i)=>{
    const p=list[i]
    return p?`<div class="member ${p.id===id?'you':''}">${avatar(p)}<b>${esc(playerName(p))}</b>${p.id===id?`<small>${t('player.you')}</small>`:''}${p.id===room.host?icon('crown',19):''}${p.online?'':icon('wifi-off',18)}</div>`:
    `<div class="member vacant">${room.fill?icon('bot',20)+' '+t('room.bot'):icon('plus',18)+' '+t('room.open')}</div>`
  }).join('')}</div>`
  return `<section class="panel lobby"><header><div><h2>${t('room.title')} <span class="tag">${room.players.length} / 10</span></h2></div>
  <button class="share" data-a="share">${icon('link-2',18)}${t('room.copyLink')}</button>
  <div class="roomcode"><small>${t('room.code')}</small><button data-a="copy" title="${t('room.copyCode')}">${room.code} ${icon('copy',18)}</button></div></header>
  <div class="row switches">${modeButtons(room.mode,'mode',!host)}</div>
  <div class="columns">${teams?[1,2].map(n=>side(room.players.filter(p=>p.team===n),n)).join(''):side(room.players.slice(0,5))+side(room.players.slice(5))}</div>
  <div class="room-options"><button class="toggle" role="switch" aria-checked="${room.fill}" data-a="fill" ${host?'':'disabled'}><span></span>${t('room.fill')}</button>
  ${typeof RTCPeerConnection==='function'?`<div class="direct-option"><button class="toggle" role="switch" aria-checked="${!!room.players.find(p=>p.id===id)?.direct}" data-a="direct" aria-describedby="direct-note"><span></span>${t('room.direct')}</button><small id="direct-note">${t('room.directNote')}</small></div>`:''}</div>
  <footer>${button('exit',t('action.leave'),'log-out')}${host?button('start',t('room.start'),'swords','gold'):`<span>${t('room.wait')}</span>`}</footer></section>`
}
function spell(c){
  return `<article style="--c:${c.color}"><i>${illustration(c)}</i><div><strong>${c.name} ${c.cd?'<small> · '+seconds(c.cd)+'</small>':''}</strong><p>${c.desc}</p></div></article>`
}
export function library(tab=0){
  const tabs=['book.spells','book.ults','book.items'].map((key,i)=>
    `<button data-a="book" data-id="${i}" class="tab ${i===tab?'on':''}">${t(key)}</button>`
  ).join('')
  return dialog(t('book.title'),`<div class="row switches">${tabs}</div><div class="library">${[[basic,...spells],ults,items][tab].map(spell).join('')}</div>`,'codex')
}
export function help(){
  const controls=[
    ['W A S D','help.move'],[t('key.space'),'help.jump'],[t('key.mouse'),'help.aim'],[keys[0],'help.shoot'],
    [keys.slice(1,4).join(' '),'help.spell'],[keys[4],'help.ult'],['V','help.cursor'],[t('key.rmb'),'help.drag'],
    ['← ↑ ↓ →','help.camera'],[t('key.wheel'),'help.zoom'],['C','help.center'],['Esc','help.menu']
  ]
  return dialog(t('help.title'),`
    <p>${t('help.goal')}</p>
    <div class="instructions">${controls.map(([key,action])=>`<div><kbd>${key}</kbd><span>${t(action)}</span></div>`).join('')}</div>
    <p class="note">${t('help.touch')}</p>
    <p>${t('help.online')}</p>
    <p>${t('help.quick')}</p>
    <p>${t('help.analytics')}</p>`,'guide')
}
export function pause(room,online){
  return dialog(t('pause.title'),`<p>${t(online?'pause.online':'pause.offline')}</p>
  ${room?.picks?.length?`<div class="loadout">${room.picks.map((id,i)=>'<div><kbd>'+(keys[i+1]||icon('gem',15))+'</kbd>'+spell(book[id])+'</div>').join('')}</div>`:''}
  <footer>${button('exit',t('action.leave'),'log-out')}${button('help',t('pause.controls'),'gamepad-2')}${button('close',t('pause.resume'),'','gold')}</footer>`,'pause')
}
export function draft(room){
  const s=room.step,wait=s>=7,passive=s>3
  const heading=t(wait?'draft.ready':s===3?'draft.ult':passive?'draft.item':'draft.spell')
  const ribbon=Array.from({length:7},(_,i)=>{
    const card=book[room.picks[i]]
    const title=card?card.name+' — '+card.desc:(keys[i+1]||t('category.item'))
    return `<div class="cell ${i===s?'now':''} ${card?'chosen':''}" style="--c:${card?.color||'#ffd353'}" title="${esc(title)}">${card?illustration(card):keys[i+1]||icon('gem',19)}</div>`
  }).join('')
  return `<section class="draft"><div class="row ribbon">${ribbon}</div><h1>${heading}</h1>
   ${wait?`<p>${t('draft.wait')}</p><div id="ready"></div>`:`
   <div class="step">${t('draft.step',{step:s+1,total:7})}　·　${passive?t('draft.passive'):t('draft.key',{key:keys[s+1]})}</div>
   <div class="cards">${room.choices.map((key,i)=>{
     const c=book[key]
     return `<button class="choice" style="--c:${c.color}" data-a="pick" data-step="${s}" data-id="${key}">
       <small>${c.category}</small><div class="art">${illustration(c)}</div>
       <div class="description"><b>${c.name}</b><p>${c.desc}</p></div>
       <div class="cooldown">${icon(c.cd?'timer':'sparkles',18)} ${c.cd?seconds(c.cd):t('draft.permanent')}<kbd>${i+1}</kbd></div></button>`
   }).join('')}</div>
   <div class="timebar row">${icon('timer',19)}<span id="seconds"></span><div><b id="timerFill"></b></div></div>
   `}</section>`
}
export function results(room,state,id){
  const winner=state.winner,p=state.players.find(p=>p.id===id)
  const won=winner.id===id||p.team&&winner.team===p.team
  const draw=!winner.id&&!winner.team
  const title=t(draw?'results.draw':won?'results.win':'results.end')
  const label=draw?t('results.none'):winner.id
    ?t('results.last',{name:esc(playerName(state.players.find(p=>p.id===winner.id)||winner))})
    :t('results.team',{team:teamName(winner.team)})
  const list=[...state.players].sort((a,b)=>Number(b.alive)-Number(a.alive)||b.kills-a.kills||b.hp-a.hp)
  return `<section class="panel results"><h1>${icon('trophy',36)} ${title}</h1><p>${label}　·　${clock(state.time)}</p>
  <div class="score"><div class="scorehead"><span>${t('results.mage')}</span><span>${t('results.kills')}</span><span>${t('results.health')}</span></div>
  ${list.map(p=>`<div class="${p.id===id?'you':''}"><span style="color:${['#fff','#72dbff','#ff7c91'][p.team]}">${p.alive?icon('crown',16):icon('skull',16)}${esc(playerName(p))}${p.id===id?' · '+t('player.you'):''}</span><b>${p.kills}</b><b>${p.hp}</b></div>`).join('')}</div>
  <footer>${button('leave',t('action.menu'),'log-out')}${room.quick?button('again',t('results.again'),'rotate-cw','gold'):id===room.host?button('lobby',t('results.room'),'users','gold'):`<span>${t('results.wait')}</span>`}</footer></section>`
}
