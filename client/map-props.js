import * as T from './three.js'
import {pillars} from './maps.js'

const {sin,cos,PI,hypot,min,max}=Math
const TAU=2*PI
const plain=0, stone=1, cracked=2, moss=3, banner=4, wood=5, rope=6, brass=7, rock=8, turf=9

// Small hand-painted tiles. Linear bytes and texel-centred UVs are shared by
// the scan converter and WebGL so all surfaces stay sharp at close range.
function atlas(rand){
  const pixels=new Uint8Array(64*64*4)
  function rect(id,x,y,w,h,hex){
    const c=new T.Color(hex)
    const rgb=[Math.round(255*c.r),Math.round(255*c.g),Math.round(255*c.b),255]
    for(let i=max(0,x);i<min(x+w,16);i++)for(let j=max(0,y);j<min(y+h,16);j++){
      pixels.set(rgb,4*(id%4*16+i + ((id>>2)*16+15-j)*64))
    }
  }
  function paint(id,palette){
    rect(id,0,0,16,16,palette[0])
    for(let i=0;i<38;i++)
      rect(id,rand()*16|0,rand()*16|0,2+(rand()*5|0),2+(rand()*3|0),palette[i%palette.length])
  }
  rect(plain,0,0,16,16,0xffffff)
  for(const id of [stone,cracked,moss]){
    paint(id,[0xb19e98,0xbfb1a5,0xa8999a,0xac9f9e,0xb9aaa5])
    rect(id,0,15,16,1,0x776a76)
    rect(id,0,0,13,1,0xe1c8b3)
    rect(id,15,8,1,8,0x837882)
    rect(id,2,12,3,1,0x988b8a)
    rect(id,12,4,2,1,0xd3c2b3)
  }
  for(const [x,y,w,h] of [[10,0,1,3],[9,3,1,2],[7,4,2,1],[6,5,1,3],[5,7,1,1],[10,5,2,1],[12,6,1,2],[1,14,2,1],[3,12,1,2]])
    rect(cracked,x,y,w,h,0x675e70)
  paint(turf,[0x808749,0xa2a545,0x688454,0x99a84e])
  for(const id of [moss,turf]){
    for(let x=0;x<16;x+=2){
      const h=2+Math.floor(rand()*5)
      rect(id,x,0,2,h+1,0x5c6649)
      rect(id,x,0,2,h,x%3?0x839746:0x9dab48)
      rect(id,x,0,2,1,0xc3c861)
    }
  }
  paint(rock,[0x8e8291,0xa29596,0x716b82,0x998996,0x817c93])
  rect(wood,0,0,16,16,0x9f6849)
  for(let i=0;i<16;i+=3){
    rect(wood,i,0,2,16,i%2?0xbf8553:0x89553f)
    rect(wood,i+1,rand()*12|0,1,4,0xe1a765)
  }
  for(let i=0;i<16;i++){
    rect(brass,i,0,1,16,[0xe3a750,0xffcf6d,0xffe6a1,0xdd9753][i>>2])
    for(let j=0;j<16;j++)rect(rope,i,j,1,1,[0x9f653d,0xdfa758,0xffe19d,0xeaba71][(i+j)&3])
  }
  for(let i=0;i<16;i++)
    rect(banner,i,0,1,16,[0xffd079,0x335361,0x3e696a,0x396162,0x3d6668,0x47787a,0x3d6768,0x365966][min(i,15-i)])
  // Wind rose. A continuous gold weft follows the centre of the pennant.
  for(let i=1;i<15;i++)for(let j=1;j<15;j++){
    const x=Math.abs(i-7.5),y=Math.abs(j-7.5)
    if(x+y<4 || min(x,y)<1 || (x===y&&x<4))
      rect(banner,i,j,1,1,x>y?0xffdc83:0xe9ad55)
  }
  rect(banner,7,7,2,2,0xfef5b5)
  for(const [x,y] of [[7,6],[9,7],[7,9],[6,7]])rect(banner,x,y,x===7?2:1,y===7?2:1,0x96602f)
  const map=new T.DataTexture(pixels,64,64)
  map.magFilter=map.minFilter=T.NearestFilter
  map.needsUpdate=true
  return map
}

// Faces are batched by occlusion group. Their small palette of baked key,
// rim and contact shades avoids a material or light for each stone.
class Batch {
  pos=[];colors=[];uv=[];indices=[]
  quad(a,b,c,d,id=plain,shade=1,tint=0xffffff){
    const index=this.pos.length/3, col=new T.Color(tint).multiplyScalar(shade)
    this.pos.push(...a,...b,...c,...d)
    for(let i=0;i<4;i++)this.colors.push(col.r,col.g,col.b)
    const u=((id%4)*16+.5)/64, v=((id>>2)*16+.5)/64, span=15/64
    this.uv.push(u,v,u+span,v,u+span,v+span,u,v+span)
    this.indices.push(index,index+1,index+2,index,index+2,index+3)
  }
  // Blocks use feet coordinates and half-extents.
  box(x,y,z,w,h,d,id,shade=1,tint=0xffffff,top=id){
    const a=[x-w,y,z+d],b=[x+w,y,z+d],c=[x+w,y,z-d],e=[x-w,y,z-d]
    const up=([u,v,s])=>[u,v+h,s], A=up(a),B=up(b),C=up(c),E=up(e)
    this.quad(a,b,B,A,id,shade,tint)
    this.quad(b,c,C,B,id,shade*.62,tint)
    this.quad(c,e,E,C,id,shade*.77,tint)
    this.quad(e,a,A,E,id,shade*1.17,tint)
    this.quad(A,B,C,E,top,shade*1.46,tint)
  }
  mesh(map){
    const geo=new T.BufferGeometry()
    geo.setIndex(this.indices)
    geo.setAttribute('position',new T.Float32BufferAttribute(this.pos,3))
    geo.setAttribute('color',new T.Float32BufferAttribute(this.colors,3))
    geo.setAttribute('uv',new T.Float32BufferAttribute(this.uv,2))
    const material=new T.MeshBasicMaterial({map,vertexColors:true,side:T.DoubleSide})
    material.forceSinglePass=true
    return new T.Mesh(geo,material)
  }
}

function pennant(b,z,y,w){
  b.box(0,y,z,w*1.3,.095,.07,wood)
  for(const s of [-1,1]){
    b.box(s*w*1.21,y-.03,z,.06,.153,.098,brass)
    b.box(s*w*.65,y-.03,z,.08,.153,.098,brass)
  }
  const p=(u,v)=>[u*w,y+v*w,z+.025]
  b.quad(p(-1,-2),p(1,-2),p(1,0),p(-1,0),banner)
  for(const s of [-1,1]){
    b.quad(p(s,-2.61),p(0,-2.01),p(0,-2),p(s,-2),plain,1,0x396065)
    b.quad(p(s,-2.67),p(0,-2.07),p(0,-1.96),p(s,-2.56),brass)
  }
}
// Crossed tufts, with the flower face visible from either side of the clump.
function sprig(b,x,z,rand,bloom){
  for(let i=0;i<3;i++){
    const dx=x+(rand()-.5)*.51,dz=z+(rand()-.5)*.43
    const h=.14+rand()*.21
    const leaf=i===1?0xb7c658:0x819d58
    b.quad([dx-.07,0,dz],[dx+.07,0,dz],[dx+.025,h,dz],[dx-.1,h,dz],plain,1,leaf)
    b.quad([dx,0,dz-.06],[dx,0,dz+.06],[dx,h*.78,dz+.13],[dx,h*.78,dz],plain,.8,leaf)
  }
  if(!bloom)return
  const cross=(w,h)=>b.quad([x-w,.34-h,z],[x+w,.34-h,z],[x+w,.34+h,z],[x-w,.34+h,z],plain,1,bloom)
  cross(.043,.124);cross(.124,.043)
  b.quad([x,.212,z-.05],[x,.212,z+.05],[x,.466,z+.05],[x,.466,z-.05],plain,.89,bloom)
}
function column(wall,flag,rand){
  const b=new Batch(), {r,h}=wall, full=h>3, n=full?7:4
  b.box(0,0,0,r,.44,r,moss,.68)
  const course=(h-.77)/n
  for(let i=0;i<n;i++){
    const width=r*(.81+rand()*.05),y=.44+course*i
    const id=i===n-1?moss:i%3===0?cracked:stone
    const level=(.71+rand()*.34)*(.79+.21*i/n)
    if(i%2===1){
      const gap=(rand()-.5)*.33
      b.box(gap-width*.5,y,0,width*.5+gap,course,width,id,level)
      b.box(gap+width*.5,y,0,width*.5-gap,course,width,stone,level+.14)
    }else b.box(0,y,0,width,course,width,id,level)
    if(full&&i===4)b.box(0,y,0,r*.94,.18,r*.94,stone,1.05)
  }
  b.box(0,h-.33,0,r,.33,r,moss,1,0xffffff,turf)
  // Low fragments, creepers and a broken cap, clear of the playable gap.
  const side=rand()<.5?1:-1
  b.box(side*r*.36,h,-r*.15,.42*r,.13+rand()*.22,.53*r,moss,.9)
  b.box(side*r*.74,0,r*.78,.32*r,.36+rand()*.33,.3*r,cracked,.9)
  sprig(b,r*.68,1.08*r,rand,0xffc5d6)
  sprig(b,-r*.68,1.06*r,rand)
  const len=full?11:8
  for(let i=0;i<len;i++){
    const x=side*r*(.84+.12*sin(i*.86)+rand()*.06), y=h-.20*i
    const w=i<3?.18:.11
    b.box(x,y,r*.91,w,.22,.115,plain,1,[0xc0c866,0x7d9439,0x627445,0x909e46][i%4])
    if(i%2===0)b.box(x+side*.16,y+.04,r*.88,.098,.13,.095,plain,1,0x91a343)
  }
  if(flag)pennant(b,r*.93,h-.55,full?.65:.72)
  return b
}
function arch(distance,h,rand){
  const b=new Batch(), n=11
  const shoulder=h-1.74, inner=distance/2-.91, outer=inner+1
  const point=(r,a,z)=>[r*cos(a),shoulder+r*sin(a),z]
  for(let i=0;i<n;i++){
    const a=i*PI/n+.003, c=(i+1)*PI/n-.003, key=i===5
    const r=inner-(key?.19:0),s=outer+rand()*.09+(key?.16:0),d=key?.93:.83
    const fa=point(r,a,d),fb=point(r,c,d),fc=point(s,c,d),fd=point(s,a,d)
    const ba=point(r,a,-d),bb=point(r,c,-d),bc=point(s,c,-d),bd=point(s,a,-d)
    const id=key?stone:i%3?moss:cracked, level=.84+rand()*.27
    b.quad(fa,fb,fc,fd,id,level)
    b.quad(bb,ba,bd,bc,id,level*.89)
    b.quad(ba,bb,fb,fa,stone,.53)
    b.quad(fd,fc,bc,bd,turf,1.22)
    b.quad(ba,fa,fd,bd,stone,.63)
    b.quad(fb,bb,bc,fc,stone,.79)
  }
  return b
}

function bridge(){
  // Longitudinal axis is +X. The playable surface has already been painted
  // on y=0 by the terrain pass. Only the side beams, ropes and posts rise here.
  const b=new Batch(), span=4
  for(const z of [-1.94,1.94]){
    b.box(span/2,-.26,z,span/2,.247,.067,wood,.67)
    for(const x of [0,span]){
      b.box(x,-.1,z,.157,1.04,.157,wood)
      b.box(x,.66,z,.178,.102,.178,brass)
      b.box(x,.95,z,.155,.018,.155,plain,1,0xf6c18a)
    }
    const sag=t=>.723-.76*t*(1-t)
    for(let i=0;i<8;i++){
      const l=i/8,r=(i+1)/8
      const p=(u,y,v)=>[u*span,sag(u)+y,z+v]
      b.quad(p(l,-.04,0),p(r,-.04,0),p(r,.04,0),p(l,.04,0),rope)
      b.quad(p(l,0,.04),p(r,0,.04),p(r,0,-.04),p(l,0,-.04),rope,1.3)
      if(i&&i%2===0)b.box(l*span,0,z,.022,sag(l),.022,rope,.7)
    }
  }
  return b
}
function shore(rand){
  const b=new Batch(), rim=[]
  // Draw records in ascending distance from the map's centre. The renderer
  // can retract plants in one drawRange call as the safe radius recedes.
  for(let i=0;i<13;i++){
    const a=2.46*(i/6-1), x=19.5+3.99*cos(a),z=3.99*sin(a)
    rim.push({x,z,r:hypot(x,z),stones:i%4===0})
  }
  rim.sort((a,b)=>a.r-b.r)
  for(const group of rim){
    const {x,z,stones}=group
    if(stones){
      b.box(x,0,z,.28,.41,.26,rock,.98)
      b.box(x+.26,0,z-.17,.13,.23,.17,stone)
    }
    sprig(b,x,z,rand,stones?null:0xffefab)
    group.end=b.indices.length
  }
  return {b,rim}
}

function cliff(map,outer,rand){
  const b=new Batch(), n=outer?30:64, cap=outer?8:0
  // Each vertex remembers a ring index, height and taper. The curved lip
  // of a shrinking island follows the exact intersection of the safe circle
  // with the island, keeping the air between its bridge and bank open.
  const bands=[]
  for(let i=0;i<n+cap;i++)bands.push([[i,-.01,1],[i,-.44-rand()*.21,.98],
    [i,-1.44-rand()*.42,.915],[i,-3.15-rand()*.93,.67],[i,-5.7,.32]])
  for(let i=0;i<bands.length;i++){
    const a=bands[i],q=bands[(i+1)%bands.length]
    const light=.76+rand()*.4
    for(let j=0;j<4;j++)
      b.quad(a[j+1],q[j+1],q[j],a[j],j===0?turf:rock,light*[1,.84,.59,.46][j],
        j<2?0xffffff:0xc2cef9)
  }
  const mesh=b.mesh(map),g=mesh.geometry, pos=g.attributes.position
  const bind=pos.array.slice(),points=new Float32Array(2*bands.length)
  function reshape(radius){
    const d=19.5,r=4.5
    const u=(radius*radius+d*d-r*r)/(2*d), v=Math.sqrt(max(0,r*r-(u-d)**2))
    const a=outer?Math.atan2(v,u-d):0, beta=Math.atan2(v,u)
    const center=outer?(15+radius)/2:0
    for(let i=0;i<n;i++){
      const t=a+(TAU-2*a)*i/n
      points[i*2]=(outer?d:0)+(outer?r:radius)*cos(t)
      points[i*2+1]=(outer?r:radius)*sin(t)
    }
    for(let j=0;j<cap;j++){
      const t=beta*(2*j/cap-1)
      points[(n+j)*2]=radius*cos(t)
      points[(n+j)*2+1]=radius*sin(t)
    }
    for(let j=0;j<bind.length;j+=3){
      const k=bind[j]*2,taper=bind[j+2]
      pos.array[j]=center+(points[k]-center)*taper
      pos.array[j+2]=points[k+1]*taper
    }
    pos.needsUpdate=true
  }
  reshape(outer?24:12)
  g.computeBoundingSphere()
  return {mesh,reshape}
}

export class MapProps {
  constructor(scene,map,software=false){
    this.scene=scene
    this.parts=[]
    this.blockers=[]
    this.software=software
    if(map!=='ruins'&&map!=='isles')return
    let seed=3814
    const rand=()=>((seed=seed*16807%2147483647)/2147483647)
    const tile=this.tile=atlas(rand)
    if(map==='ruins'){
      this.ray=new T.Ray()
      this.hit=new T.Vector3()
      const place=(batch,x,z,yaw,vault=false)=>{
        const mesh=batch.mesh(tile)
        mesh.position.set(x,0,z)
        mesh.rotation.y=yaw
        const box=new T.Box3().setFromObject(mesh).expandByScalar(.49)
        // Test the individual voussoirs so seeing the mage through the
        // opening doesn't accidentally hide the entire arch.
        const stones=[]
        if(vault){
          const vertices=mesh.geometry.attributes.position
          const p=new T.Vector3()
          for(let i=0;i<vertices.count;i+=24){
            const part=new T.Box3()
            for(let j=0;j<24;j++)part.expandByPoint(p.fromBufferAttribute(vertices,i+j))
            stones.push(part.applyMatrix4(mesh.matrixWorld).expandByScalar(.48))
          }
        }
        this.blockers.push({mesh,box,stones})
        this.parts.push(mesh)
      }
      for(let i=0;i<pillars.length;i++){
        const w=pillars[i], x=w.x,z=w.z
        const angle=i>=8?Math.atan2(-x,-z):Math.abs(x)>Math.abs(z)?Math.atan2(-x,0):Math.atan2(0,-z)
        place(column(w,i>=8||i%4===1,rand),x,z,angle)
        if(i<8&&i%2===0){
          const q=pillars[i+1]
          place(arch(hypot(q.x-x,q.z-z),w.h,rand),(x+q.x)/2,(z+q.z)/2,angle,true)
        }
      }
    }else{
      const hub=cliff(tile,false,rand), banks=cliff(tile,true,rand)
      const {b,rim}=shore(rand)
      const vegetation=b.mesh(tile),span=bridge().mesh(tile)
      const radial=source=>Array.from({length:4},(_,i)=>{
        const obj=i?source.clone():source
        obj.rotation.y=i*PI/2
        this.parts.push(obj)
        return obj
      })
      this.parts.push(hub.mesh)
      this.isles={hub,banks,coasts:radial(banks.mesh),rim,vegetation,spans:radial(span)}
      radial(vegetation)
    }
    scene.add(...this.parts)
  }
  update(camera,time,radius,actor){
    if(this.isles){
      if(this.lastRadius===radius)return
      const {hub,banks,coasts,rim,vegetation,spans}=this.isles
      if(radius<12||this.lastRadius<12)hub.reshape(min(12,max(0,radius)))
      hub.mesh.visible=radius>.05
      for(const coast of coasts)coast.visible=radius>15
      if(radius>15)banks.reshape(min(24,radius))
      let count=0
      for(const group of rim)if(radius>=group.r+.38)count=group.end
      vegetation.geometry.setDrawRange(0,count)
      for(const span of spans){
        span.visible=radius>11.94
        span.position.set(11.6,0,0).applyQuaternion(span.quaternion)
        span.scale.x=min(1,max(.02,(radius-11.6)/4))
      }
      this.lastRadius=radius
    }else if(this.blockers.length){
      const {origin,direction}=this.ray
      origin.copy(camera.position)
      let range=11
      if(actor){
        direction.set(actor.x,actor.y+1,actor.z).sub(origin)
        range=direction.length()
        direction.normalize()
      }else camera.getWorldDirection(direction)
      const blend=min(1,max(0,time-(this.lastTime??time-.1))*13)
      this.lastTime=time
      const blocks=box=>box.containsPoint(origin)||
        (this.ray.intersectBox(box,this.hit)&&origin.distanceTo(this.hit)<range)
      for(const {mesh,box,stones} of this.blockers){
        const blocked=blocks(box)&&(!stones.length||stones.some(blocks))
        if(this.software){mesh.visible=!blocked;continue}
        const m=mesh.material
        m.opacity=blocked?max(.15,m.opacity-blend):min(1,m.opacity+blend)
        if(m.transparent!==(m.opacity<1)){
          m.transparent=m.opacity<1
          m.depthWrite=!m.transparent
          m.needsUpdate=true
        }
      }
    }
  }
  dispose(){
    // Radial copies share their material and buffers.
    const unique=new Set()
    for(const o of this.parts){
      this.scene.remove(o)
      unique.add(o.geometry);unique.add(o.material)
    }
    for(const resource of unique)resource.dispose()
    this.tile?.dispose()
    this.parts.length=this.blockers.length=0
  }
}
