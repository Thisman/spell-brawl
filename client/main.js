import * as T from './three.js'
import {icon} from './icons.js'
import {Showcase} from './showcase.js'
import {Raster} from './raster.js'
import {Telemetry,startMetrica} from './telemetry.js'
import {Online} from './online.js'
import {Battle,prepareArena} from './battle.js'
import {prepareIllustrations} from './art.js'
import {terrainMaps} from './terrain.js'
import {atlas as effectAtlas} from './pixel-fx.js'
import {skins,mage} from './mage.js'
import {slots,piece,withPiece,normalizeOutfit,botOutfit} from './outfit.js'
import {play,setVolume,unlock,prepareAudio} from './sound.js'
import * as ui from './views.js'
import {$,$$,clamp,book} from './common.js'

const telemetry=new Telemetry(startMetrica())
let frames=0,netAt=0
addEventListener('pagehide',()=>telemetry.checkpoint())
const invitation=(new URLSearchParams(location.search).get('room')||'').trim().toUpperCase()
function pref(key,value){
  try{
    const store=key==='token'?sessionStorage:localStorage
    if(value===undefined)return store.getItem('spellbrawl.'+key)
    if(value===null)store.removeItem('spellbrawl.'+key)
    else store.setItem('spellbrawl.'+key,value)
  }catch{}
}
const game=$('#game'),menu=$('#menu'),screen=$('#screen'),modal=$('#modal'),hud=$('#hud'),canvas=$('#world'),nameBox=$('#name')
const nav=a=>$('#nav [data-a="'+a+'"]')
let skin=clamp(parseInt(pref('skin'))||0,0,5),mute=pref('mute')==='1'
let outfit=normalizeOutfit(Number(pref('outfit'))),fitting=null
let room=null,id=null,battle=null,lastState=null,solo=null,socket=null,again=false,waitUntil=0,mode=''
let pending=false,modalName='',returnModal='',lastPing,active=!document.hidden
const show=new Showcase(skin,outfit)
let renderer
const config={alpha:true,antialias:true,powerPreference:'high-performance'}
const context=canvas.getContext('webgl2',config)
renderer=context?new T.WebGLRenderer({canvas,context,...config}):new Raster(canvas)
let spin
let quality=1,previous=0,sample=0,sampleCount=0,speed=0
function resize(keepAim=false){
  if(game.hidden){battle?.clear();spin=null;return}
  const target=battle?Math.min(devicePixelRatio,1.45):Math.min(devicePixelRatio,1.65)
  const ratio=quality*Math.min(target,Math.sqrt(2950000/(innerWidth*innerHeight)))
  renderer.setPixelRatio(ratio)
  renderer.setSize(innerWidth,innerHeight,false)
  show.resize(innerWidth,innerHeight);if(keepAim!==true)battle?.resize()
}
addEventListener('resize',resize)
canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();notice('Перезапуск графики…')})
canvas.addEventListener('webglcontextrestored',resize)
resize()
function frame(ms){
  requestAnimationFrame(frame)
  const dt=clamp((ms-previous)/1000,0,.12)
  previous=ms
  if(!active||game.hidden)return
  if(!battle){
    if((!menu.hidden&&modal.hidden)||modalName==='wardrobe')show.render(renderer,ms/1000,dt)
    return
  }
  if(battle.state&&room.phase!=='results'){
    speed+=dt;sampleCount++
    if(ms-sample>1600&&sampleCount>8){
      const fps=sampleCount/speed
      const next=clamp(quality*(fps<23?.72:fps>50?1.12:1),Math.min(1,520/innerWidth),1)
      if(Math.abs(next-quality)>.04){quality=next;resize(true)}
      speed=sampleCount=0;sample=ms
    }
    battle.draw(renderer,dt)
    if(room.phase==='play'){
      frames++
      if(ms-netAt>=1000){
        const links=solo?null:socket.links?.stats()
        telemetry.sample({rtt:solo?0:socket.sampleRTT,directRtt:links?.rtt||0,
          direct:links?.count||0,total:solo?0:socket.others.length,fps:frames*1000/(ms-netAt)})
        frames=0;netAt=ms
      }
    }
  }
}
document.addEventListener('visibilitychange',()=>{
  active=!document.hidden
  frames=0;netAt=performance.now()
  if(active&&socket?.readyState===1)ping()
})
let localMode=pref('mode')==='teams'?'teams':'ffa'
function options(){
  const label=localMode==='ffa'?'Каждый за себя':'5 на 5'
  $('#play-options').innerHTML=`<button data-a="options" title="Выбрать режим игры" aria-label="Режим игры. ${label}">${icon('settings',17)} ${label}</button>`
}
options()
function bindSpin(surface){
  surface.addEventListener('pointerdown',e=>{
    if(!e.isPrimary||mode!=='home')return
    spin=e.clientX
    surface.setPointerCapture(e.pointerId)
  })
  surface.addEventListener('pointermove',e=>{
    if(spin!=null&&e.isPrimary){show.yaw+=(e.clientX-spin)*.012;spin=e.clientX}
  })
  surface.addEventListener('lostpointercapture',()=>spin=null)
}
bindSpin(canvas)
for(const el of $$('[data-icon]')){
  el.innerHTML=icon(el.dataset.icon)
  if(el.title)el.setAttribute('aria-label',el.title)
}
function chooseSkin(i){
  const next=(i+skins.length)%skins.length
  if(next!==skin){skin=next;show.change(skin,outfit);pref('skin',skin)}
  $('#swatches').innerHTML=['#915cff','#418be9','#ff5353','#39d390','#ff80ba','#4a4661'].map((c,i)=>`<button data-a="skin" data-id="${i}" title="${skins[i][4]}" aria-label="${skins[i][4]}" class="swatch" aria-pressed="${i===skin}" style="--col:${c}">${i===skin?icon('check'):''}</button>`).join('')
}
chooseSkin(skin)
nameBox.value=pref('name')||'Магистр Бум'
nameBox.onchange=()=>pref('name',nameBox.value.trim())
function volume(){
  setVolume(mute?0:.6)
  nav('sound').innerHTML=icon(mute?'volume-x':'volume-2')
  nav('sound').title=mute?'Включить звук':'Выключить звук'
  nav('sound').setAttribute('aria-label',nav('sound').title)
}
volume()
for(const event of ['pointerdown','keydown'])window.addEventListener(event,unlock,{capture:true})
document.addEventListener('fullscreenchange',()=>nav('full').innerHTML=icon(document.fullscreenElement?'minimize':'maximize'))
nav('full').hidden=!document.fullscreenEnabled
let toastTimer
function notice(s){
  const t=$('#toast')
  clearTimeout(toastTimer)
  t.hidden=false;t.textContent=s
  toastTimer=setTimeout(()=>t.hidden=true,3200)
}
function send(m){
  const ws=solo||socket
  if(ws?.readyState!==1){
    if(m.t!=='input'&&m.t!=='ping')notice('Нет соединения с сервером')
    return false
  }
  if(m.t==='input'&&ws.bufferedAmount>4096)return false
  ws.send(JSON.stringify(m))
  return true
}
function ping(){
  if(!solo&&socket?.readyState===1)send({t:'ping',ms:Date.now()})
}
function connection(online){
  $('.connection').classList.toggle('online',online)
  $('#status').textContent=online?'В сети':'Без сети'
  if(!online)$('#ping').textContent=''
  $('#reconnecting').hidden=online||(!room&&!pref('token'))||!!solo
}
function connect(){
  socket=new Online(receive,connection)
  const token=pref('token')
  if(token){telemetry.resume();pending=true;send({t:'resume',token})}
  else ping()
  setInterval(()=>{if(!document.hidden&&!solo&&!room)ping()},15000)
}
function closeDialog(){
  if(modalName==='wardrobe'){
    spin=fitting=null
    show.change(skin,outfit)
    modal.classList.remove('dressing')
    menu.hidden=false
    $('#nav').hidden=false
    $('[data-a="customize"]').focus({preventScroll:true})
  }
  modalName=returnModal=''
  modal.hidden=true;modal.innerHTML=''
}
function dialog(name,content){
  if(battle)battle.clear()
  modalName=name
  modal.innerHTML=content
  modal.hidden=false
}
function customize(){
  if(mode!=='home'||pending)return
  fitting=outfit
  menu.hidden=true
  $('#nav').hidden=true
  modal.classList.add('dressing')
  dialog('wardrobe',ui.wardrobe(skin,fitting))
  show.face(-.28)
  bindSpin($('#turntable'))
  $('.gear [aria-pressed="true"]').focus({preventScroll:true})
}
function tryPiece(row,value,cycle){
  const slot=+row.dataset.slot
  fitting=withPiece(fitting,slot,cycle?piece(fitting,slot)+value:value)
  const current=piece(fitting,slot)
  for(const b of row.querySelectorAll('[data-a="piece"]'))b.setAttribute('aria-pressed',+b.dataset.id===current)
  row.querySelector('.gear-label span').textContent=slots[slot].styles[current]
  show.change(skin,fitting,true)
  show.face(slot===1?Math.PI-.17:-.28)
}
function reset(){
  telemetry.exit()
  closeDialog()
  solo?.close();solo=null
  pending=false;room=null;id=null;lastState=null
  if(location.search)history.replaceState(null,'','/')
  pref('token',null)
  screen.innerHTML=''
  connection(true);ping()
  drawUi()
}
function drawUi(){
  const phase=room?.phase||'home'
  const playing=phase==='countdown'||phase==='play'
  if(mode!==phase){
    mode=phase;screen.innerHTML=''
    closeDialog()
    if(playing&&!battle){
      battle=new Battle(id,send,renderer.software,room.map)
      if(!solo)battle.onImpact=()=>socket.expedite()
      sample=performance.now();sampleCount=speed=0
      resize()
    }
    if(!playing&&phase!=='results'&&battle){
      battle.dispose();battle=null;lastState=null
      quality=1;resize()
    }
    if(phase==='play'){netAt=performance.now();frames=0;play('start')}
    if(phase==='results')battle?.clear()
    menu.hidden=phase!=='home'
    screen.hidden=phase==='home'||playing
    hud.hidden=!playing
    canvas.hidden=phase!=='home'&&!battle
    canvas.classList.toggle('gaming',playing)
    $('#shade').hidden=playing
    $('#sky').hidden=playing&&!renderer.software
    nav('pause').hidden=!(playing||phase==='draft')
    nav('book').hidden=playing||phase==='draft'
    nav('help').hidden=playing||phase==='draft'
    $('#nav').classList.toggle('short',phase!=='home')
  }
  if(!room){
    const button=$('[data-a="accept"]')
    if(button)button.hidden=!location.search
    return
  }
  if(phase==='lobby')screen.innerHTML=ui.lobby(room,id)
  if(phase==='draft'){
    const identity=room.code+'-'+room.step
    if(screen.firstElementChild?.dataset.key!==identity){
      screen.innerHTML=ui.draft(room);screen.firstElementChild.dataset.key=identity
    }
    if(room.step<7){
      $('#seconds').textContent=Math.ceil(room.left)+' с'
      $('#timerFill').style.width=clamp(room.left*5,0,100)+'%'
    }else $('#ready').textContent='Готовы '+room.players.filter(p=>p.ready===7).length+' из '+room.players.length
  }
  if(playing){
    battle.enabled=phase==='play'
    battle.countdown(playing&&!battle.enabled?room.left:0)
  }
  if(phase==='results'&&lastState?.winner&&!screen.children.length){
    const p=lastState.players.find(p=>p.id===id),winner=lastState.winner
    play(winner.id===id||p.team&&winner.team===p.team?'win':'lose')
    screen.innerHTML=ui.results(room,lastState,id)
  }
}
function receive(m,prediction){
  switch(m.t){
    case 'pong':
      lastPing=Date.now()
      $('#ping').textContent=clamp(lastPing-m.ms,0,9999)+' мс'
      break
    case 'error':
      pending=false
      if(m.expired)reset()
      notice(m.message)
      break
    case 'welcome':
      pending=false
      if(m.token)pref('token',m.token)
      id=m.id
      if(m.token)history.replaceState(null,'','/?room='+encodeURIComponent(m.code))
      closeDialog();play('join')
      break
    case 'left':
      reset()
      if(m.message)notice(m.message)
      if(again){again=false;enter('quick')}
      break
    case 'room':
      if(room?.phase==='lobby'&&m.phase==='lobby'&&room.players.length<m.players.length)play('join')
      telemetry.room(m,id,!!solo)
      room=m;drawUi()
      break
    case 'state':
      telemetry.frame(m)
      lastState=m
      battle?.ingest(m,prediction)
      if(battle&&!solo&&prediction){
        const net=$('#net'),quality=socket.quality()
        if(net.textContent!==quality)net.textContent=quality
        net.classList.toggle('fast',!!socket.links?.stats().count)
      }
      if(room?.phase==='results')drawUi()
      break
  }
}
async function enter(t,code){
  if(pending||room)return
  const name=nameBox.value.trim()
  if(!name){closeDialog();notice('Введите имя мага');nameBox.focus();return}
  pref('name',name)
  if(t==='quick'){
    pending=true
    try{
      const {solo:start}=await import('./offline.js')
      solo=await start(name,skin,receive,localMode,outfit)

    }catch{pending=false;notice('Не удалось загрузить локальную игру')}
    return
  }
  pending=send({t,name,skin,outfit,mode:localMode,fill:true,code})
}
function handle(a,value,el){
  if(a!=='sound')play(['back','close','exit','leave'].includes(a)?'back':a==='pick'?'pick':'click')
  switch(a){
    case 'options':dialog('options',ui.settings(localMode));break
    case 'local':
      localMode=value;pref('mode',value);options()
      for(const b of $$('.solo-mode button')){
        b.classList.toggle('on',b.dataset.id===value)
        b.setAttribute('aria-pressed',b.dataset.id===value)
      }
      break
    case 'share':{
      const link=new URL('/',location.href)
      link.searchParams.set('room',room.code)
      const fallback=()=>{
        dialog('link',ui.dialog('Ссылка на комнату','<input class="invite-url" readonly aria-label="Ссылка на комнату"><p>Скопируйте ссылку и отправьте друзьям.</p>'))
        $('.invite-url').value=link.href
        $('.invite-url').select()
      }
      if(navigator.clipboard)navigator.clipboard.writeText(link.href).then(()=>notice('Ссылка на комнату скопирована')).catch(fallback)
      else fallback()
      break
    }
    case 'skin':chooseSkin(+value);break
    case 'customize':customize();break
    case 'piece':case 'cycle':tryPiece(el.closest('[data-slot]'),+value,a==='cycle');break
    case 'turn-left':show.face(show.yaw-Math.PI/2);break
    case 'turn-right':show.face(show.yaw+Math.PI/2);break
    case 'turn-around':show.face(show.yaw+Math.PI);break
    case 'save-outfit':
      outfit=fitting
      pref('outfit',outfit)
      closeDialog()
      break
    case 'next':chooseSkin(skin+1);break
    case 'prev':chooseSkin(skin-1);break
    case 'dice':{
      const choose=a=>a[Math.floor(Math.random()*a.length)]
      nameBox.value=choose(['Лорд','Маг','Мистер','Сэр','Дед','Граф'])+' '+choose(['Пузырь','Тыквич','Кабачок','Хлоп','Кекс','Бублик','Сальто','Вжух','Укроп','Шмяк','Сырок'])
      pref('name',nameBox.value);break
    }
    case 'quick':case 'create':enter(a);break
    case 'accept':enter('join',invitation);break
    case 'join':
      dialog('join',ui.dialog('Войти по коду','<form id="joinForm"><p>Введите код комнаты от хоста</p><input id="code" class="ym-disable-keys" maxlength="5" spellcheck="false" autocomplete="off" placeholder="XXXXX" aria-label="Код комнаты"><button class="btn gold" type="submit">Войти</button></form>','join'))
      if(/^[A-Z2-9]{5}$/.test(invitation))$('#code').value=invitation
      $('#code').focus()
      $('#code').oninput=e=>e.target.value=e.target.value.toUpperCase().replace(/[^A-Z0-9]/g,'')
      $('#joinForm').onsubmit=e=>{
        e.preventDefault()
        if($('#code').value.length!==5){notice('В коде должно быть 5 символов');return}
        enter('join',$('#code').value)
      }
      break
    case 'start':case 'lobby':case 'leave':send({t:a});break
    case 'again':again=true;send({t:'leave'});break
    case 'mode':send({t:'settings',mode:value});break
    case 'direct':
      el.disabled=true
      send({t:'direct',direct:el.getAttribute('aria-checked')!=='true'})
      break
    case 'fill':send({t:'settings',fill:!room.fill});break
    case 'team':send({t:'team',team:+value});break
    case 'copy':
      navigator.clipboard?.writeText(room.code).then(()=>notice('Код скопирован')).catch(()=>notice('Код комнаты — '+room.code))
      if(!navigator.clipboard)notice('Код комнаты — '+room.code)
      break
    case 'pick':
      if(performance.now()<waitUntil)return
      waitUntil=performance.now()+165
      send({t:'pick',id:value,step:+el.dataset.step})
      break
    case 'sound':mute=!mute;pref('mute',mute?'1':'0');volume();play('click');break
    case 'full':
      (document.fullscreenElement?document.exitFullscreen():document.documentElement.requestFullscreen()).catch(()=>notice('Полный экран недоступен'))
      break
    case 'help':returnModal=modalName==='pause'?'pause':'';dialog('help',ui.help());break
    case 'book':dialog('book',ui.library(+value||0));break
    case 'pause':returnModal='';dialog('pause',ui.pause(room,!solo));break
    case 'exit':
      dialog('exit',ui.dialog('Покинуть комнату?',`<p>${mode==='lobby'?'Вернуться можно будет по коду, пока остальные в комнате.':'Вернуться в этот бой после выхода не получится.'}</p><footer>${ui.button('close','Остаться')}${ui.button('leave','Выйти','log-out','gold')}</footer>`))
      break
    case 'close':if(returnModal==='pause')handle('pause');else closeDialog();break
  }
}
document.addEventListener('click',e=>{
  if(e.target===modal){handle('close');return}
  const el=e.target.closest('[data-a]')
  if(el&&!el.disabled)handle(el.dataset.a,el.dataset.id,el)
})
window.addEventListener('keydown',e=>{
  if(game.hidden||game.inert||e.repeat)return
  if(e.code==='Escape'){
    if(modalName)handle('close')
    else if(mode==='play'||mode==='countdown'||mode==='draft')handle('pause')
    else if(mode==='lobby')handle('exit')
    return
  }
  if(modalName==='wardrobe'&&['ArrowRight','ArrowLeft'].includes(e.code)){
    const row=e.target.closest('[data-slot]')
    if(row){
      e.preventDefault()
      tryPiece(row,e.code==='ArrowRight'?1:-1,true)
      row.querySelector('[aria-pressed=true]').focus()
      play('click')
    }
    return
  }
  if(modalName||e.target.tagName==='INPUT')return
  if(mode==='home'&&['ArrowRight','ArrowLeft'].includes(e.code))handle(e.code==='ArrowRight'?'next':'prev')
  if(mode==='draft'&&/^Digit[123]$/.test(e.code))$$('.choice')[+e.code.at(-1)-1]?.click()
})
if(/^[A-Z2-9]{5}$/.test(invitation)){
  const accept=document.createElement('button')
  accept.className='btn gold'
  accept.dataset.a='accept'
  accept.textContent='Войти в '+invitation
  const quick=$('[data-a="quick"]')
  quick.before(accept)
  quick.classList.remove('gold')
  quick.classList.add('invited-quick')
  const goBack=()=>{quick.classList.add('gold');accept.remove();quick.classList.remove('invited-quick');$('[data-a="join"]').hidden=false}
  $('[data-a="join"]').hidden=true
  const observer=new MutationObserver(()=>{if(accept.hidden){goBack();observer.disconnect()}})
  observer.observe(accept,{attributes:true,attributeFilter:['hidden']})
}
drawUi()

// Let the loading animation advance between CPU-heavy batches. Each milestone
// follows real work, and the prepared scene is handed directly to the first match.
const nextFrame=()=>new Promise(requestAnimationFrame)
export async function prepareGame(progress){
  const models=[],group=new T.Group()
  progress(15,'Собираем магов…')
  for(let i=0;i<skins.length;i++){
    await nextFrame()
    show.prepareSkin(i,outfit)
    // Warm the saved look and one likely bot per other colour. Seat zero is human.
    models.push(mage(group,i,false,i===skin?outfit:botOutfit(i||skins.length)))
    progress(15+Math.round(24*(i+1)/skins.length),'Собираем магов…')
  }
  await nextFrame()
  terrainMaps('arena')
  progress(50,'Готовим эффекты…')
  await nextFrame()
  effectAtlas()
  progress(60,'Готовим арену…')
  await nextFrame()
  await prepareArena(renderer,models)
  await renderer.compileAsync?.(show.scene,show.camera)
  const cards=Object.values(book)
  for(let i=0;i<cards.length;i+=12){
    progress(75+Math.round(15*i/cards.length),'Рисуем заклинания…')
    await nextFrame()
    await prepareIllustrations(cards.slice(i,i+12))
  }
  progress(90,'Загружаем ресурсы…')
  await prepareAudio()
}

export async function firstFrame(){
  let ms
  do{ms=await nextFrame()}while(game.hidden||!active)
  show.render(renderer,ms/1000,0)
  previous=ms
  connect()
  requestAnimationFrame(frame)
}
