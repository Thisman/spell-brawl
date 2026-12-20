import * as THREE from './three.js'
import {islandDistance} from './maps.js'
import {atlas,width,tile,frames} from './pixel-fx.js'
import {SpellEffects} from './spell-effects.js'

const {sin,cos,hypot,min,max,atan2,PI,ceil}=Math, TAU=2*PI
const colors=new Map(), limit=3072*9

// The floor mesh uses linear colours. Raster blends the sprites and beams
// directly into the sRGB canvas after the depth buffer has been filled.
function color(tint){
  let entry=colors.get(tint)
  if(!entry){
    const linear=new THREE.Color(tint)
    entry={linear,rgb:linear.getHex()}
    colors.set(tint,entry)
  }
  return entry
}

export class LowEffects extends SpellEffects {
  constructor(scene){
    super()
    this.scene=scene
    this.software=true
    scene.userData.fx=this
    this.sheet=atlas()
    this.stamps=[]
    this.lines=[]
    this.ribbonX=new Float64Array(4)
    this.ribbonY=new Float64Array(4)
    this.deposits=[]
    this.count=this.lineCount=this.i=0
    this.geo=new THREE.BufferGeometry()
    this.data={}
    for(const key of ['position','color']){
      const a=this.data[key]=new Float32Array(limit)
      this.geo.setAttribute(key,new THREE.BufferAttribute(a,3))
    }
    this.mesh=new THREE.Mesh(this.geo,new THREE.MeshBasicMaterial({vertexColors:true,side:THREE.DoubleSide}))
    this.mesh.frustumCulled=false
    this.mesh.visible=false
    scene.add(this.mesh)
  }
  dispose(){
    super.dispose()
    this.mesh.removeFromParent()
    if(this.scene.userData.fx===this)delete this.scene.userData.fx
    this.stamps.length=this.lines.length=this.deposits.length=0
    this.mesh.material.dispose()
    this.geo.dispose()
  }
  begin(state){
    this.count=this.lineCount=this.i=0
    this.deposits.length=0
    this.radius=state.radius??24
    this.isles=state.map==='isles'
  }
  end(){
    for(const [k,buffer] of Object.entries(this.data)){
      const attr=this.geo.attributes[k]
      attr.array=buffer.subarray(0,this.i)
      attr.count=this.i/3
      attr.needsUpdate=true
    }
    this.geo.setDrawRange(0,this.i/3)
    this.mesh.visible=this.i>0
  }
  sprite(row,frame,x,y,z,w,h,alpha,tint){
    if(alpha<=.001||w<=0||h<=0||this.count>=4096)return
    const s=this.stamps[this.count]??={}
    s.x=x;s.y=y;s.z=z;s.w=w;s.h=h;s.alpha=alpha
    s.rgb=tint==null?0xffffff:color(tint).rgb
    s.base=((frame%frames)*tile+row*tile*width)*4
    this.count++
  }
  // Raster calls this once its solid pixels and reciprocal depth are ready.
  drawSprites(raster,camera){
    const {width:W,height:H,depth,pixels}=raster,v=raster.vp.elements
    const focal=camera.projectionMatrix.elements[5]*H*.5
    for(const stain of this.deposits)this.drawScar(stain,raster,camera,focal)
    for(let i=0;i<this.lineCount;i++)this.drawLine(this.lines[i],raster,focal,camera)
    const tex=this.sheet
    for(let i=0;i<this.count;i++){
      const {x,y,z,w,h,base,alpha,rgb}=this.stamps[i]
      const dist=v[3]*x+v[7]*y+v[11]*z+v[15]
      if(dist<camera.near||dist>camera.far)continue
      const inv=1/dist,sw=w*focal*inv,sh=h*focal*inv
      const left=(1+(v[0]*x+v[4]*y+v[8]*z+v[12])*inv)*W*.5-sw*.5
      const top=(1-(v[1]*x+v[5]*y+v[9]*z+v[13])*inv)*H*.5-sh*.5
      const x0=max(0,ceil(left)),x1=min(W,left+sw)
      const y0=max(0,ceil(top)),y1=min(H,top+sh)
      if(x0>=x1||y0>=y1)continue
      const red=(rgb>>16)/255,green=(rgb>>8&255)/255,blue=(rgb&255)/255
      // Sample between the centres of the edge texels, as in WebGL. Use
      // float precision so camera roundoff cannot flip the centre texel.
      const sx=(tile-1)/sw,sy=(tile-1)/sh
      for(let j=y0;j<y1;j++){
        const row=base+(tile-1-Math.round(Math.fround((j-top)*sy)))*width*4
        for(let k=x0,n=j*W+x0;k<x1;k++,n++){
          if(depth[n]>inv)continue
          const at=row+Math.round(Math.fround((k-left)*sx))*4
          const a=tex[at+3]*alpha/255
          if(!a)continue
          const c=pixels[n],b=1-a
          pixels[n]=0xff000000|((c&255)*b+tex[at]*a*red)|(((c>>8&255)*b+tex[at+1]*a*green)<<8)|(((c>>16&255)*b+tex[at+2]*a*blue)<<16)
        }
      }
    }
  }
  glow(){} // Skip additive lighting on the CPU.
  line(x,y,z,ex,ey,ez,w,c,a=1,taper=false){
    if(w<=0||a<=.001||this.lineCount>=1024)return
    const l=this.lines[this.lineCount]??={}
    l.x=x;l.y=y;l.z=z;l.ex=ex;l.ey=ey;l.ez=ez
    l.w=w;l.rgb=color(c).rgb;l.alpha=a;l.taper=taper
    this.lineCount++
  }
  drawLine({x,y,z,ex,ey,ez,w,rgb,alpha,taper},raster,focal,{near,far}){
    const {width:W,height:H,pixels,depth}=raster,v=raster.vp.elements
    const za=v[3]*x+v[7]*y+v[11]*z+v[15],zb=v[3]*ex+v[7]*ey+v[11]*ez+v[15]
    if(za<near&&zb<near||za>far&&zb>far)return
    // Clip the centre line before projection, then extend each end along
    // the screen-space normal at its own depth. One quad faces the camera.
    const ca=min(far,max(near,za)),cb=min(far,max(near,zb))
    const a=ca===za?0:(ca-za)/(zb-za),b=cb===zb?1:(cb-za)/(zb-za)
    const ia=1/ca,ib=1/cb
    const ax=v[0]*x+v[4]*y+v[8]*z+v[12],ay=v[1]*x+v[5]*y+v[9]*z+v[13]
    const du=v[0]*ex+v[4]*ey+v[8]*ez+v[12]-ax,dv=v[1]*ex+v[5]*ey+v[9]*ez+v[13]-ay
    const x0=(1+(ax+a*du)*ia)*W*.5,y0=(1-(ay+a*dv)*ia)*H*.5
    const x1=(1+(ax+b*du)*ib)*W*.5,y1=(1-(ay+b*dv)*ib)*H*.5
    const dx=x1-x0,dy=y1-y0,len=hypot(dx,dy)
    if(len<.001)return
    const nx=-dy/len,ny=dx/len
    const r0=w*focal*ia*(taper?1-.66*a:1),r1=w*focal*ib*(taper?1-.66*b:1)
    const xs=this.ribbonX,ys=this.ribbonY
    xs[0]=x0+nx*r0;xs[1]=x1+nx*r1;xs[2]=x1-nx*r1;xs[3]=x0-nx*r0
    ys[0]=y0+ny*r0;ys[1]=y1+ny*r1;ys[2]=y1-ny*r1;ys[3]=y0-ny*r0
    const first=max(0,ceil(min(ys[0],ys[1],ys[2],ys[3]))),last=min(H,max(ys[0],ys[1],ys[2],ys[3]))
    const red=(rgb>>16)*alpha,green=(rgb>>8&255)*alpha,blue=(rgb&255)*alpha,f=1-alpha
    const slope=(ib-ia)/(len*len)
    // Scan only the covered spans, interpolating reciprocal depth along the beam.
    for(let j=first;j<last;j++){
      let left=W,right=0
      for(let k=0;k<4;k++){
        const p=(k+3)%4
        if((ys[k]>j)===(ys[p]>j))continue
        const u=xs[p]+(j-ys[p])*(xs[k]-xs[p])/(ys[k]-ys[p])
        left=min(left,u);right=max(right,u)
      }
      const start=max(0,ceil(left)),end=min(W,right)
      let inv=ia+((start-x0)*dx+(j-y0)*dy)*slope
      for(let i=start,n=j*W+i;i<end;i++,n++,inv+=dx*slope){
        if(depth[n]>inv)continue
        const c=pixels[n]
        pixels[n]=0xff000000|((c&255)*f+red)|(((c>>8&255)*f+green)<<8)|(((c>>16&255)*f+blue)<<16)
      }
    }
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
  ground(x,y,z,r,c,a,width=.06,fill=0,dashes=0,phase=0){
    if(r<=0||a<=.001)return
    // The fallback marks footprints with an outline. Its triangle budget
    // stays independent of the number of airborne particles.
    const {linear}=color(c)
    const n=dashes>0?dashes:r<2?9:18
    const steps=dashes>0?ceil(10/dashes):1
    const arc=TAU/n*(dashes>0?.66:1)/steps
    const offset=dashes>0?-phase-arc*steps*.5:0
    const inner=max(0,r-max(.06,r*min(.9,width))*Math.sqrt(a))
    const {position:p,color:k}=this.data
    const point=(u,v,d)=>{
      const i=this.i
      p[i]=x+d*u;p[i+1]=y;p[i+2]=z+d*v
      k[i]=linear.r;k[i+1]=linear.g;k[i+2]=linear.b
      this.i+=3
    }
    for(let i=0;i<n;i++)for(let j=0;j<steps;j++){
      if(this.i+18>limit)return
      const start=offset+i*TAU/n+j*arc
      const u=cos(start),v=sin(start),s=cos(start+arc),t=sin(start+arc)
      point(u,v,r);point(u,v,inner);point(s,t,r)
      point(u,v,inner);point(s,t,inner);point(s,t,r)
    }
  }
}
