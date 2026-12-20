import * as THREE from './three.js'
import {islandDistance} from './maps.js'
import {atlas,width,tile,frames,FIRE,STAR,FLASH,HEAL,fallingRock,singularity,nova,Scars} from './pixel-fx.js'

const {sin,cos,hypot,min,max,atan2,PI}=Math, TAU=2*PI
const white='#fff6d2',ice='#80edff',dark='#5b297a',gold='#ffd454'
const colors=new Map(), limit=3072*9
const warnings=new Set(['quake','meteor','bomb','geyser'])

// All particles and telegraphs share one dynamic triangle buffer.
export class LowEffects {
  constructor(scene){
    this.clock=0
    this.scene=scene
    this.software=true
    scene.userData.fx=this
    this.sheet=atlas()
    this.stamps=[]
    this.deposits=[]
    this.count=0
    this.scars=new Scars()
    this.events=[]
    this.geo=new THREE.BufferGeometry()
    this.data={}
    for(const key of ['position','color','normal']){
      const a=this.data[key]=new Float32Array(limit)
      if(key==='normal')for(let i=1;i<limit;i+=3)a[i]=1
      this.geo.setAttribute(key,new THREE.BufferAttribute(a,3))
    }
    this.mesh=new THREE.Mesh(this.geo,new THREE.MeshBasicMaterial({vertexColors:true,side:THREE.DoubleSide}))
    this.mesh.frustumCulled=false
    this.mesh.visible=false
    scene.add(this.mesh)
  }
  dispose(){
    this.mesh.removeFromParent()
    if(this.scene.userData.fx===this)delete this.scene.userData.fx
    this.stamps.length=this.deposits.length=0
    this.scars.marks.clear()
    this.mesh.material.dispose()
    this.geo.dispose()
    this.events.length=0
  }
  push(events){
    for(const e of events||[]){
      if(e.kind==='burst'&&e.spell==='meteor')this.scars.track(this.clock,e,5)
      const ult=e.spell==='meteor'||e.spell==='blackhole'
      this.events.push({e,start:this.clock,life:e.kind==='death'?.85:e.kind==='burst'?(ult?.78:.5):.31})
    }
    if(this.events.length>60)this.events.splice(0,this.events.length-60)
  }
  sprite(row,frame,x,y,z,w,h,alpha){
    if(alpha<=.001||this.count>=512)return
    const s=this.stamps[this.count]??={}
    s.x=x;s.y=y;s.z=z;s.w=w;s.h=h;s.alpha=alpha
    s.base=((frame%frames)*tile+row*tile*width)*4
    this.count++
  }
  // Raster calls this once its solid pixels and reciprocal depth are ready.
  // Alpha-test the same pixel sheet at the same camera depth as the GPU.
  drawSprites(raster,camera){
    const {width:W,height:H,depth,pixels}=raster,v=raster.vp.elements
    const focal=camera.projectionMatrix.elements[5]*H*.5
    for(const stain of this.deposits)this.drawScar(stain,raster,camera,focal)
    const tex=this.sheet
    for(let i=0;i<this.count;i++){
      const {x,y,z,w,h,base,alpha}=this.stamps[i]
      const dist=v[3]*x+v[7]*y+v[11]*z+v[15]
      if(dist<.101)continue
      const inv=1/dist,sw=w*focal*inv,sh=h*focal*inv
      const left=(1+(v[0]*x+v[4]*y+v[8]*z+v[12])*inv)*W*.5-sw*.5
      const top=(1-(v[1]*x+v[5]*y+v[9]*z+v[13])*inv)*H*.5-sh*.5
      const x0=max(0,Math.ceil(left)),x1=min(W,left+sw)
      const y0=max(0,Math.ceil(top)),y1=min(H,top+sh)
      if(x0>=x1||y0>=y1)continue
      for(let j=y0;j<y1;j++){
        const row=base+(tile-1-Math.floor((j-top)*tile/sh))*width*4
        for(let k=x0,n=j*W+x0;k<x1;k++,n++){
          if(depth[n]>inv)continue
          const at=row+Math.floor((k-left)*tile/sw)*4
          const a=tex[at+3]*alpha/255
          if(!a)continue
          const c=pixels[n],b=1-a
          pixels[n]=0xff000000|((c&255)*b+tex[at]*a)|(((c>>8&255)*b+tex[at+1]*a)<<8)|(((c>>16&255)*b+tex[at+2]*a)<<16)
        }
      }
    }
  }
  mote(x,y,z,s,c,a){
    if(a<.14)return
    const r=s*Math.sqrt(a)*.5
    this.line(x,y-r,z,x,y+r,z,r,c)
    this.line(x-r,y,z,x+r,y,z,r,c)
  }
  scar(x,z,r,alpha,heat){
    this.deposits.push({x,z,r,alpha,heat})
  }
  // With no camera roll every floor row has constant depth. Solve for
  // its intersection with the burnt disk, then only shade those pixels.
  drawScar({x,z,r,alpha,heat},{width:W,height:H,pixels,depth},camera,focal){
    const m=camera.matrixWorld.elements
    const safe=(this.radius-.13)**2
    for(let j=0;j<H;j++){
      const up=(H*.5-j)/focal,inv=(m[9]-up*m[5])/m[13]
      if(inv<=0)continue
      const scale=1/(inv*focal)
      const ox=m[12]+(m[4]*up-m[8])/inv-x,oz=m[14]+(m[6]*up-m[10])/inv-z
      const along=m[0]*ox+m[2]*oz
      const chord=r*r-(m[2]*ox-m[0]*oz)**2
      if(chord<=0)continue
      const size=Math.sqrt(chord)/scale,center=W*.5-along/scale
      const x0=max(0,Math.ceil(center-size)),x1=min(W,center+size)
      for(let i=x0,k=W*j+x0;i<x1;i++,k++){
        if(Math.abs(depth[k]-inv)>1e-6)continue
        const dx=ox+(i-W*.5)*scale*m[0],dz=oz+(i-W*.5)*scale*m[2]
        const u=x+dx,v=z+dz
        if(u*u+v*v>safe||this.isles&&islandDistance(u,v)>-.13)continue
        const px=Math.floor(dx*6),pz=Math.floor(dz*6)
        const ash=((px>>1)*131+(pz>>1)*57)&31
        const d=(px*px+pz*pz)/(36*r*r)
        if(d>.75+ash*.008)continue
        const c=pixels[k],b=1-alpha
        let red=21+(ash>>1),green=14+(ash>>2),blue=25+(ash>>1)
        if(heat>0&&d>.012&&Math.abs(sin(atan2(pz,px)*6+sin(d*14)*.37+ash*.013))<.192){
          red+=207*heat;green+=65*heat
        }
        pixels[k]=0xff000000|((c&255)*b+red*alpha)|(((c>>8&255)*b+green*alpha)<<8)|(((c>>16&255)*b+blue*alpha)<<16)
      }
    }
  }
  tri(a,b,c,tint,shade=1){
    if(this.i>=limit)return
    let color=colors.get(tint)
    if(!color)colors.set(tint,color=new THREE.Color(tint))
    const {position:p,color:k}=this.data
    for(const v of [a,b,c]){
      const i=this.i
      p[i]=v[0];p[i+1]=v[1];p[i+2]=v[2]
      k[i]=color.r*shade;k[i+1]=color.g*shade;k[i+2]=color.b*shade
      this.i+=3
    }
  }
  gem(x,y,z,r,h,c){
    const a=[x,y+h,z],b=[x,y-h,z]
    const rim=[[x+r,y,z],[x,y,z+r],[x-r,y,z],[x,y,z-r]]
    for(let i=0;i<4;i++){
      const u=rim[i],v=rim[(i+1)%4]
      this.tri(a,v,u,c,i===1?1.18:.91)
      this.tri(b,u,v,c,i===1?.79:.54)
    }
  }
  // Two perpendicular ribbons keep beams visible even when viewed head on.
  line(x,y,z,b,d,f,r,c,flat=false){
    const l=hypot(b-x,f-z)||1, u=(f-z)*r/l, v=(x-b)*r/l
    const quad=(s,h,t)=>{
      const a=[x+s,y+h,z+t],k=[x-s,y-h,z-t],m=[b+s,d+h,f+t],n=[b-s,d-h,f-t]
      this.tri(a,k,m,c);this.tri(k,n,m,c)
    }
    quad(u,0,v)
    if(!flat)quad(l===1?r:0,r,0)
  }
  ring(x,y,z,r,c,w=.12,n=16,dash=1,spin=0){
    const point=(a,d)=>[x+d*cos(a),y,z+d*sin(a)]
    for(let i=0;i<n;i++){
      const a=spin+i*TAU/n,b=a+dash*TAU/n
      const u=point(a,r),v=point(a,max(.01,r-w)),q=point(b,r),p=point(b,max(.01,r-w))
      this.tri(u,v,q,c);this.tri(v,p,q,c)
    }
  }
  shot(s,players){
    const {x,y,z,vx,vz,color:c,kind,r}=s
    const l=hypot(vx,vz)||1,u=vx/l,v=vz/l
    if(kind==='hook'){
      const p=players.find(p=>p.id===s.owner)
      if(p)this.line(x,y,z,p.x,p.y+1,p.z,.051,gold)
      for(const sign of [-.47,.47])this.line(x,y,z,x-u*.46+v*sign,y,z-v*.46-u*sign,.105,white)
    }
    if(kind==='boomerang'){
      const t=this.clock*14
      for(const a of [t,t+2])this.line(x,y,z,x+.84*cos(a),y,z+.84*sin(a),.13,c)
    }
    if(kind==='bolt'||kind==='scatter'||kind==='swarm'){
      const d=(kind==='swarm'?4.4:3.47)*r
      this.sprite(STAR,Math.floor(this.clock*12),x,y,z,d,d,1)
    }else if(kind==='fireball')this.sprite(FIRE,Math.floor(this.clock*12),x,y+.16,z,r*3.4,r*3.8,1)
    else this.gem(x,y,z,r,r,kind==='boulder'?'#a25242':c)
    if(kind!=='boulder'){
      this.line(x-u*.12,y,z-v*.12,x-u*1.35,y,z-v*1.35,r*.34,c)
      for(let i=1;i<=3;i++)this.mote(x-u*i*.4,y,z-v*i*.4,r*(1.3-.26*i),i===1?white:c,1)
    }
  }
  zone(q,players){
    const {x,z,r,kind,color:c,left,duration}=q,t=this.clock,y=.079
    if(kind==='link'){
      const p=players.find(p=>p.id===q.owner),b=players.find(p=>p.id===q.target)
      if(p&&b)this.line(p.x,p.y+1,p.z,b.x,b.y+1,b.z,.065,c)
      return
    }
    const warn=warnings.has(kind)
    this.ring(x,y,z,r,warn?'#ff3a59':c,.137,r<2?9:18)
    if(kind==='vortex'&&q.spell==='blackhole'){
      this.ring(x,y+.014,z,r*.926,'#efafff',.125,24,.6,t*.42)
      for(let i=0;i<3;i++)this.ring(x,.16+i*.18,z,r*(1-(t*.67+i/3)%1),c,.18,12,.64,3*t)
      singularity(this,q)
      return
    }
    if(warn){
      this.ring(x,y+.03,z,r*(1-left/duration),gold,.16,12,.77,t)
      if(kind==='meteor')fallingRock(this,q)
      if(kind==='bomb')this.gem(x,.52,z,.51,.51,dark)
    }else if(kind==='ice'){
      for(let i=0;i<6;i++){
        const a=i*PI/3
        this.line(x,y,z,x+r*.89*cos(a),y,z+r*.89*sin(a),.055,ice,true)
        this.gem(x+r*.92*cos(a),.29,z+r*.92*sin(a),.16,.47,ice)
      }
    }else if(kind==='fire'){
      const n=r<2?3:r>5?21:10
      for(let i=0;i<n;i++){
        const a=i*2.4,d=r*Math.sqrt(i/n),h=.39+.18*sin(12*t+i)
        const size=(1+h)*(q.spell==='meteor'?.48+left*.17:1)
        this.sprite(FIRE,Math.floor(11*t)+i,x+d*cos(a),size*.47,z+d*sin(a),size*.83,size,min(1,left*3))
      }
    }else if(kind==='portal'){
      this.ring(q.x2,y,q.z2,r,c,.16,10)
      for(const [a,b] of [[x,z],[q.x2,q.z2]])this.ring(a,.29,b,r*.74,white,.1,6,.63,2*t)
    }else if(kind==='vortex'){
      this.gem(x,.57,z,.75,.66,dark)
      for(let i=0;i<3;i++)this.ring(x,.16+i*.18,z,r*(1-(t*.67+i/3)%1),c,.17,9,.64,3*t)
    }else if(kind==='heal'){
      for(let i=0;i<4;i++){
        const a=x+.71*r*cos(t+i*PI/2),b=z+.71*r*sin(t+i*PI/2)
        this.sprite(HEAL,Math.floor(8*t),a,.53+.3*sin(t*4+i),b,.83,.83,1)
      }
    }else if(kind==='storm'){
      const a=Math.floor(t*6)*2.4,b=x+r*.75*cos(a),d=z+r*.75*sin(a)
      this.line(b,.1,d,b+.51,1.9,d,.11,white)
      this.line(b+.51,1.9,d,b-.32,3.8,d,.1,c)
    }else if(kind==='shield')this.ring(x,.61,z,r,c,.14,15,.67,t)
    else this.gem(x,.44,z,.38,.42+.14*sin(t*8),kind==='mine'?dark:c)
  }
  event(e,t){
    const {kind,x,y,z,color:c,x2,y2,z2}=e,f=1-t
    if(kind==='burst'&&(e.spell==='meteor'||e.spell==='blackhole')){
      nova(this,e,t)
      this.ring(x,y+.1,z,e.r*(1-f**3),c,.23,28)
      this.ring(x,y+.14,z,e.r*(1-f**3)*.95,white,.16,18,.75,t)
      return
    }
    if(kind==='hit')this.sprite(FLASH,Math.floor(t*frames),x,y+.82,z,1.85,1.85,1-t*t)
    if(kind==='heal')this.sprite(HEAL,Math.floor(t*frames),x,y+t+.76,z,.81,.81,f)
    if(kind==='beam'&&e.spell==='chain'){
      const n=min(88,Math.ceil(hypot(x2-x,y2-y,z2-z)*5))
      for(let i=0;i<n;i++){
        const k=i/n,dy=sin(i*1.17)*.2
        this.mote(x+(x2-x)*k,y+(y2-y)*k+dy,z+(z2-z)*k,.279,i%3?white:c,f)
      }
      return
    }
    if(kind==='beam'||kind==='blink'){
      const w=e.spell==='solar'?1.5:kind==='blink'?.049:.14
      this.line(x,y,z,x2,y2,z2,w*f,c)
      return
    }
    if(kind==='jump'||kind==='burst'||kind==='heal'){
      this.ring(x,y+.1,z,(e.r||1.1)*(1-f*f),c,.19*f,14)
      if(kind==='jump')return
    }
    if(kind==='death')this.line(x,y,z,x+.03,y+6*t,z,.18*f,c)
    const n=kind==='burst'?8:4
    for(let i=0;i<n;i++){
      const d=(e.r||1.05)*t,a=i*TAU/n+t,h=e.spell==='geyser'?3.6:.86
      this.gem(x+d*cos(a),y+.49+h*sin(PI*t),z+d*sin(a),.13*f,.23*h*f,i%3?c:white)
    }
  }
  update(dt,state){
    this.i=0
    this.count=0
    this.clock+=min(.1,dt)
    const players=state.players
    this.deposits.length=0
    this.radius=state.radius??24
    this.isles=state.map==='isles'
    this.scars.render(this,state.zones||[])
    for(const s of state.shots||[])this.shot(s,players)
    for(const q of state.zones||[])this.zone(q,players)
    for(const p of players){
      if(!p.alive)continue
      const {x,y,z}=p,t=this.clock
      if(p.stun||p.silence)this.ring(x,y+2,z,.59,p.stun?gold:dark,.13,7,.55,t*4)
      if(p.phase||p.shield||p.reflect)this.ring(x,y+.74,z,.92,p.reflect?ice:'#83ffac',.105,9,.74,t)
      if(p.root||p.slow||p.ice)this.ring(x,y+.11,z,.76,p.root?gold:ice,.16,8)
      if(p.haste)this.line(x,y+.46,z,x-p.vx*.12,y+.61,z-p.vz*.12,.07,ice)
    }
    this.events=this.events.filter(a=>this.clock-a.start<a.life)
    for(const a of this.events)this.event(a.e,(this.clock-a.start)/a.life)
    for(const [k,buffer] of Object.entries(this.data)){
      const attr=this.geo.attributes[k]
      attr.array=buffer.subarray(0,this.i)
      attr.count=this.i/3
      attr.needsUpdate=true
    }
    this.geo.setDrawRange(0,this.i/3)
    this.mesh.visible=this.i>0
  }
}
