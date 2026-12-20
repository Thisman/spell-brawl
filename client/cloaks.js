import * as T from './three.js'
import {group,mesh,ball,bar,rings,star,bake,gold,bronze} from './model-parts.js'
import {paint} from './surfaces.js'

// A woven panel with pleats and borders built into the same surface. All
// embroidery is attached to the moving cloth before it is batched.
function panel(root,across,down,point,dye) {
  const pos=[],uv=[],colors=[],tint=new T.Color()
  const rows=down.map(v=>across.map(u=>point(u,v)))
  for(let y=1;y<down.length;y++)for(let x=1;x<across.length;x++){
    tint.set(dye(x,y))
    for(const [i,j] of [[x-1,y-1],[x,y-1],[x,y],[x-1,y-1],[x,y],[x-1,y]]){
      pos.push(...rows[j][i])
      uv.push(across[i],1-down[j])
      colors.push(tint.r,tint.g,tint.b)
    }
  }
  const geo=new T.BufferGeometry()
  geo.setAttribute('position',new T.Float32BufferAttribute(pos,3))
  geo.setAttribute('color',new T.Float32BufferAttribute(colors,3))
  paint(mesh(root,geo,0xffffff),'tails',uv)
}

function clasp(suit,gem,y,z){
  ball(suit,bronze,0,y,z,.105,.109,.04)
  ball(suit,gold,0,y,z+.016,.098,.105,.042)
  mesh(suit,new T.OctahedronGeometry(.073),gem,0,y,z+.058).scale.set(.8,1,.48)
}

function mantle(body,suit,palette,detail,north){
  const [color,dark,accent,gem]=palette
  const ivory='#ffe7bc',snow='#fff8e2',shadow='#bf967c'
  const f=group(body,0,.55,-.33)
  // The cut curves around the shoulders, then fans out beyond the boot line.
  const at=(u,v)=>{
    const s=2*u-1,t=Math.abs(s)
    const w=.352+v*(north?.174:.243)
    const pleat=t>.37?Math.sin((t-.37)*16)*.035*v:0
    return [s*w,-v*(north?.7:.789)+t*t*(.028+.063*v),
      -.11-v*.31+.238*t*t+pleat]
  }
  panel(f,[0,.037,.105,.22,.33,.5,.67,.78,.895,.963,1],
    [0,.16,.41,.69,.8,.844,.9,.962,1],at,(x,y)=>{
      if(north){
        if(y===8||x===1||x===10)return shadow
        if(y===6)return ivory
        if(y===5||x===2||x===9)return color
        return dark
      }
      if(x===1||x===10||y===8)return dark
      if(x===2||x===9||y===5||y===7)return gold
      return y===6?accent:color
    })

  const pin=(u,v,lift=0)=>{
    const [x,y,z]=at(u,v)
    return [x,y,z-.012-lift]
  }
  if(north){
    // Scalloped sheepskin collar, a short weighted pelt and silver toggles.
    rings(suit,shadow,[[.8,.363,.346],[.925,.475,.438],[1,.331,.329]],12,0,'hide')
    for(let i=0;i<16;i++){
      const a=i*Math.PI/8,x=Math.sin(a),z=Math.cos(a)
      const tuft=ball(suit,i%3?ivory:snow,.418*x,.948-.041*z+.014*Math.sin(5*a),.386*z,.127,.122,.123)
      paint(tuft,'hide')
    }
    clasp(suit,gem,.86,.49)
    for(let i=0;i<=10;i++){
      const [x,y,z]=at(i/10,.971)
      paint(ball(f,i%3?ivory:snow,x,y,z,.087,.078,.062),'hide')
    }
    for(const sign of [-1,1]){
      const elbow=pin(.5+sign*.174,.516)
      const outer=pin(.5+sign*.32,.4)
      bar(f,ivory,pin(.5,.63),elbow,.024,.021,4)
      bar(f,ivory,elbow,outer,.021,.014,4)
      ball(f,gem,...outer,.041)
    }
    star(f,snow,...pin(.5,.405),.123,6).rotation.set(.417,Math.PI,0)
    ball(f,gem,...pin(.5,.405,.022),.043,.045,.028)
  }else{
    rings(suit,dark,[[.79,.335,.325],[.885,.45,.428,0,0,.014],[.997,.407,.4],[1.028,.314,.327]],14,0,'scarf')
    rings(suit,gold,[[.859,.433,.413,0,0,.015],[.894,.463,.443,0,0,.015]],14,0,'braid')
    rings(suit,accent,[[.896,.46,.441,0,0,.015],[.995,.431,.417],[1.034,.31,.325]],14,0,'scarf')
    clasp(suit,gem,.89,.438)
    // An enamel compass star on the back of the mantle.
    star(f,dark,...pin(.5,.45),.237).rotation.set(.374,Math.PI,0)
    star(f,gold,...pin(.5,.45,.016),.204).rotation.set(.374,Math.PI,0)
    mesh(f,new T.OctahedronGeometry(.071),gem,...pin(.5,.45,.035)).scale.set(.72,1.05,.48)
    for(const s of [-1,1]){
      star(f,gold,...pin(.5+s*.22,.64,.017),.05).rotation.set(.34,-s*.48+Math.PI,0)
    }
  }
  bake(f,false,detail)
  return (a,w)=>{
    f.rotation.x=(north?.069:.108)+(.025+.051*w)*Math.sin(1.33*a)+w*(north?.18:.36)
    f.rotation.y=(.045+.076*w)*Math.cos(.71*a)
    f.rotation.z=(.026+.036*w)*Math.sin(.87*a)
  }
}

function swallow(body,suit,palette,detail){
  const [color,dark,accent,gem]=palette
  rings(suit,dark,[[.78,.317,.286],[.902,.447,.42,0,0,.029,.045],[1,.366,.36]],12,0,'scarf')
  rings(suit,accent,[[.864,.422,.406,0,0,.018,-.033],[.953,.46,.442,0,0,.018,-.081],[1.027,.345,.33]],12,0,'scarf')
  clasp(suit,gem,.912,.439)
  const wings=[-1,1].map(s=>{
    const f=group(body,s*.122,.52,-.298)
    panel(f,[0,.067,.21,.44,.69,.87,.934,1],[0,.18,.42,.61,.725,.777,.9,1],(u,v)=>{
      const x=-.136+.385*u+.342*v+.132*u*v
      const length=.835-.52*Math.abs(u-.69)
      const pleat=.054*Math.sin(u*9)*v
      return [s*x,-length*v+.052*u,-.15+.24*u*u-.472*v+pleat]
    },(x,y)=>{
      if(x===1||x===7||y===7)return dark
      if(x===6||y===5)return gold
      if(x===2||y===6)return color
      return accent
    })
    bake(f,false,detail)
    return f
  })
  return (a,w)=>wings.forEach((f,i)=>{
    const sign=i?1:-1
    f.rotation.x=.114+.089*Math.sin(1.36*a+i)+w*.435
    f.rotation.y=-sign*(.09+.067*Math.sin(.85*a+i*2)+w*.103)
    f.rotation.z=sign*(.047+.056*Math.cos(a+i)+w*.07)
  })
}

export function dressCloak(body,suit,index,palette,detail){
  if(index===1||index===3)return mantle(body,suit,palette,detail,index===3)
  if(index===2)return swallow(body,suit,palette,detail)
  const accent=palette[2]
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
  return (a,w)=>tails.forEach((f,i)=>{f.rotation.z=1.51+i*.38+.12*Math.sin(a*1.28+i)-w*.25;f.rotation.y=-.56-i*.4+.13*Math.cos(a*.75+i)-w*.5})
}
