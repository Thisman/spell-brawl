import {illustration,landscape} from './art.js'
import {maps} from './maps.js'
import {icon} from './icons.js'
import {skins} from './mage.js'
import {book,keys,esc,clock} from './common.js'
import {spells,ults,items,basic} from './catalog.js'

export const button=(a,label,ic,style='')=>`<button class="btn ${style}" data-a="${a}">${ic?icon(ic):''}${label}</button>`
export const small=(a,ic,title)=>`<button class="square" title="${title}" aria-label="${title}" data-a="${a}">${icon(ic)}</button>`
export const dialog=(title,body,style='')=>`<section class="panel ${style}" role="dialog" aria-modal="true" aria-label="${title}"><header><h2>${title}</h2>${small('close','x','Закрыть')}</header>${body}</section>`

export function settings(map,mode) {
  return dialog('Карта и режим',`
    <div class="map-list">${maps.map(m=>`<button data-a="local-map" data-id="${m.id}" aria-pressed="${map===m.id}">
      ${landscape(m.id)}<b>${m.name}</b></button>`).join('')}</div>
    <p id="map-hint">${maps.find(m=>m.id===map).hint}</p>
    <div class="row switches solo-mode">
      ${[['ffa','Каждый за себя','swords'],['teams','5 на 5','users']].map(([key,title,ic])=>`<button class="tab ${mode===key?'on':''}" data-a="local" data-id="${key}" aria-pressed="${mode===key}">${icon(ic,19)}${title}</button>`).join('')}
    </div>
    ${button('close','Готово','','gold')}`,'game-settings')
}

export function lobby(room,id){
  const host=room.host===id,teams=room.mode==='teams',myTeam=room.players.find(p=>p.id===id)?.team
  const side=(list,team=0)=>`<div class="roster side${team}">${team?`<div class="team-title">${team===1?'Синие':'Красные'}<button data-a="team" data-id="${team}" ${team===myTeam?'disabled':''}>${team===myTeam?'Вы здесь':'Перейти '+icon('arrow-right',15)}</button></div>`:''}
  ${Array.from({length:5},(_,i)=>{
    const p=list[i]
    return p?`<div class="member ${p.id===id?'you':''}"><span class="avatar" style="--s:${skins[p.skin][0]}">${icon('user-round',18)}</span><b>${esc(p.name)}</b>${p.id===id?'<small>Вы</small>':''}${p.id===room.host?icon('crown',19):''}${p.online?'':icon('wifi-off',18)}</div>`:
    `<div class="member vacant">${room.fill?icon('bot',20)+' Бот':icon('plus',18)+' Свободно'}</div>`
  }).join('')}</div>`
  return `<section class="panel lobby"><header><div><h2>Комната <span class="tag">${room.players.length} / 10</span></h2></div>
  <button class="share" data-a="share">${icon("link-2",18)}Скопировать ссылку</button>
  <div class="roomcode"><small>Код комнаты</small><button data-a="copy" title="Скопировать код">${room.code} ${icon('copy',18)}</button></div></header>
  <div class="row switches">${[['ffa','Каждый за себя','swords'],['teams','5 на 5','users']].map(([key,title,ic])=>`<button class="tab ${room.mode===key?'on':''}" data-a="mode" data-id="${key}" ${host?'':'disabled'}>${icon(ic,19)}${title}</button>`).join('')}</div>
  <div class="row switches maps" aria-label="Карта">${maps.map(m=>`<button class="tab ${m.id===(room.map||'arena')?'on':''}" data-a="map" data-id="${m.id}" title="${m.hint}" ${host?'':'disabled'}>${landscape(m.id)}${m.name}</button>`).join('')}</div>
  <div class="columns">${teams?[1,2].map(n=>side(room.players.filter(p=>p.team===n),n)).join(''):side(room.players.slice(0,5))+side(room.players.slice(5))}</div>
  <div class="room-options"><button class="toggle" role="switch" aria-checked="${room.fill}" data-a="fill" ${host?'':'disabled'}><span></span>Заполнить свободные места ботами</button>
  ${typeof RTCPeerConnection==='function'?`<div class="direct-option"><button class="toggle" role="switch" aria-checked="${!!room.players.find(p=>p.id===id)?.direct}" data-a="direct" aria-describedby="direct-note"><span></span>Прямая связь с игроками</button><small id="direct-note">Быстрый обмен командами. Играйте с теми, кому доверяете.</small></div>`:''}</div>
  <footer>${button('exit','Выйти','log-out')}${host?button('start','Начать бой','swords','gold'):'<span>Ждём старта от хоста…</span>'}</footer></section>`
}
function spell(c){
  return `<article style="--c:${c.color}"><i>${illustration(c)}</i><div><strong>${c.name} ${c.cd?'<small> · '+String(c.cd).replace('.',',')+' с</small>':''}</strong><p>${c.desc}</p></div></article>`
}
export function library(tab=0){
  return dialog('Книга заклинаний',`<div class="row switches">${['Заклинания','Ульты','Предметы'].map((l,i)=>`<button data-a="book" data-id="${i}" class="tab ${i===tab?'on':''}">${l}</button>`).join('')}</div><div class="library">${[[basic,...spells],ults,items][tab].map(spell).join('')}</div>`,'codex')
}
export function help(){
  return dialog('Как играть',`
    <p>Останьтесь последним магом или последней командой на арене. Через 90 секунд круг начнёт сужаться. Лава за его пределами отнимает здоровье. На островах держитесь мостов или перепрыгивайте через туман. В руинах за колоннами можно спрятаться от снарядов и лучей.</p>
    <div class="instructions">${[['W A S D','Бежать'],['Пробел','Прыгнуть'],['Мышь','Осматриваться и наводить прицел. Клик по арене закрепляет мышь в игре'],['ЛКМ','Стрелять искрами, можно удерживать'],['Q E F','Применить заклинание'],['R','Применить ульту'],['V','Переключаться между обзором мышью и свободным курсором'],['ПКМ','В режиме курсора удерживать для поворота камеры'],['← ↑ ↓ →','Поворачивать камеру с клавиатуры'],['Колесо','Приблизить или отдалить камеру'],['C','Повернуть камеру к центру круга'],['Esc','Меню и описание способностей']].map(([k,v])=>'<div><kbd>'+k+'</kbd><span>'+v+'</span></div>').join('')}</div>
    <p class="note">На сенсорном экране ведите пальцем слева для движения и справа для поворота камеры. Касайтесь кнопок заклинаний, чтобы атаковать по прицелу.</p>
    <p>В сетевой игре под мини-картой видно, сколько игроков подключено напрямую и сколько времени сигнал идёт туда и обратно. Если прямой связи нет, команды идут через сервер. При попадании здоровье и движение меняются сразу. Сервер сверяет результат и подтверждает выбывание.</p>
    <p>Быстрая игра запускает бой с девятью ботами. Маны нет. После применения дождитесь перезарядки. Три выбранных предмета действуют автоматически.</p>
    <p>Игра использует Яндекс Метрику для анализа боёв и настройки баланса.</p>`,'guide')
}
export function pause(room,online){
  return dialog('Меню боя',`<p>${online?'Бой продолжается, пока меню открыто.':'Во время просмотра бой продолжается.'}</p>
  ${room?.picks?.length?`<div class="loadout">${room.picks.map((id,i)=>'<div><kbd>'+(keys[i+1]||icon('gem',15))+'</kbd>'+spell(book[id])+'</div>').join('')}</div>`:''}
  <footer>${button('exit','Выйти','log-out')}${button('help','Управление','gamepad-2')}${button('close','В бой','','gold')}</footer>`,'pause')
}
export function draft(room){
  const s=room.step,wait=s>=7,passive=s>3
  const heading=wait?'Ваш маг готов!':s===3?'Выберите ульту':passive?'Выберите предмет':'Выберите заклинание'
  const ribbon=Array.from({length:7},(_,i)=>{
    const card=book[room.picks[i]]
    return `<div class="cell ${i===s?'now':''} ${card?'chosen':''}" style="--c:${card?.color||'#ffd353'}" title="${card?card.name+' — '+card.desc:(keys[i+1]||'Предмет')}">${card?illustration(card):keys[i+1]||icon('gem',19)}</div>`
  }).join('')
  return `<section class="draft"><div class="row ribbon">${ribbon}</div><h1>${heading}</h1>
   ${wait?`<p>Ждём остальных игроков</p><div id="ready"></div>`:`
   <div class="step">Шаг ${s+1} из 7　·　${passive?'Пассивный эффект':'Клавиша '+keys[s+1]}</div>
   <div class="cards">${room.choices.map((key,i)=>{
     const c=book[key]
     return `<button class="choice" style="--c:${c.color}" data-a="pick" data-step="${s}" data-id="${key}">
       <small>${c.category}</small><div class="art">${illustration(c)}</div>
       <div class="description"><b>${c.name}</b><p>${c.desc}</p></div>
       <div class="cooldown">${icon(c.cd?'timer':'sparkles',18)} ${c.cd?c.cd+' с':'Постоянно'}<kbd>${i+1}</kbd></div></button>`
   }).join('')}</div>
   <div class="timebar row">${icon('timer',19)}<span id="seconds"></span><div><b id="timerFill"></b></div></div>
   `}</section>`
}
export function results(room,state,id){
  const winner=state.winner,p=state.players.find(p=>p.id===id)
  const won=winner.id===id||p.team&&winner.team===p.team
  const draw=!winner.id&&!winner.team
  const title=draw?'Ничья':won?'Победа!':'Бой окончен'
  const label=draw?'Никто не выжил':winner.id?'Последний маг — '+esc(winner.name):'Победила команда «'+winner.name+'»'
  const list=[...state.players].sort((a,b)=>Number(b.alive)-Number(a.alive)||b.kills-a.kills||b.hp-a.hp)
  return `<section class="panel results"><h1>${icon('trophy',36)} ${title}</h1><p>${label}　·　${clock(state.time)}</p>
  <div class="score"><div class="scorehead"><span>Маг</span><span>Выбито</span><span>Здоровье</span></div>
  ${list.map(p=>`<div class="${p.id===id?'you':''}"><span style="color:${['#fff','#72dbff','#ff7c91'][p.team]}">${p.alive?icon('crown',16):icon('skull',16)}${esc(p.name)}${p.id===id?' · Вы':''}</span><b>${p.kills}</b><b>${p.hp}</b></div>`).join('')}</div>
  <footer>${button('leave','Главное меню','log-out')}${room.quick?button('again','Ещё бой','rotate-cw','gold'):id===room.host?button('lobby','В комнату','users','gold'):'<span>Ждём хоста…</span>'}</footer></section>`
}
