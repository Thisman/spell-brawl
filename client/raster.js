import * as T from './three.js'
// Fallback for browsers where the driver disables WebGL. The same perspective
// camera and animated meshes feed a small scan converter with a depth buffer.
const tone=new Uint8Array(4096)
for(let i=0;i<tone.length;i++){
 const c=i/4095
 tone[i]=Math.round(255*(c<=.0031308?c*12.92:1.055*Math.pow(c,1/2.4)-.055))
}
const channel=c=>tone[Math.min(4095,Math.max(0,c*4095|0))]
const white=new T.Color(0xffffff)
const near=.101
export class Raster {
 constructor(canvas){
  this.canvas=canvas
  this.ctx=canvas.getContext('2d',{alpha:true})
  this.ratio=1
  this.vp=new T.Matrix4()
  this.mvp=new T.Matrix4()
  this.frustum=new T.Frustum()
  this.verts=new Float32Array(10000)
  this.software=true
  document.body.classList.add('software')
 }
 setPixelRatio(ratio){this.ratio=ratio}
 setSize(w,h){
  const k=Math.min(this.ratio,Math.sqrt((this.playing?570000:1350000)/(w*h)))
  const x=Math.ceil(w*k),y=Math.ceil(h*k)
  if(x===this.width&&y===this.height)return
  this.width=this.canvas.width=x
  this.height=this.canvas.height=y
  this.image=this.ctx.createImageData(x,y)
  this.pixels=new Uint32Array(this.image.data.buffer)
  this.depth=new Float32Array(x*y)
  this.backdrop=null
 }
 tri(x1,y1,w1,x2,y2,w2,x3,y3,w3,rgb,tex,uv,i1,i2,i3){
  const a=1/w1,b=1/w2,c=1/w3,W=this.width,H=this.height
  x1=(1+x1*a)*W*.5;y1=(1-y1*a)*H*.5
  x2=(1+x2*b)*W*.5;y2=(1-y2*b)*H*.5
  x3=(1+x3*c)*W*.5;y3=(1-y3*c)*H*.5
  const x0=Math.max(0,Math.ceil(Math.min(x1,x2,x3))),y0=Math.max(0,Math.ceil(Math.min(y1,y2,y3)))
  const xe=Math.min(W-1,Math.floor(Math.max(x1,x2,x3))),ye=Math.min(H-1,Math.floor(Math.max(y1,y2,y3)))
  if(x0>xe||y0>ye)return
  const dx=x2-x1,dy=y2-y1,sx=x3-x1,sy=y3-y1
  const det=dx*sy-dy*sx
  if(Math.abs(det)<.01)return
  const ux=sy/det,uy=-sx/det,vx=-dy/det,vy=dx/det
  const pixels=this.pixels,depth=this.depth
  const dzU=b-a,dzV=c-a
  // Divide by interpolated reciprocal depth so square texels are locked to the
  // moving models and to foreshortened surfaces even in the CPU fallback.
  let s=0,t=0,su=0,tu=0,sv=0,tv=0
  if(tex){
    s=uv[i1]*a*tex.width;t=uv[i1+1]*a*tex.height
    su=uv[i2]*b*tex.width-s;tu=uv[i2+1]*b*tex.height-t
    sv=uv[i3]*c*tex.width-s;tv=uv[i3+1]*c*tex.height-t
  }
  for(let y=y0;y<=ye;y++){
    let u=(x0-x1)*ux+(y-y1)*uy,v=(x0-x1)*vx+(y-y1)*vy,i=y*W+x0
    for(let x=x0;x<=xe;x++,i++,u+=ux,v+=vx){
      if(u<-.00001||v<-.00001||u+v>1.00001)continue
      const z=a+dzU*u+dzV*v
      if(z<depth[i])continue
      depth[i]=z
      if(!tex){pixels[i]=rgb;continue}
      const tx=Math.min(tex.width-1,((s+su*u+sv*v)/z)|0)
      const ty=Math.min(tex.height-1,((t+tu*u+tv*v)/z)|0)
      const p=4*(ty*tex.width+tx),data=tex.data
      pixels[i]=0xff000000|channel(this.red*data[p])|(channel(this.green*data[p+1])<<8)|(channel(this.blue*data[p+2])<<16)
    }
  }
 }
 clip(v,a,b,c,rgb,tex,uv){
  const p=[],st=[]
  for(const [i,j] of [[a,b],[b,c],[c,a]]){
   const f=v[i+2],g=v[j+2]
   const k=i/3*2,l=j/3*2
   if(f>=near){
     p.push(v[i],v[i+1],f)
     if(tex)st.push(uv[k],uv[k+1])
   }
   if((f<near)!==(g<near)){
     const t=(near-f)/(g-f)
     p.push(v[i]+(v[j]-v[i])*t,v[i+1]+(v[j+1]-v[i+1])*t,near)
     if(tex)st.push(uv[k]+(uv[l]-uv[k])*t,uv[k+1]+(uv[l+1]-uv[k+1])*t)
   }
  }
  for(let j=6;j<p.length;j+=3)this.tri(p[0],p[1],p[2],p[j-3],p[j-2],p[j-1],p[j],p[j+1],p[j+2],rgb,tex,st,0,j/3*2-2,j/3*2)
 }
 mesh(obj){
  const geo=obj.geometry,mat=obj.material,attr=geo.attributes
  if(!attr.position||!mat.visible||(this.playing&&obj.frustumCulled&&!this.frustum.intersectsObject(obj)))return
  const p=attr.position.array,n=attr.normal?.array,c=attr.color?.array,idx=geo.index?.array
  const uv=attr.uv?.array,tex=uv&&mat.map?.isDataTexture?mat.map.image:null
  const m=this.mvp.multiplyMatrices(this.vp,obj.matrixWorld).elements
  if(this.verts.length<p.length)this.verts=new Float32Array(p.length+4)
  const v=this.verts
  const color=mat.color||white
  const emit=mat.emissive
  const lit=!mat.isMeshBasicMaterial&&!!n
  const R=obj.matrixWorld.elements
  const end=Math.min(idx?idx.length:p.length/3,geo.drawRange.start+geo.drawRange.count)
  for(let i=0;i<p.length;i+=3){
    const x=p[i],y=p[i+1],z=p[i+2]
    v[i]=m[0]*x+m[4]*y+m[8]*z+m[12]
    v[i+1]=m[1]*x+m[5]*y+m[9]*z+m[13]
    v[i+2]=m[3]*x+m[7]*y+m[11]*z+m[15]
  }
  for(let j=geo.drawRange.start;j<end;j+=3){
    const a=idx?3*idx[j]:j*3,b=idx?3*idx[j+1]:a+3,d=idx?3*idx[j+2]:a+6
    const aw=v[a+2],bw=v[b+2],dw=v[d+2]
    if(aw<near&&bw<near&&dw<near)continue
    const ax=v[a],ay=v[a+1],bx=v[b],by=v[b+1],cx=v[d],cy=v[d+1]
    if((ax>aw&&bx>bw&&cx>dw)||(ax<-aw&&bx<-bw&&cx<-dw)||(ay>aw&&by>bw&&cy>dw)||(ay<-aw&&by<-bw&&cy<-dw))continue
    let r=color.r,g=color.g,h=color.b
    if(c){r*=c[a];g*=c[a+1];h*=c[a+2]}
    if(lit){
      const x=n[a],y=n[a+1],z=n[a+2]
      const nx=R[0]*x+R[4]*y+R[8]*z,ny=R[1]*x+R[5]*y+R[9]*z,nz=R[2]*x+R[6]*y+R[10]*z
      const sign=(bx*aw-ax*bw)*(cy*aw-ay*dw)-(by*aw-ay*bw)*(cx*aw-ax*dw)<0?-1:1
      const len=sign/(Math.sqrt(nx*nx+ny*ny+nz*nz)||1)
      const key=Math.max(0,(nx*-.5+ny*.71+nz*.5)*len),rim=Math.max(0,(nx*.4+ny*.4-nz*.75)*len)
      r=r*(.47+key*.72+rim*.74)+(emit?.r||0)
      g=g*(.39+key*.69+rim*.45)+(emit?.g||0)
      h=h*(.54+key*.62+rim*.35)+(emit?.b||0)
    }
    if(tex){this.red=r/255;this.green=g/255;this.blue=h/255}
    const rgb=tex?0:0xff000000|channel(r)|(channel(g)<<8)|(channel(h)<<16)
    if(aw<near||bw<near||dw<near)this.clip(v,a,b,d,rgb,tex,uv)
    else this.tri(ax,ay,aw,bx,by,bw,cx,cy,dw,rgb,tex,uv,a/3*2,b/3*2,d/3*2)
  }
 }
 // Soft shadows and sparks use the same world positions as the three.js sprites.
 sprite(obj,shadow,camera){
  const m=obj.matrixWorld.elements,proj=this.vp.elements
  const x=m[12],y=m[13],z=m[14],w=proj[3]*x+proj[7]*y+proj[11]*z+proj[15]
  if(w<near)return
  const px=(1+(proj[0]*x+proj[4]*y+proj[8]*z+proj[12])/w)*this.width*.5
  const py=(1-(proj[1]*x+proj[5]*y+proj[9]*z+proj[13])/w)*this.height*.5
  const r=Math.min(this.height,Math.hypot(m[0],m[1],m[2])*camera.projectionMatrix.elements[5]*this.height*.25/w)
  if(r<.5||px<-r||px>this.width+r||py<-r||py>this.height+r)return
  const ry=shadow?r*.37:r
  const color=obj.material.color
  for(let y=Math.max(0,Math.floor(py-ry));y<Math.min(this.height,py+ry);y++)for(let x=Math.max(0,Math.floor(px-r));x<Math.min(this.width,px+r);x++){
    const d=((x-px)/r)**2+((y-py)/ry)**2
    if(d>1)continue
    const i=y*this.width+x,depth=this.depth[i]
    if(depth>1/(w-(shadow?.09:.18)))continue
    const p=this.pixels[i],a=Math.exp(-d*5)*obj.material.opacity
    if(shadow){
      const k=1-a*.82
      this.pixels[i]=(p&0xff000000)|((p&255)*k|0)|(((p>>8)&255)*k<<8)|(((p>>16)&255)*k<<16)
    }else if(p){
      this.pixels[i]=0xff000000|Math.min(255,(p&255)+a*channel(color.r))|(Math.min(255,((p>>8)&255)+a*channel(color.g))<<8)|(Math.min(255,((p>>16)&255)+a*channel(color.b))<<16)
    }
  }
 }
 render(scene,camera){
  if(this.playing!==!!scene.userData.arena){
   this.playing=!!scene.userData.arena;this.setSize(innerWidth,innerHeight)
  }
  scene.updateMatrixWorld();camera.updateMatrixWorld()
  this.vp.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse)
  if(this.playing)this.frustum.setFromProjectionMatrix(this.vp)
  const sprites=[]
  const draw=o=>{
    if(o.isSprite||o.isMesh&&o.material.map&&!o.material.map.isDataTexture)sprites.push(o)
    else if(o.isMesh)this.mesh(o)
  }
  // The display plinth and the menu camera are stationary. Cache the shaded
  // stone and moss with depth, but composite the glow over the hero each frame.
  const base=!this.playing&&scene.children.find(o=>o.userData.staticBackdrop&&o.visible)
  if(base&&this.backdrop?.base===base&&this.backdrop.vp.equals(this.vp)){
    this.pixels.set(this.backdrop.pixels);this.depth.set(this.backdrop.depth)
    sprites.push(...this.backdrop.sprites)
  }else{
    this.pixels.fill(0);this.depth.fill(0)
    this.backdrop=null
    scene.userData.drawGround?.(this,camera)
    if(base){
      base.traverseVisible(draw)
      this.backdrop={base,vp:this.vp.clone(),pixels:this.pixels.slice(),depth:this.depth.slice(),sprites:sprites.slice()}
    }
  }
  for(const child of scene.children)if(child!==base)child.traverseVisible(draw)
  for(const sprite of sprites)this.sprite(sprite,!sprite.isSprite,camera)
  scene.userData.fx?.drawSprites(this,camera)
  this.ctx.putImageData(this.image,0,0)
 }
}
