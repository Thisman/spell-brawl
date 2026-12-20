import {illustration} from './art.js'
import {MapProps} from './map-props.js'
import {pillars,wallRange} from './maps.js'
import * as T from './three.js'
import {mage} from './mage.js'
import {glow,dispose} from './model-parts.js'
import {normalizeOutfit} from './outfit.js'
import {LowArena} from './low-arena.js'
import {LowEffects} from './low-effects.js'
import {Arena} from './arena.js'
import {Effects} from './effects.js'
import {play} from './sound.js'
import {icon} from './icons.js'
import {$,$$,book,keys,esc,clamp,clock,playerName} from './common.js'
import {t,decimal} from './i18n.js'

const {sin,cos,hypot}=Math
const slots=['Mouse0','KeyQ','KeyE','KeyF','KeyR']
const teamColor=(p,me)=>p.team===1?'#52ceff':p.team===2?'#ff6485':p.id===me?'#ffee64':'#ff6c5a'
const point=new T.Vector3()
const status=['stun','silence','root','slow','rage','reflect','phase','ice','haste']

function overview(state,living,me,focus){
  $('#alive').innerHTML=me.team?`<b style="color:#6de3ff">${t('team.blue')} ${living.filter(p=>p.team===1).length}</b><b style="color:#ff7495">${living.filter(p=>p.team===2).length} ${t('team.red')}</b>`:icon('users',18)+' '+living.length+' / '+state.players.length
  $('#zone').innerHTML=icon(state.time<90?'timer':'flame',18)+(state.time<90?t('battle.shrinkIn',{time:clock(90-state.time)}):t('battle.shrinking'))
  $('#frags').innerHTML=icon('skull',18)+me.kills
  $('#watch').textContent=me.alive?'':t('battle.spectating',{name:playerName(focus)})
}
function elimination(item,players){
  const name=id=>{
    const player=players.find(p=>p.id===id)
    return player?esc(playerName(player)):t('battle.lava')
  }
  item.innerHTML=name(item.dataset.owner)+' '+icon('skull',16)+' '+name(item.dataset.target)
}
// Only the renderable scene is staged. Input, HUD and players belong to the match.
function makeScene(software,map){
  const scene=new T.Scene()
  scene.userData.arena=true
  const camera=new T.PerspectiveCamera(56,1,.1,330)
  const arena=new (software?LowArena:Arena)(scene,map)
  const environment=new MapProps(scene,map,software)
  const fx=new (software?LowEffects:Effects)(scene)
  const reticle=new T.Group()
  for(const [r,s,c] of [[.62,.11,0x211144],[.68,.055,0xffffda],[.11,.1,0xffffda]]){
    const o=new T.Mesh(new T.RingGeometry(r-s,r+s,36),new T.MeshBasicMaterial({color:c,transparent:true,opacity:.91,depthWrite:false,side:T.DoubleSide}))
    o.rotation.x=-Math.PI*.5;o.position.y=.045+reticle.children.length*.009
    reticle.add(o)
  }
  scene.add(reticle)
  return {scene,camera,arena,environment,fx,reticle}
}
function releaseScene({scene,arena,environment,fx}){
  fx.dispose()
  environment.dispose()
  arena.dispose()
  dispose(scene)
}
const prepared=new Map()
async function warm(renderer,{scene,camera,arena,fx}){
  if(renderer.software)return
  const {sky,grass,fire}=arena.uniforms
  for(const texture of [sky.value,grass.value,fire.value,fx.sheet])renderer.initTexture?.(texture)
  await renderer.compileAsync?.(scene,camera)
}
export async function prepareArena(renderer,models=[]){
  const software=!!renderer.software
  if(prepared.has(software))return prepared.get(software).ready
  const world=makeScene(software,'arena')
  // Render parts can be compiled now. Player ids and duplicate skins arrive later.
  world.standby=models
  for(const model of models)world.scene.add(model.g)
  const slot={world,ready:warm(renderer,world)}
  prepared.set(software,slot)
  try{
    await slot.ready
  }catch(error){
    if(prepared.get(software)===slot){
      prepared.delete(software)
      releaseScene(world)
    }
    throw error
  }
}
export class Battle{
  constructor(id,send,software,map='arena'){
    this.map=map
    this.id=id
    this.send=send
    const slot=map==='arena'&&prepared.get(!!software)
    if(slot)prepared.delete(!!software)
    Object.assign(this,slot?slot.world:makeScene(software,map))
    this.resize()
    this.keys=new Set()
    this.models=new Map()
    this.yaw=0
    this.pitch=.37
    this.zoom=1
    this.focus=id
    this.lastTime=0
    this.clock=0
    this.enabled=false
    this.touches=new Map()
    this.moveX=this.moveY=0
    this.numbers=[]
    this.shake=0
    this.drag=null
    this.world=$('#world')
    this.look=true
    this.edge=0
    $('#hud').innerHTML=`<div id="vignette"></div>
      <div id="names"></div><div id="damage"></div>
      <div class="topbar"><span id="alive"></span><span id="zone"></span><span id="frags"></span></div>
      <canvas id="radar" width="80" height="80"></canvas><div id="net"></div>
      <div id="feed"></div><div id="count"></div>
      <div id="target"></div><div id="contact"></div><div id="alert"></div><div id="watch"></div>
      <div class="bottom"><div class="health"><b id="hp"></b><span id="hptext"></span></div>
      <div id="bar"></div></div><div id="bag"></div>
      <div id="joystick"><b></b></div><button id="jump" data-control="jump" aria-label="${t('battle.jump')}">↑</button>`
    this.bind()
    this.lookMode(true)
    this.timer=setInterval(()=>this.input(),1000/30)
  }

  resize(){
    this.camera.aspect=innerWidth/innerHeight;this.camera.updateProjectionMatrix()
    this.aim={x:innerWidth*.5,y:innerHeight*.41}
  }
  centerAim(){
    this.aim={x:innerWidth*.5,y:innerHeight*.41}
  }
  lookMode(look){
    this.look=look
    this.edge=0
    this.drag=null
    this.centerAim()
    this.world.classList.toggle('aiming',look)
    $('#target').hidden=!look
    if(!look)this.unlock()
  }
  unlock(){
    this.hadLock=false
    if(document.pointerLockElement===this.world)document.exitPointerLock()
  }
  lock(){
    if(!this.look||document.pointerLockElement||!this.world.requestPointerLock)return
    // Sandboxed embeds can deny lock. Relative mouse deltas and edge turning
    // continue to work without it. A click always shoots on the same frame.
    try{this.world.requestPointerLock()?.catch(()=>{})}catch{}
  }
  turn(dx,dy,scale=1){
    this.yaw+=dx*.0044*scale
    this.pitch=clamp(this.pitch+dy*.0028*scale,.11,1.10)
    this.centerAim()
  }
  clear(){
    this.edge=0
    this.unlock()
    this.keys.clear();this.drag=null
    this.touches.clear();this.moveX=this.moveY=0
    if(this.enabled&&this.me?.alive)this.send({t:'input',x:0,z:0,cast:-1})
    $('#joystick b').style.transform=''
  }
  bind(){
    const controller=this.controller=new AbortController()
    const on=(n,fn)=>window.addEventListener(n,fn,{signal:controller.signal})
    const camera=()=>!$('#game').hidden&&$('#modal').hidden&&!$('#hud').hidden&&!!this.state
    on('blur',()=>this.clear())
    document.addEventListener('pointerlockchange',()=>{
      if(document.pointerLockElement===this.world){
        if(!camera()||!this.look){this.unlock();return}
        this.hadLock=true
        this.edge=0
      }else if(this.hadLock){
        this.hadLock=false
        this.keys.delete('Mouse0')
        if(camera()&&document.hasFocus())$('#nav [data-a="pause"]').click()
      }
    },{signal:controller.signal})
    on('mousemove',e=>{
      if(!camera()||!this.look||this.drag)return
      const locked=document.pointerLockElement===this.world
      if(!locked&&e.target!==this.world){this.edge=0;return}
      if(e.sourceCapabilities?.firesTouchEvents)return
      this.edge=locked?0:e.clientX<5?-1:e.clientX>innerWidth-6?1:0
      this.turn(e.movementX||0,e.movementY||0)
    })
    on('mouseout',e=>{if(!e.relatedTarget)this.edge=0})
    on('keydown',e=>{
      if(!camera())return
      if(e.code==='KeyV'&&!e.repeat){
        this.lookMode(!this.look)
        if(this.look)this.lock()
        return
      }
      if(e.code==='Space'||e.code.startsWith('Arrow'))e.preventDefault()
      if(e.repeat)return
      this.keys.add(e.code)
      const slot=slots.indexOf(e.code)
      if(slot>=0||e.code==='Space'||/^Key[WASD]$/.test(e.code))this.input(slot,e.code==='Space')
      if(e.code==='KeyC'&&this.actor){this.yaw=Math.atan2(-this.actor.x,this.actor.z);this.pitch=.37;this.centerAim()}
    })
    on('keyup',e=>{if(this.keys.delete(e.code)&&/^Key[WASD]$/.test(e.code))this.input()})
    on('contextmenu',e=>{if(e.target.id==='world')e.preventDefault()})
    on('wheel',e=>{if(camera())this.zoom=clamp(this.zoom+Math.sign(e.deltaY)*.095,.7,1.48)})
    on('pointerdown',e=>{
      if(!camera())return
      const control=e.target.closest('[data-control]')?.dataset.control
      if(control){
        const i=+control
        if(i===0){this.keys.add('Mouse0');this.touches.set(e.pointerId,'fire')}
        this.input(Number.isFinite(i)?i:-1,control==='jump')
        return
      }
      if(e.target.id!=='world')return
      if(e.pointerType==='mouse'&&this.look)this.lock()
      if(!this.me?.alive&&e.button===0){this.watch(1);return}
      if(e.pointerType==='touch'){
        if(e.clientX<innerWidth*.42){
          this.touches.set(e.pointerId,'move')
          this.pad=[e.clientX,e.clientY]
          $('#joystick').style.cssText='left:'+e.clientX+'px;top:'+e.clientY+'px'
        }else this.drag={id:e.pointerId,x:e.clientX,y:e.clientY}
      }else if(e.button===2||e.button===1){
        if(!this.look){
          this.drag={id:e.pointerId,x:e.clientX,y:e.clientY}
          this.world.setPointerCapture?.(e.pointerId)
        }
      }else if(e.button===0){
        if(!this.look)this.aim={x:e.clientX,y:e.clientY}
        this.keys.add('Mouse0');this.input(0)
      }
    })
    on('pointermove',e=>{
      if(!camera())return
      if(this.drag?.id===e.pointerId){
        this.turn(e.clientX-this.drag.x,e.clientY-this.drag.y,e.pointerType==='touch'?1.7:1.2)
        this.drag.x=e.clientX;this.drag.y=e.clientY
      }else if(this.touches.get(e.pointerId)==='move'){
        this.moveX=clamp((e.clientX-this.pad[0])/35,-1,1)
        this.moveY=clamp((e.clientY-this.pad[1])/35,-1,1)
        $('#joystick b').style.transform='translate('+this.moveX*30+'px,'+this.moveY*30+'px)'
      }else if(!this.look&&e.pointerType!=='touch')this.aim={x:e.clientX,y:e.clientY}
    })
    const release=e=>{
      if(this.drag?.id===e.pointerId)this.drag=null
      if(this.touches.get(e.pointerId)==='move'){
        this.moveX=this.moveY=0;$('#joystick b').style.transform=''
      }
      if(this.touches.get(e.pointerId)==='fire'||(e.button===0&&e.pointerType!=='touch'))this.keys.delete('Mouse0')
      this.touches.delete(e.pointerId)
    }
    on('pointerup',release);on('pointercancel',release)
  }
  watch(step){
    const live=this.state?.players.filter(p=>p.alive)||[]
    if(live.length)this.focus=live[(live.findIndex(p=>p.id===this.focus)+step+live.length)%live.length].id
  }
  project(x,y,z){
    point.set(x,y,z).project(this.camera)
    return {x:(.5+point.x*.5)*innerWidth,y:(.5-point.y*.5)*innerHeight,ok:point.z<1&&point.z>0}
  }
  aimPoint(){
    const {x,y}=this.aim,cam=this.camera,p=this.actor
    const ray=point.set(x/innerWidth*2-1,1-y/innerHeight*2,.4).unproject(cam).sub(cam.position).normalize()
    const distance=cam.position.y/Math.max(.001,-ray.y)
    let dx=cam.position.x+ray.x*distance-p.x,dz=cam.position.z+ray.z*distance-p.z
    let best=Infinity,lock
    // Pick a body under the cursor before testing the floor behind it.
    for(const q of this.visiblePlayers||this.state.players){
      if(!q.alive||q.id===p.id||(p.team&&q.team===p.team))continue
      const head=this.project(q.x,q.y+1.86,q.z),feet=this.project(q.x,q.y,q.z)
      const size=Math.max(11,(feet.y-head.y)*.46)
      const diff=hypot(head.x-x,clamp(y,head.y,feet.y)-y)
      if(head.ok&&diff<size&&diff<best){best=diff;lock=q}
    }
    if(lock&&this.map==='ruins'){
      const d=hypot(lock.x-p.x,lock.z-p.z)
      if(d>0&&wallRange(p,(lock.x-p.x)/d,(lock.z-p.z)/d,d)<d)lock=null
    }
    if(lock){dx=lock.x-p.x;dz=lock.z-p.z}
    const len=hypot(dx,dz)||.01
    const ax=dx/len,az=dz/len,d=clamp(len,1,36)
    return {ax,az,d,lock}
  }
  input(cast=-1,jump=false){
    if(!this.enabled||!this.actor||!this.me?.alive||$('#game').hidden||!$('#modal').hidden)return
    const key=k=>Number(this.keys.has('Key'+k)), right=key('D')-key('A')+this.moveX,forward=key('W')-key('S')-this.moveY
    const x=right*cos(this.yaw)+forward*sin(this.yaw),z=right*sin(this.yaw)-forward*cos(this.yaw)
    const {ax,az,d}=this.aimPoint()
    this.send({t:'input',x,z,ax,az,d,jump,cast:cast<0&&this.keys.has('Mouse0')?0:cast})
  }
  setupHud(p){
    $('#bar').innerHTML=['bolt',...p.picks.slice(0,4)].map((s,i)=>`<button class="tile skill" data-control="${i}" style="--c:${book[s].color}" aria-label="${book[s].name} (${keys[i]})" title="${book[s].desc}">${illustration(book[s])}<strong></strong><kbd>${keys[i]}</kbd></button>`).join('')
    $('#bag').innerHTML=p.picks.slice(4).map(s=>`<div class="tile passive" role="img" style="--c:${book[s].color}" aria-label="${esc(book[s].name)}" title="${esc(book[s].desc)}">${illustration(book[s])}</div>`).join('')
    this.bars=[...$$('.skill')].map(b=>b.querySelector('strong'))
    this.hudPlayer=p.id
  }
  translate(){
    $('#jump').setAttribute('aria-label',t('battle.jump'))
    if(!this.state)return
    const {players}=this.state
    for(const p of players){
      const model=this.models.get(p.id)
      model.displayName=playerName(p)
      model.label.firstElementChild.textContent=model.displayName
    }
    for(const item of $$('#feed>div'))elimination(item,players)
    for(const {text,e} of this.numbers){
      if(e.kind==='hit'&&e.blocked>0&&e.damage===0)text.textContent=t('battle.shield')
    }
    const focus=players.find(p=>p.id===this.focus)||this.me
    overview(this.state,players.filter(p=>p.alive),this.me,focus)
    this.setupHud(focus)
    this.updateHud(focus)
  }
  ingest(state,prediction){
    this.prediction=prediction
    if(!this.state){
      this.clock=state.time
      const me=state.players.find(p=>p.id===this.id)
      this.yaw=Math.atan2(-me.x,me.z)
      for(const p of state.players){
        const ready=this.standby?.[p.skin]
        const reuse=ready&&ready.outfit===normalizeOutfit(p.outfit)
        const model=reuse?ready:mage(this.scene,p.skin,false,p.outfit)
        if(reuse)this.standby[p.skin]=null
        model.shadow=glow(this.scene,p.x,.03,p.z,'#0b0925',2.55,.76,true)
        model.label=document.createElement('div')
        model.label.className='nametag'
        model.label.style.setProperty('--c',teamColor(p,this.id))
        model.displayName=playerName(p)
        model.label.innerHTML='<span>'+esc(model.displayName)+'</span><div><b></b></div>'
        $('#names').appendChild(model.label)
        model.health=model.label.querySelector('b')
        model.g.rotation.y=Math.atan2(p.ax,p.az)
        this.models.set(p.id,model)
      }
      for(const spare of this.standby||[])if(spare)dispose(spare.g)
      this.standby=null
    }
    this.previous=this.state
    this.state=state;this.lastTime=performance.now()
    this.me=state.players.find(p=>p.id===this.id)
    const events=prediction?prediction.events(state.events):state.events
    this.feedback(events)
    if(this.previous&&state.time>=90&&this.previous.time<90)play('zone')
    for(const e of events){
      const own=e.owner===this.id
      if(e.kind==='death'){
        const item=document.createElement('div')
        item.dataset.owner=e.owner||''
        item.dataset.target=e.target
        elimination(item,state.players)
        $('#feed').prepend(item)
        setTimeout(()=>item.remove(),4000)
        if(own||e.target===this.id)play('death')
      }
    }
    const living=state.players.filter(p=>p.alive)
    if(!living.some(p=>p.id===this.focus)&&living.length){
      this.focus=(living.find(p=>this.me.team===p.team)||living[0]).id
    }
    const p=state.players.find(p=>p.id===this.focus)||this.me
    overview(state,living,this.me,p)
    if(this.hudPlayer!==p.id)this.setupHud(p)
    if(!prediction||!this.enabled)this.updateHud(p)
  }
  updateHud(p){
    // Use the very same simulation step for the camera, health and cooldowns.
    // Avoid writes when only the physics and aim moved.
    const hp=p.hp+' / '+p.maxHp+(p.shield?'   + '+t('battle.shieldAmount',{value:p.shield}):'')
    const health=$('#hptext')
    if(health.textContent!==hp){
      health.textContent=hp
      $('#hp').style.width=100*p.hp/p.maxHp+'%'
    }
    const alert=$('#alert')
    const label=p.outside?t('battle.outside'):status.filter(k=>p[k]).map(k=>t('status.'+k)).join(' · ')
    if(alert.textContent!==label)alert.textContent=label
    $('#hud').classList.toggle('burning',!!p.outside)
    this.cooldowns(p)
  }
  feedback(events){
    if(!events.length)return
    const visuals=events.filter(e=>!e.seen).map(e=>e.kind==='contact'?{...e,kind:'hit'}:e)
    this.fx.push(visuals,this.state)
    for(const e of visuals){
      const own=e.owner===this.id
      if((e.kind==='hit'||e.kind==='heal')&&own){
        const text=document.createElement('b')
        const absorbed=e.blocked>0&&e.damage===0
        text.innerText=e.kind==='heal'?'+'+e.amount:absorbed?t('battle.shield'):'−'+e.damage
        text.style.color=e.kind==='heal'?'#86ff87':absorbed?'#7fdcff':'#fff496'
        $('#damage').append(text)
        this.numbers.push({text,e,start:performance.now()})
      }
      if(e.kind==='hit'&&e.target===this.id){
        play('hurt')
        this.shake=Math.min(.115,e.damage*.005)
        $('#vignette').animate([{opacity:.55},{opacity:0}],240)
      }
      if(e.kind==='hit'&&own){
        play('hit')
        const marker=$('#contact')
        marker.style.left=this.aim.x+'px'
        marker.style.top=this.aim.y+'px'
        marker.animate([{opacity:1,scale:'1.24'},{opacity:1,offset:.46,scale:'1'},{opacity:0,scale:'.84'}],190)
      }
      if(e.kind==='cast'||e.kind==='shoot'){
        this.models.get(e.owner)?.cast()
        if(own)play(e.kind==='shoot'?'shoot':e.spell===this.me.picks[3]?'ult':['fireball','geyser','trail','bomb'].includes(e.spell)?'fire':['ice','frost'].includes(e.spell)?'ice':['blink','swap','portal','rewind'].includes(e.spell)?'warp':['chain','ray'].includes(e.spell)?'shock':'cast')
      }
      if(e.kind==='jump'&&own)play('jump')
    }
  }
  cooldowns(p){
    this.bars.forEach((b,i)=>{
      const value=p.cd[i]
      const text=value>0?(value<1?decimal(value.toFixed(1)):String(Math.ceil(value))):''
      if(b.textContent!==text)b.textContent=text
      b.parentElement.classList.toggle('cooling',value>0)
    })
  }
  countdown(left){
    const text=left>0?Math.ceil(left):''
    if(this.count!==text){
      this.count=text
      if(text)play('count')
      $('#count').textContent=text
      if(text)$('#count').animate([{transform:'scale(1.3)'},{transform:'scale(1)'}],330)
    }
  }
  drawMap(){
    const radar=$('#radar')
    const g=radar.getContext('2d')
    // Keep projection and edge clamping in the original 300-unit coordinate system.
    g.setTransform(radar.width/300,0,0,radar.height/300,0,0)
    const s=5.34
    g.clearRect(0,0,300,300)
    g.save();g.translate(150,150);g.rotate(-this.yaw)
    g.save()
    g.beginPath();g.arc(0,0,s*this.state.radius,0,Math.PI*2)
    g.fillStyle=this.map==='isles'?'#271f48':'#594c90';g.fill()
    g.strokeStyle='#ffda65';g.lineWidth=4;g.stroke();g.clip()
    if(this.map==='isles'){
      g.fillStyle='#cfa77d'
      g.fillRect(-2*s,-16*s,4*s,32*s);g.fillRect(-16*s,-2*s,32*s,4*s)
      for(const [x,z,r] of [[0,0,12],[0,-19.5,4.5],[0,19.5,4.5],[-19.5,0,4.5],[19.5,0,4.5]]){
        g.beginPath();g.arc(x*s,z*s,r*s,0,2*Math.PI);g.fillStyle='#527b73';g.fill();g.lineWidth=2;g.stroke()
      }
    }else if(this.map==='ruins'){
      g.fillStyle='#b9afd0'
      for(const w of pillars)g.fillRect((w.x-w.r)*s,(w.z-w.r)*s,2*w.r*s,2*w.r*s)
    }
    g.restore()
    for(const p of this.visiblePlayers||this.state.players){
      if(!p.alive)continue
      let x=p.x*s,z=p.z*s
      const factor=Math.min(1,138/(hypot(x,z)||1))
      x*=factor;z*=factor
      g.fillStyle=p.id===this.focus?'#fff':teamColor(p,this.id)
      g.strokeStyle='#221744';g.lineWidth=2
      g.beginPath()
      if(p.id===this.focus){
        g.save();g.translate(x,z);g.rotate(this.yaw)
        g.moveTo(0,-18);g.lineTo(13,12);g.lineTo(0,7);g.lineTo(-13,12);g.closePath();g.restore()
      }else g.arc(x,z,9,0,Math.PI*2)
      g.fill();g.stroke()
    }
    g.restore()
  }
  draw(renderer,dt){
    if(!this.state)return
    const state=this.state,prev=this.previous||state
    const time=performance.now()
    const alpha=clamp((time-this.lastTime)/Math.max(28,(state.time-prev.time)*1000),0,1)
    const smooth=(p,i,list)=>{
      const q=list[i]?.id===p.id?list[i]:list.find(q=>q.id===p.id)
      if(!q||hypot(q.x-p.x,q.z-p.z)>3)return p
      const mix=k=>q[k]+(p[k]-q[k])*alpha
      return {...p,x:mix('x'),y:mix('y'),z:mix('z')}
    }
    const projected=this.prediction?.render(time,dt)
    const players=this.visiblePlayers=projected?.players||state.players.map((p,i)=>smooth(p,i,prev.players))
    const shots=projected?.shots||state.shots.map((p,i)=>smooth(p,i,prev.shots))
    const zones=projected?.zones||state.zones
    if(projected){
      if(projected.events.some(e=>e.kind==='contact'&&(e.owner===this.id||e.target===this.id)))this.onImpact?.()
      this.feedback(projected.events)
      this.updateHud(players.find(p=>p.id===this.focus)||this.me)
    }
    this.clock+=dt
    const cam=this.camera, actor=this.actor=players.find(p=>p.id===this.focus)||this.me
    this.yaw+=dt*2.35*(this.keys.has('ArrowRight')-this.keys.has('ArrowLeft')+this.edge)
    this.pitch=clamp(this.pitch+dt*(this.keys.has('ArrowDown')-this.keys.has('ArrowUp')),.11,1.10)
    const pitch=this.pitch,dist=11.17*this.zoom,arm=dist*cos(pitch+.145)
    const jitter=()=>this.shake*(Math.random()-.5)
    cam.position.set(actor.x-arm*sin(this.yaw)+jitter(),actor.y*.57+dist*sin(pitch+.145)+.26+jitter(),actor.z+arm*cos(this.yaw))
    cam.rotation.set(-pitch,-this.yaw,0,'YXZ')
    cam.updateMatrixWorld()
    this.shake*=Math.exp(-dt*12)
    const aim=this.aimPoint()
    $('#target').hidden=!this.look||!this.me.alive
    $('#target').classList.toggle('locked',!!aim.lock)
    this.reticle.visible=this.me.alive
    this.reticle.position.set(actor.x+aim.ax*aim.d,0,actor.z+aim.az*aim.d)
    this.reticle.children[1].material.color.set(aim.lock?'#ff4a42':'#ffffdf')
    const labels=[]
    for(const p of players){
      const m=this.models.get(p.id)
      m.g.visible=m.shadow.visible=p.alive
      m.label.hidden=!p.alive||p.id===this.focus
      if(!p.alive)continue
      m.g.position.set(p.x,p.y,p.z)
      m.shadow.position.set(p.x,.032,p.z)
      const facing=p.id===this.id&&this.enabled?aim:p
      const angle=Math.atan2(facing.ax,facing.az)-m.g.rotation.y
      m.g.rotation.y+=Math.atan2(sin(angle),cos(angle))*(1-Math.exp(-dt*19))
      m.update(this.clock,dt,hypot(p.vx,p.vz),clamp(p.y,0,1))
      if(!m.label.hidden){
        const loc=this.project(p.x,p.y+2.18,p.z)
        m.label.hidden=!loc.ok
        if(loc.ok){
          const width=Math.max(60,m.displayName.length*7+8)
          for(const other of labels.sort((a,b)=>b.y-a.y)){
            if(Math.abs(loc.x-other.x)<(width+other.width)/2&&Math.abs(loc.y-other.y)<28)loc.y=other.y-28
          }
          labels.push({...loc,width})
        }
        m.label.style.transform='translate(-50%,-100%) translate('+loc.x+'px,'+loc.y+'px)'
        m.health.style.width=p.hp*100/p.maxHp+'%'
      }
    }
    this.numbers=this.numbers.filter(({text,e,start})=>{
      const t=(time-start)/820
      if(t>1){text.remove();return false}
      const loc=this.project(e.x,e.y+1.5+t*2,e.z)
      text.style.left=loc.x+'px';text.style.top=loc.y+'px';text.style.opacity=loc.ok?1-t*t:0
      return true
    })
    this.drawMap()
    this.arena.update(this.clock,state.radius)
    this.environment.update(cam,this.clock,state.radius,actor)
    this.fx.update(dt,{...state,players,shots,zones})
    renderer.render(this.scene,this.camera)
  }
  dispose(){
    clearInterval(this.timer)
    this.unlock()
    this.world.classList.remove('aiming')
    this.controller.abort()
    releaseScene(this)
    $('#hud').innerHTML=''
    $('#hud').className=''
  }
}
