import * as T from './three.js'
import {group,mesh,ball,bar,rings,star,gold,bronze,leather,boot} from './model-parts.js'
import {paint} from './surfaces.js'

const {sin,cos,PI}=Math
const moonlight='#ffdf94', sunlight='#fff1a7'

// A solid, bevelled crescent. Offset arcs meet at the two horns, with a
// raised gold ridge running down both faces and a darker outer edge.
function crescent(head,gem,detail){
  const n=detail?16:10
  const arc=(a,i)=>a+(2*PI-2*a)*i/n
  const tip=1.09, offset=.16
  const x=.4*cos(tip)-offset,y=.4*sin(tip)
  const inset=Math.atan2(y,x),r=Math.hypot(x,y)
  const pos=[],rgb=[]
  function face(a,b,c,d,hex){
    const col=new T.Color(hex)
    pos.push(...a,...b,...c,...a,...c,...d)
    for(let i=0;i<6;i++)rgb.push(col.r,col.g,col.b)
  }
  function section(i){
    const a=arc(tip,i),b=arc(inset,i),h=Math.pow(sin(PI*i/n),.53)
    const outer=.4*cos(a),inner=offset+r*cos(b),top=.4*sin(a),base=r*sin(b)
    const ridge=(outer+inner)*.5,mid=(top+base)*.5
    return [[outer,top,.048*h],[ridge,mid,.107*h],[inner,base,.018*h],
      [inner,base,-.018*h],[ridge,mid,-.107*h],[outer,top,-.048*h]]
  }
  const metals=[gold,moonlight,bronze,moonlight,gold,'#ca7933']
  let last=section(0)
  for(let i=1;i<=n;i++){
    const next=section(i)
    for(let j=0;j<6;j++){
      const k=(j+1)%6
      face(last[j],next[j],next[k],last[k],metals[j])
    }
    last=next
  }
  const geo=new T.BufferGeometry()
  geo.setAttribute('position',new T.Float32BufferAttribute(pos,3))
  geo.setAttribute('color',new T.Float32BufferAttribute(rgb,3))
  mesh(head,geo,0xffffff)
  // Two-sided enamel inlays and a tiny charm hanging off the upper horn.
  for(const s of [-1,1]){
    mesh(head,new T.OctahedronGeometry(.073),gem,-.303,0,s*.105).scale.set(.8,1.3,.52)
    if(detail)star(head,sunlight,-.241,.182,s*.094,.043)
  }
  bar(head,gold,[.177,.349,0],[.212,.177,0],.011,.011,4)
  mesh(head,new T.OctahedronGeometry(.062),moonlight,.213,.13,0).scale.y=1.43
}

function lantern(head,color,dark,detail){
  // Open cage, wide peaked eaves, brass foot and a small carrying ring.
  const sides=8, phase=PI/8
  rings(head,bronze,[[-.374,.068],[-.276,.226],[-.25,.226],[-.25,0]],sides,phase,'facet')
  rings(head,gold,[[-.302,.201],[-.278,.242],[-.24,.242],[-.226,.202]],sides,phase,'braid')
  for(const x of [-.157,.157])for(const z of [-.157,.157]){
    bar(head,boot,[x,-.26,z],[x,.26,z],.026,.022,5)
    if(detail)for(const y of [-.227,.213])ball(head,gold,x,y,z,.041,.052,.041)
  }
  rings(head,gold,[[.237,0],[.237,.282],[.27,.291],[.285,.265]],sides,phase,'facet')
  rings(head,dark,[[.27,.29],[.305,.24],[.396,.09],[.411,0]],sides,phase,'facet')
  rings(head,color,[[.306,.243],[.342,.183]],sides,phase,'leather')
  ball(head,gold,0,.4,0,.081,.05,.081)
  if(detail)mesh(head,new T.TorusGeometry(.056,.013,4,10),gold,0,.469,0)
}

function sun(head,accent,detail){
  const halo=new T.TorusGeometry(.223,.037,5,detail?20:12)
  paint(mesh(head,halo,gold),'facet')
  // Four long and four short rays, each with a separate faceted shoulder.
  for(let i=0;i<8;i++){
    const a=i*PI/4, reach=i%2?.343:.447
    const ray=group(head)
    ray.rotation.z=a
    rings(ray,i%2?gold:sunlight,[[.212,.034],[.272,.077,.061],[reach,0]],4,PI/4,'facet')
    if(detail&&!(i%2)){
      for(const s of [-1,1])ball(ray,accent,0,.272,s*.046,.033,.052,.021)
    }
  }
  // An equatorial orbit keeps the silhouette legible edge-on.
  const orbit=mesh(head,new T.TorusGeometry(.239,.017,4,detail?18:12),bronze)
  orbit.rotation.x=PI*.39
  for(const s of [-1,1])ball(head,gold,0,s*.081,s*.224,.039)
}

export function dressStaff(arm,index,palette,detail){
  const staff=group(arm,.314,-.18,.303)
  staff.rotation.z=-.33
  if(index!==1&&index!==2&&index!==3){
    // Carved staff, floating crystal held in a gold split crown.
    paint(bar(staff,'#7c3b28',[0,-.62,0],[0,.822,0],.043,.061,8),'wood')
    for(const [y,h,r] of [[-.587,.088,.054],[-.18,.042,.071],[.171,.043,.071],[.696,.094,.084],[.849,.071,.115]])bar(staff,gold,[0,y,0],[0,y+h,0],r,r*1.13)
    ball(staff,bronze,0,.832,0,.134,.139,.108)
    for(const sign of [-1,1]){
      bar(staff,bronze,[0,.86,0],[sign*.167,1,0],.093,.07)
      bar(staff,gold,[sign*.167,.985,0],[sign*.193,1.172,0],.072,.043)
      bar(staff,gold,[sign*.19,1.166,0],[sign*.15,1.299,0],.048,0)
    }
    return
  }
  const [color,dark,accent,gem]=palette
  const timber=index===1?'#50406e':index===2?'#84402e':'#ac6032'
  paint(bar(staff,timber,[0,-.62,0],[0,.904,0],.047,.062,8),'wood')
  rings(staff,leather,[[-.192,.065],[.203,.069]],7,0,'leather')
  for(const y of [-.595,-.2,.17,.731])
    bar(staff,gold,[0,y,0],[0,y+.045,0],.07,.076,7)
  rings(staff,dark,[[.765,.066],[.843,.108],[.911,.083]],7,0,'facet')
  rings(staff,gold,[[.842,.111],[.883,.107],[.905,.081]],7)
  if(detail)ball(staff,gem,0,.817,.089,.039,.045,.02)
  // Match the arm-space pivot used for the independently animated jewel.
  const head=group(staff,0,1.23,0)
  if(index===1)crescent(head,gem,detail)
  else if(index===2)lantern(head,color,dark,detail)
  else sun(head,accent,detail)
}

// Only this part floats and spins. Its local Y remains the spin axis for
// all four styles, including the flame in the fixed lantern frame.
export function dressStone(stone,index,palette,detail){
  const gem=palette[3]
  if(index===1){
    rings(stone,gem,[[-.17,0],[-.045,.111],[.046,.108],[.156,0]],6,0,'facet')
    if(detail)rings(stone,moonlight,[[-.02,.114],[.002,.114]],6)
  }else if(index===2){
    rings(stone,gem,[[-.172,0],[-.103,.117],[-.014,.132],[.089,.073,.065,.028],[.183,0,0,-.013]],7,0,'facet')
    for(const s of [-1,1])ball(stone,sunlight,.021*s,-.062,.097*s,.059,.095,.044)
  }else if(index===3){
    paint(ball(stone,gem,0,0,0,.165,.165,.165,detail?1:0),'facet')
    if(detail)for(const s of [-1,1])star(stone,sunlight,0,0,.158*s,.079)
  }else{
    rings(stone,gem,[[-.227,0],[-.021,.151,.117],[.07,.137,.116],[.257,0]],5,0,'facet')
  }
}
