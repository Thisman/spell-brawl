import * as T from './three.js'
import {terrainMaps} from './terrain.js'
import {islandDistance} from './maps.js'

const {cos,sin,PI}=Math, tau=2*PI
const at=(r,a,y=0)=>[r*cos(a),y,r*sin(a)]
const spectrum=(base,l)=>new T.Color(base).multiplyScalar(l)
function batch(scene) {
  const pos=[],rgb=[]
  function tri(a,b,c,shade){
    pos.push(...a,...b,...c)
    const col=new T.Color(shade)
    for(let i=0;i<3;i++)rgb.push(col.r,col.g,col.b)
  }
  function quad(a,b,c,d,shade){tri(a,b,c,shade);tri(a,c,d,shade)}
  function finish(){
    const geo=new T.BufferGeometry()
    geo.setAttribute('position',new T.Float32BufferAttribute(pos,3))
    geo.setAttribute('color',new T.Float32BufferAttribute(rgb,3))
    const mesh=new T.Mesh(geo,new T.MeshBasicMaterial({color:0xffffff,vertexColors:true,side:T.DoubleSide}))
    scene.add(mesh)
    return mesh
  }
  return {tri,quad,finish}
}

function fade(src,dst,t){
  if(t<=0)return src
  if(t>=1)return dst
  const k=1-t
  return 0xff000000|((src&255)*k+(dst&255)*t)|(((src>>8&255)*k+(dst>>8&255)*t)<<8)|(((src>>16&255)*k+(dst>>16&255)*t)<<16)
}

function drawFlowers({width:w,height:h,pixels,depth,vp},flowers,radius){
  const m=vp.elements
  for(const {x,z,petal} of flowers){
    if(x*x+z*z>=(radius-.17)**2||radius<.17)continue
    const dist=x*m[3]+.23*m[7]+z*m[11]+m[15]
    if(dist<.1)continue
    const size=Math.max(2,Math.min(60,h*.42/dist)),inv=1/dist
    const left=(1+(m[0]*x+m[4]*.23+m[8]*z+m[12])*inv)*w*.5-size*.5
    const top=(1-(m[1]*x+m[5]*.23+m[9]*z+m[13])*inv)*h*.5-size*.5
    if(left>=w||top>=h||left+size<0||top+size<0)continue
    for(let i=Math.max(0,Math.ceil(top));i<Math.min(h,top+size);i++){
      const v=Math.floor((i-top)*5/size)-1
      for(let j=Math.max(0,Math.ceil(left));j<Math.min(w,left+size);j++){
        const k=i*w+j,u=Math.abs(Math.floor((j-left)*5/size)-2)
        if(inv<depth[k])continue
        const d=u+Math.abs(v)
        if(d<=1)pixels[k]=d?petal:0xff4692ff
        else if(v===2&&u<=1||v===3&&u===0)pixels[k]=u?0xff61b6a4:0xff578667
        else continue
        depth[k]=inv
      }
    }
  }
}

// Raster's camera has yaw and pitch, with no roll. All pixels along a
// scanline share the same ground depth, so we can sample the exact same
// world-space paintings as WebGL with one perspective division per row.
function scan({width:w,height:h,pixels,depth},camera,maps,map,radius,time){
  const m=camera.matrixWorld.elements
  const p=camera.projectionMatrix.elements
  const step=2/(w*p[0]),sy=2/(h*p[5]),start=-1/p[0]
  const {pixels:field,width:n}=maps.grass
  const fire=maps.fire.pixels,sky=maps.sky.pixels
  const islands=map==='isles',ruins=map==='ruins'
  const inner=Math.max(radius-.11,0)**2,outer=radius*radius
  const ring=ruins?0xff72a0ff:0xff94eaff
  const shade=ruins?0xff7c75ea:0xff5178ed
  const haze=map==='arena'?0xffa277cb:0xffd5bdad
  const drop=islands?1+6/m[13]:1
  const drift=time*.768
  for(let row=0;row<h;row++){
    const up=1/p[5]-row*sy,dy=up*m[5]-m[9]
    const ox=up*m[4]-m[8]+start*m[0],oz=up*m[6]-m[10]+start*m[2]
    let i=row*w
    if(dy>=-m[13]/155){
      // A texel is typically several pixels wide at this resolution.
      for(let x=0;x<w;x+=2){
        const dx=ox+x*step*m[0],dz=oz+x*step*m[2]
        const u=(512+Math.atan2(dx,-dz)*(1024/tau))&1023
        const v=Math.max(0,Math.min(159,(18.4+243.2*dy/Math.sqrt(dx*dx+dy*dy+dz*dz))|0))
        const c=sky[v*1024+u]
        pixels[i++]=c
        if(x+1<w)pixels[i++]=c
      }
      continue
    }
    const inv=-dy/m[13],depthWater=inv/drop
    const dx=m[0]*step/inv,dz=m[2]*step/inv
    let x=m[12]+ox/inv,z=m[14]+oz/inv
    for(let j=0;j<w;j++,i++,x+=dx,z+=dz){
      const r2=x*x+z*z
      const d=islands&&r2<=outer?islandDistance(x,z):-1
      if(radius>0&&r2<=outer&&d<=0){
        depth[i]=inv
        if(r2>=inner||d>-.11){pixels[i]=ring;continue}
        const u=Math.min(n-1,(x+24)*12|0),v=Math.min(n-1,(z+24)*12|0)
        pixels[i]=field[u+v*n]
      }else{
        depth[i]=depthWater
        if(islands){
          const u=m[12]+(x-m[12])*drop,v=m[14]+(z-m[14])*drop
          pixels[i]=fade(fire[((8192+u*2.977+drift)&127)+128*((8192+v*2.977)&127)],haze,(drop/inv-20)/44)
        }else if(radius>0&&r2<outer+radius*.52){
          pixels[i]=shade
        }else if(ruins){
          pixels[i]=fade(fire[((8192+x*2.977)&127)+128*((8192+z*2.977)&127)],haze,(r2-500)/1120)
        }else{
          const sample=fire[((8192+64+x*6.4)&127)+128*((8192+64+z*6.4)&127)]
          pixels[i]=r2<1890?fade(sample,0xff7754a5,(r2-554)/1336):fade(0xff7754a5,haze,(r2-1890)/2550)
        }
      }
    }
  }
}

function horizon(scene,rand,map) {
  const dusk=map==='arena'
  const {tri,quad,finish}=batch(scene)
  function cone(x,y,z,r,h,c,shift=0){
    const p=(j)=>[x+r*cos(j*PI/2+.24),y,z+r*sin(j*PI/2+.24)]
    for(let i=0;i<4;i++)tri(p(i+1),p(i),[x+shift,y+h,z],spectrum(c,.65+i*.23))
  }
  for(let i=0;i<21;i++){
    const [x,,z]=at(94,tau*i/21)
    cone(x,-1,z,15+rand()*11,6+rand()*14,dusk?0xb577a4:0xa9aac3,6*rand()-3)
  }
  for(let i=0;i<13;i++){
    const [x,,z]=at(61+rand()*9,tau*i/13+.1),y=1+rand()*3
    const p=(j,Y,R)=>[x+cos(tau*j/6)*R,Y,z+sin(tau*j/6)*R]
    for(let j=0;j<6;j++){
      quad(p(j+1,-1,7),p(j,-1,7),p(j,y,9),p(j+1,y,9),spectrum(dusk?0x856286:0x8a839e,.75+.5*rand()))
      tri([x,y,z],p(j+1,y,9),p(j,y,9),0x90a076)
    }
    for(const dx of [-5,5]){
      const h=3+rand()*5
      cone(x+dx,y,z,1.9,h*.75,0x364554)
      cone(x+dx,y+h*.32,z,1.5,h*.68,0x506053)
    }
    if(i%2){
      cone(x,y,z,2.5,10,0xc17bff,1.5)
      cone(x-1,y,z,1.5,6,0xa65cfa,-2.4)
    }else{
      for(let j=0;j<4;j++){
        const a=tau*j/4,b=tau*(j+1)/4
        const tower=(ang,h)=>[x+2*cos(ang),y+h,z+2*sin(ang)]
        quad(tower(b,0),tower(a,0),tower(a,7),tower(b,7),spectrum(0x886a8c,.72+.26*j))
      }
      cone(x,y+7,z,2.65,5,0x5d557e)
      tri([x,y+12,z],[x,y+11,z],[x+2,y+11.5,z],0xffda73)
    }
  }
  return finish()
}

export class LowArena {
  constructor(scene,map='arena'){
    let seed=44422
    const rand=()=>((seed=seed*16807%2147483647)/2147483647)
    this.scene=scene
    this.radius=24
    this.time=0
    const maps=terrainMaps(map)
    this.horizon=horizon(scene,rand,map)
    scene.userData.drawGround=(raster,camera)=>{
      scan(raster,camera,maps,map,this.radius,this.time)
      drawFlowers(raster,maps.flowers,this.radius)
    }
  }
  update(time,radius){
    this.radius=radius
    this.time=time
  }
  dispose(){
    delete this.scene.userData.drawGround
    this.scene.remove(this.horizon)
    this.horizon.geometry.dispose()
    this.horizon.material.dispose()
  }
}
