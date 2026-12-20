import * as T from './three.js'
import {atlas,paint,gain,neutral} from './surfaces.js'

const tau=Math.PI*2
export function group(base,x=0,y=0,z=0){
  const g=new T.Group()
  base.add(g);g.position.set(x,y,z);return g
}
export function mesh(base,geometry,color,x=0,y=0,z=0){
  const m=new T.Mesh(geometry,color.isMaterial?color:new T.MeshBasicMaterial({color}))
  base.add(m);m.position.set(x,y,z);return m
}
export function ball(base,c,x,y,z,w,h=w,d=w,detail=0){
  const m=mesh(base,new T.IcosahedronGeometry(1,detail),c,x,y,z)
  m.scale.set(w,h,d);return m
}
export function bar(base,c,a,b,r1,r2=r1,n=7){
  const v=new T.Vector3(...a), w=new T.Vector3(...b)
  const m=mesh(base,new T.CylinderGeometry(r2,r1,v.distanceTo(w),n),c)
  m.position.copy(v).lerp(w,.5)
  m.quaternion.setFromUnitVectors(new T.Vector3(0,1,0),w.sub(v).normalize())
  return m
}
// [height, radius X, radius Z, shift X, shift Z, wave, slope]
export function rings(base,color,rows,n=12,rot=0,pattern){
  const point=([y,r,d=r,x=0,z=0,w=0,s=0],i)=>{
    const a=rot+i*tau/n
    return [x+r*Math.sin(a),y+w*Math.sin(a*3+1.6)+s*Math.sin(a),z+d*Math.cos(a)]
  }
  const pos=[],uv=[],length=[0]
  // Follow the cross-section, including the horizontal brim and bent hat tip.
  for(let k=1;k<rows.length;k++){
    const a=rows[k-1],b=rows[k]
    length.push(length[k-1]+Math.hypot(b[0]-a[0],b[1]-a[1],(b[3]||0)-(a[3]||0)))
  }
  const diameter=pattern==='paving'?2*Math.max(...rows.map(p=>p[1])):0
  for(let k=1;k<rows.length;k++) for(let i=0;i<n;i++){
    const a=point(rows[k-1],i),b=point(rows[k-1],i+1),c=point(rows[k],i+1),d=point(rows[k],i)
    pos.push(...a,...b,...c,...a,...c,...d)
    if(pattern==='paving'){
      for(const p of [a,b,c,a,c,d])uv.push(.5+p[0]/diameter,.5+p[2]/diameter)
    }else if(pattern){
      const start=pattern==='hat'&&k>2?length[2]:0
      const end=pattern==='hat'&&k<=2?length[2]:length.at(-1)
      const s=i/n,t=(i+1)/n,u=(length[k-1]-start)/(end-start),v=(length[k]-start)/(end-start)
      uv.push(s,u,t,u,t,v,s,u,t,v,s,v)
    }
  }
  const geo=new T.BufferGeometry()
  geo.setAttribute('position',new T.Float32BufferAttribute(pos,3))
  const obj=mesh(base,geo,color)
  if(pattern)paint(obj,pattern,uv)
  if(pattern==='hat')paint(obj,'brim',uv,12*n)
  return obj
}
// Batch static geometry once for each articulated part. Keep individual facets.
export function bake(root,unlit=false,rim=false){
  const xyz=[],rgb=[],uv=[],transform=new T.Matrix4(),v=new T.Vector3(),c=new T.Color()
  let painted=false
  root.updateWorldMatrix(true,true)
  const inv=root.matrixWorld.clone().invert()
  root.traverse(obj=>{
    if(!obj.isMesh)return
    transform.multiplyMatrices(inv,obj.matrixWorld)
    const geo=obj.geometry,p=geo.attributes.position,cols=geo.attributes.color,tex=geo.attributes.swatch
    if(tex)painted=true
    for(let i=0;i<(geo.index?.count||p.count);i++){
      const j=geo.index?geo.index.getX(i):i
      v.fromBufferAttribute(p,j).applyMatrix4(transform)
      xyz.push(v.x,v.y,v.z)
      c.copy(obj.material.color)
      if(cols)c.multiply(new T.Color().fromBufferAttribute(cols,j))
      rgb.push(c.r,c.g,c.b)
      if(tex)uv.push(tex.getX(j),tex.getY(j))
      else uv.push(neutral,neutral)
    }
    obj.geometry.dispose();obj.material.dispose()
  })
  root.clear()
  const geo=new T.BufferGeometry()
  geo.setAttribute('position',new T.Float32BufferAttribute(xyz,3))
  if(painted){
    // The neutral dye is mid-range so woven highlights can exceed the base colour.
    for(let i=0;i<rgb.length;i++)rgb[i]*=gain
    geo.setAttribute('uv',new T.Float32BufferAttribute(uv,2))
  }
  geo.setAttribute('color',new T.Float32BufferAttribute(rgb,3))
  geo.computeVertexNormals()
  const material=unlit?new T.MeshBasicMaterial({vertexColors:true,side:T.DoubleSide}):new T.MeshLambertMaterial({vertexColors:true,side:T.DoubleSide})
  if(painted)material.map=atlas
  if(rim)material.onBeforeCompile=shader=>{
    shader.fragmentShader=shader.fragmentShader.replace('#include <opaque_fragment>',`
      float edge = pow(1.0 - clamp(abs(dot(normal,normalize(vViewPosition))),0.0,1.0), 3.0);
      outgoingLight += vec3(0.34,0.17,0.11)*edge*max(normal.x*0.65+0.65,0.0);
      #include <opaque_fragment>`)
  }
  const o=mesh(root,geo,material)
  o.castShadow=!unlit;o.receiveShadow=!unlit
  return o
}
let glowMap
export function glow(g,x,y,z,color,w,opacity=.7,shadow=false) {
  if(!glowMap){
    const c=document.createElement('canvas');c.width=c.height=128
    const a=c.getContext('2d'),d=a.createRadialGradient(64,64,0,64,64,64)
    for(const [r,f] of [[0,1],[.14,.86],[.32,.52],[.55,.18],[.8,.045],[1,0]])d.addColorStop(r,'rgba(255,255,255,'+f+')')
    a.fillStyle=d;a.fillRect(0,0,128,128)
    glowMap=new T.CanvasTexture(c)
  }
  const props={color,map:glowMap,transparent:true,opacity,depthWrite:false,blending:shadow?T.NormalBlending:T.AdditiveBlending}
  const sprite=shadow?new T.Mesh(new T.PlaneGeometry(1,1),new T.MeshBasicMaterial(props)):new T.Sprite(new T.SpriteMaterial(props))
  sprite.position.set(x,y,z);sprite.scale.set(w,w,1)
  if(shadow)sprite.rotation.x=-Math.PI/2
  g.add(sprite);return sprite
}
export function star(g,c,x,y,z,s,pts=4) {
  const shape=new T.Shape()
  for(let i=0;i<pts*2;i++){
    const a=Math.PI*i/pts,r=i%2?s*.35:s
    shape[i?'lineTo':'moveTo'](Math.sin(a)*r,Math.cos(a)*r)
  }
  shape.closePath()
  return mesh(g,new T.ExtrudeGeometry(shape,{depth:.014,bevelEnabled:false}),c,x,y,z)
}
export function dispose(root) {
  root.traverse(o=>{if(!o.isSprite)o.geometry?.dispose();o.material?.dispose()})
  root.removeFromParent()
}
export const gold='#ffc75b',bronze='#b86836',leather='#632f35',boot='#472438'
