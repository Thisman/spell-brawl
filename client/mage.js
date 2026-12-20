import * as T from './three.js'
import {atlas,paint,gain,neutral} from './surfaces.js'

export const skins = [
  // robe, lining, ribbon, crystal, title
  ['#8953cc','#482b79','#fa792e','#5fe3ed','Аметист'],
  ['#3675aa','#1c355f','#6ee6cc','#8ceffd','Ледоход'],
  ['#c44151','#75223b','#ffcd57','#ff8b50','Искра'],
  ['#25876c','#18524b','#ffab40','#7ceab0','Клевер'],
  ['#e674aa','#79325e','#8457dc','#ee9fff','Сакура'],
  ['#414155','#252339','#df4955','#ffca54','Сумрак'],
]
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
function star(g,c,x,y,z,s,pts=4) {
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
const gold='#ffc75b',bronze='#b86836',leather='#632f35',boot='#472438'
export function mage(parent,skin,detail=false) {
  const [color,dark,accent,gem]=skins[skin]||skins[0]
  const g=group(parent), body=group(g,0,.4),suit=group(body,0,-.4)
  const legs=[-1,1].map(side=>{
    const foot=group(g,side*.174,.36)
    paint(ball(foot,boot,0,-.232,.057,.147,.147,.225,1),'hide')
    bar(foot,leather,[0,-.21,0],[0,.03,0],.115,.123)
    bar(foot,bronze,[0,-.16,0],[0,-.116,0],.133,.145)
    ball(foot,gold,0,-.145,.147,.04)
    foot.rotation.y=side*.19
    bake(foot,false,detail);return foot
  })
  rings(suit,color,[[.24,0],[.245,.49,.39,0,-.048,.024],[.35,.47,.38,0,-.04,.024],[.68,.321,.28],[.96,.355,.27],[.98,0]],12,.21,'coat')
  rings(suit,dark,[[.226,.491,.393,0,-.049,.024],[.34,.476,.386,0,-.04,.024]],12,.21,'leather')
  rings(suit,gold,[[.256,.499,.399,0,-.049,.024],[.286,.496,.398,0,-.047,.024]],12,.21,'braid')
  for(const s of [-1,1]){
    bar(suit,gold,[.119*s,.295,.339],[.035*s,.675,.278],.016,.009,5)
    if(detail)star(suit,gold,.262*s,.412,.268,.055).rotation.y=s*.52
  }
  // Sash, bright buckle, leather herb satchel.
  rings(suit,leather,[[.54,.401,.335,0,0,0,.036],[.69,.359,.304,0,0,0,.036]],12,.12,'leather')
  ball(suit,bronze,.008,.604,.32,.115,.104,.04,1)
  ball(suit,gold,0,.62,.345,.115,.108,.04,1)
  ball(suit,dark,0,.62,.375,.077,.068,.025)
  star(suit,gem,0,.615,.399,.058)
  if(detail){
    const bag=group(suit,-.338,.553,.202)
    bag.rotation.y=-.63;bag.rotation.z=-.11
    bar(bag,'#76372c',[0,-.105,0],[0,.09,0],.133,.136,8).scale.z=.65
    paint(ball(bag,'#af5330',0,.055,.048,.162,.083,.086),'hide')
    ball(bag,gold,0,.023,.129,.027)
    paint(ball(suit,'#67fbda',.315,.51,.22,.077,.116,.077,1),'facet')
    bar(suit,gold,[.315,.59,.22],[.315,.66,.22],.053)
  }
  // A soft pointed hood with a matte black opening.
  paint(ball(suit,dark,0,1.203,-.038,.475,.476,.428,2),'hide')
  ball(suit,'#130d2d',0,1.218,.116,.432,.404,.37,2)
  const face=group(body,0,.81,.45)
  for(const s of [-1,1]){
    const x=s*.15
    ball(face,'#ff912a',x,0,0,.057,.108,.039,1)
    ball(face,'#fff78c',x,.006,.02,.046,.092,.032,2)
    if(detail)ball(face,'#fffedb',x,.024,.044,.032,.06,.016,1)
  }
  bake(face,true)
  if(detail)for(const s of [-1,1])glow(face,s*.15,0,.083,'#ff8722',.39,.6)
  // Scarf with two separately articulated tails.
  const scarf=new T.Color(accent).multiplyScalar(.56)
  rings(suit,scarf,[[.794,.25,.24],[.852,.392,.363,0,0,.04,-.05],[.951,.465,.411,0,0,.021,-.08],[1.026,.354,.35]],12,0,'scarf')
  rings(suit,accent,[[.86,.34,.396,0,0,.039,.08],[.959,.477,.457,0,0,.015,.057],[1.04,.44,.402,0,0,.035,.02],[1.022,.302,.35]],12,0,'scarf')
  paint(ball(suit,accent,-.357,.983,.077,.17,.142,.159,1),'hide')
  const tails=[-1,1].map((s,i)=>{
    const f=group(body,-.337,.569,.024)
    const l=i?.8:1.04
    rings(f,i?scarf:accent,[[0,.087,.054],[l*.32,.128,.045,.02,.076],[l*.67,.123,.048,-.038,.091],[l,.11,.015,.02,0,0,.07]],5,0,'tails')
    rings(f,gold,[[l*.81,.124,.046,-.016,.061],[l*.86,.123,.044,-.009,.048]],5)
    f.rotation.order='YXZ';f.rotation.y=-.56-i*.4
    bake(f,false,detail);return f
  })
  bake(suit,false,detail)
  // Curled, flared hat. Non-planar brim gives an asymmetrical silhouette.
  const hat=group(body,0,1.055),n=detail?22:14
  rings(hat,dark,[[.037,.31,.29],[.036,.63,.604,0,0,.019,.035],[.015,.953,.832,0,0,.064,.089],[.065,.975,.864,0,0,.072,.089]],n,0,'brim')
  rings(hat,gold,[[.06,.977,.866,0,0,.071,.089],[.093,.968,.851,0,0,.071,.089]],n,0,'braid')
  rings(hat,color,[[.093,.97,.855,0,0,.071,.089],[.168,.711,.64,0,0,.035,.055],[.141,.559,.533],[.306,.49,.485,.005],[.42,.473,.431,.038],[.455,.425,.423,.08],[.633,.356,.357,.101,-.02],[.783,.309,.28,.04,-.03],[.944,.237,.199,-.07,-.04,0,.05],[1.036,.165,.136,-.247,-.06,0,.082],[1.071,.115,.097,-.445,-.04,0,.099],[.97,.077,.058,-.6,0,0,.086],[.84,0,0,-.694,.055]],n,0,'hat')
  rings(hat,leather,[[.137,.572,.544,0,0,0,-.038],[.316,.538,.515,.018,0,0,-.038],[.343,.497,.49,.02,0,0,-.038]],n,0,'leather')
  rings(hat,bronze,[[.297,.548,.526,.019,0,0,-.038],[.319,.541,.519,.019,0,0,-.038]],n,0,'braid')
  const buckle=group(hat,0,.258,.542)
  buckle.rotation.x=-.19
  paint(ball(buckle,gold,0,0,0,.178,.177,.054),'facet')
  ball(buckle,bronze,0,0,.04,.113,.121,.046)
  mesh(buckle,new T.OctahedronGeometry(.102),gem,0,0,.068).scale.set(.8,1.17,.54)
  star(hat,gold,-.7,.738,.06,.1,5)
  bar(hat,gold,[-.694,.864,.056],[-.7,.755,.06],.012)
  for(const [x,y,z,s] of [[.228,.65,.315,.092],[-.187,.558,.287,.045],[.07,.829,.23,.043],[.361,.47,.326,.047]]){
    const o=star(hat,gold,x,y,z,s)
    o.rotation.x=-.48;o.rotation.y=x*1.65
  }
  star(hat,gold,0,.57,-.403,.126).rotation.y=Math.PI
  bake(hat,false,detail)
  const arms=[-1,1].map((s,i)=>{
    const arm=group(body,s*.3,.439,.018)
    paint(bar(arm,color,[0,0,0],[s*.213,-.167,.17],.14,.186,9),'hide')
    paint(bar(arm,dark,[s*.165,-.131,.13],[s*.238,-.187,.19],.19,.189,9),'hide')
    bar(arm,gold,[s*.198,-.149,.152],[s*.217,-.167,.168],.198,.198,9)
    paint(ball(arm,boot,s*.279,-.188,.24,.135,.141,.129,1),'hide')
    ball(arm,leather,s*.222,-.139,.331,.072,.076,.068,1)
    if(i===1){
      // Carved staff, floating crystal held in a gold split crown.
      const staff=group(arm,.314,-.18,.303)
      staff.rotation.z=-.33
      paint(bar(staff,'#7c3b28',[0,-.62,0],[0,.822,0],.043,.061,8),'wood')
      for(const [y,h,r] of [[-.587,.088,.054],[-.18,.042,.071],[.171,.043,.071],[.696,.094,.084],[.849,.071,.115]])bar(staff,gold,[0,y,0],[0,y+h,0],r,r*1.13)
      ball(staff,bronze,0,.832,0,.134,.139,.108)
      for(const sign of [-1,1]){
        bar(staff,bronze,[0,.86,0],[sign*.167,1,0],.093,.07)
        bar(staff,gold,[sign*.167,.985,0],[sign*.193,1.172,0],.072,.043)
        bar(staff,gold,[sign*.19,1.166,0],[sign*.15,1.299,0],.048,0)
      }
    }
    bake(arm,false,detail);return arm
  })
  const stone=group(arms[1],.709,.984,.303)
  rings(stone,gem,[[-.227,0],[-.021,.151,.117],[.07,.137,.116],[.257,0]],5,0,'facet')
  const jewel=bake(stone,false,detail)
  jewel.material.emissive.set(gem).multiplyScalar(.28)
  glow(stone,0,0,0,gem,.93,.69)
  const phase=Math.random()*tau
  let stride=0,attack=0
  g.scale.setScalar(detail?1:.77)
  return {g,cast(){attack=1},update(t,dt,speed=0,air=0){
    const a=t*2.7+phase,w=Math.min(1,speed/5),step=Math.sin(stride)
    stride+=dt*(2+w*12)
    attack=Math.max(0,attack-dt*3.4)
    const power=Math.sin(attack*Math.PI)
    body.position.y=.4+.015*Math.sin(a)+w*.045*Math.abs(step)
    body.rotation.z=.022*Math.sin(a*.51)+step*w*.068
    body.rotation.x=w*.11+power*.18
    legs.forEach((f,i)=>{f.rotation.x=(i?1:-1)*(.62*w*step+air*.45);f.position.y=.36+w*.066*Math.max(0,step*(i?1:-1))})
    tails.forEach((f,i)=>{f.rotation.z=1.51+i*.38+.12*Math.sin(a*1.28+i)-w*.25;f.rotation.y=-.56-i*.4+.13*Math.cos(a*.75+i)-w*.5})
    arms[0].rotation.x=-.18+.1*Math.sin(a)+step*w*.55
    arms[1].rotation.x=.38+.063*Math.cos(a)-w*.16*step+power*.74
    arms[1].rotation.z=-.09+.034*Math.sin(a)-.14*power
    hat.rotation.z=-.066+.026*Math.sin(a+.3)-.04*step*w
    hat.rotation.x=-.075+.03*Math.cos(a)+w*Math.abs(step)*.047
    face.scale.y=.99-.95*Math.pow(Math.max(0,Math.sin(.57*a)),260)
    stone.rotation.y=t*1.8
    stone.position.y=.985+.046*Math.cos(a)
  }}
}
