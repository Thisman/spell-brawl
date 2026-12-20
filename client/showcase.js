import * as T from './three.js'
import {paint} from './surfaces.js'
import {mage} from './mage.js'
import {group,mesh,bake,bar,ball,rings,glow,dispose} from './model-parts.js'

const {sin,cos,PI}=Math
function platform(scene){
  const base=group(scene),land=group(base),lights=group(base)
  let seed=44422
  const rand=()=>((seed=seed*16807%2147483647)/2147483647)
  const pick=a=>a[Math.floor(rand()*a.length)]
  // Broken basalt rim under the moss, purple crystals, and tiny blades of grass.
  rings(land,'#4a3e56',[[-2,0],[-.65,1.4,1.4,0,0,.1],[-.21,1.63,1.65],[-.145,0]],15,0,'rock')
  for(let i=0;i<24;i++){
    const a=PI*i/12,x=sin(a)*1.46,z=cos(a)*1.46
    const h=.55+rand()*.65
    const o=paint(ball(land,pick(['#4a3b54','#64546b','#64516a','#655c7b']),x,-.18-h*.58,z,.43,h,.46),'rock')
    o.rotation.y=a+rand()*.65
    o.rotation.x=-rand()*.29
    paint(ball(land,pick(['#67814d','#7f983e','#799447']),x,-.235,z,.42,.18,.44,1),'moss')
  }
  rings(land,'#809343',[[-.224,1.82],[-.13,1.72],[-.114,0]],20,0,'moss')
  rings(land,'#625972',[[-.18,1.34],[-.12,1.35],[-.043,1.3],[-.043,0]],18,0,'paving')
  rings(land,'#938a9d',[[-.077,1.235],[-.009,1.185],[-.009,0]],18,0,'paving')
  rings(land,'#695974',[[-.006,1.102],[-.006,.85]],18,0,'paving')
  for(const r of [.847,1.115,1.344]){
    rings(lights,'#ffcb59',[[r>1.3?-.132:-.004,r],[r>1.3?-.106:-.004,r-.018]],18)
  }
  for(let i=0;i<18;i++){
    const a=i*PI/9+.08,x=sin(a),z=cos(a)
    for(const dir of [-1,1]){
      bar(lights,'#ffd164',[x*.9,-.002,z*.9],[x*1.04+dir*z*.07,-.002,z*1.04-dir*x*.07],.011)
      bar(lights,'#ffd164',[x*1.04,-.002,z*1.04],[x*.96+dir*z*.036,-.002,z*.96-dir*x*.036],.008)
    }
  }
  for(let i=0;i<127;i++){
    const a=rand()*PI*2,r=1.38+rand()*.41,x=r*sin(a),z=r*cos(a)
    if(i%5===1)paint(ball(land,pick(['#4d4360','#675675','#534163']),x,-.084,z,.06+rand()*.15,.06+rand()*.095,.135),'rock')
    else for(let j=0;j<4;j++){
      const h=rand()**2*.22+.086
      bar(land,pick(['#9ccc4c','#76b041','#508448','#6c9b36']),[x,-.134,z],[x+(rand()-.5)*.23,-.145+h,z+(rand()-.5)*.18],.035,0,4)
    }
  }
  for(const [x,z,height,tilt] of [[-1.42,.37,.45,.32],[-1.59,.48,.29,.62],[-1.34,.66,.23,-.14],[1.49,-.41,.63,-.31],[1.3,-.17,.41,.13],[1.62,-.13,.37,-.64]]){
    const c=group(land,x,-.18,z)
    c.rotation.z=tilt
    rings(c,'#bf7cea',[[0,.24*height],[.79*height,.19*height],[height,0]],5,0,'facet')
    glow(base,x-tilt*.35,height*.43,z+.09,'#cd7eff',height*1.8,.44)
  }
  bake(land);bake(lights,true)
  glow(base,0,.008,0,'#160627',1.93,.98,true)
  for(const s of [-1,1])glow(base,s*.185,.012,.06,'#220c34',.67,.96,true)
  return base
}
export class Showcase{
  constructor(skin,outfit=0){
    const scene=this.scene=new T.Scene()
    this.camera=new T.PerspectiveCamera(29,1,.05,110)
    this.camera.position.set(0,2.52,7)
    this.camera.lookAt(0,1.105,0)
    this.stage=platform(scene)
    this.stage.userData.staticBackdrop=true
    scene.add(new T.HemisphereLight(0xfff1ee,0xc0a1d9,1.55))
    const sun=new T.DirectionalLight(0xffebd5,2.35)
    sun.position.set(-4,7,5);scene.add(sun)
    const rim=new T.DirectionalLight(0xffb16d,3.8)
    rim.position.set(2,3,-4);scene.add(rim)
    const fill=new T.DirectionalLight(0xb6cbf0,.84)
    fill.position.set(3,3,2);scene.add(fill)
    const a=new T.PointLight(0x81efff,1.16,1.75)
    a.position.set(.9,1.8,.93);scene.add(a)
    this.yaw=-.28
    this.turn=0
    this.heroes=new Map()
    this.change(skin,outfit)
    this.sparks=[]
    for(let i=0;i<46;i++){
      const o=mesh(scene,new T.OctahedronGeometry(1),i%4?'#ffe386':'#fff')
      const r=1+Math.random()*1.34
      this.sparks.push([o,r,Math.random()*6.28,Math.random()*3])
    }
  }
  prepareSkin(skin,outfit=0){
    // Keep at most one assembled preview per colour, even when trying every outfit.
    const previous=this.heroes.get(skin)
    if(!previous||previous.outfit!==outfit){
      if(previous)dispose(previous.g)
      const hero=mage(this.scene,skin,true,outfit)
      hero.g.removeFromParent()
      this.heroes.set(skin,hero)
    }
    return this.heroes.get(skin)
  }
  change(skin,outfit=0,preview=false){
    this.hero?.g.removeFromParent()
    this.hero=this.prepareSkin(skin,outfit)
    this.scene.add(this.hero.g)
    if(preview)return
    this.turn=.65
    this.yaw=-.28
  }
  face(angle){
    const delta=this.yaw+this.turn-angle
    this.turn=Math.atan2(sin(delta),cos(delta))
    this.yaw=angle
  }
  resize(w,h){
    // Leave room for the staff at any rotation, including on landscape tablets.
    const cam=this.camera, scale=Math.min(h*.91,w*.5)
    const x=.73,y=.49
    cam.setViewOffset(scale,scale,scale*.5-w*x,scale*.5-h*y,w,h)
    cam.updateProjectionMatrix()
  }
  render(renderer,t,dt){
    this.turn*=Math.exp(-dt*9)
    this.hero.g.rotation.y=this.yaw+Math.sin(t*.86)*.067+this.turn
    this.hero.update(t,dt)
    this.sparks.forEach(([o,r,a,f],i)=>{
      const h=(f+t*.13)%3.1
      o.position.set(cos(a+t*.115)*r,h-.12,sin(a+t*.115)*r)
      o.scale.setScalar((.005+.009*Math.sin(h*PI*.32))*(.68+sin(t*3+i)*.3))
      o.scale.y*=i%6?1.33:2.6
    })
    renderer.render(this.scene,this.camera)
  }
}
