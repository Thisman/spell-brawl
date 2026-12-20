import {t} from './i18n.js'
import {onLanguageChange} from './locale.js'
import {paint} from './surfaces.js'
import {group,ball,bar,rings,bake,glow,star,gold,bronze,leather,boot} from './model-parts.js'
import {normalizeOutfit,piece} from './outfit.js'
import {dressHat} from './hats.js'
import {dressCloak} from './cloaks.js'
import {dressStaff,dressStone} from './staffs.js'

export const skins = [
  // robe, lining, ribbon, crystal, title
  ['#8953cc','#482b79','#fa792e','#5fe3ed'],
  ['#3675aa','#1c355f','#6ee6cc','#8ceffd'],
  ['#c44151','#75223b','#ffcd57','#ff8b50'],
  ['#25876c','#18524b','#ffab40','#7ceab0'],
  ['#e674aa','#79325e','#8457dc','#ee9fff'],
  ['#414155','#252339','#df4955','#ffca54'],
]
function translateSkins(){
  const names=t('skin.names')
  skins.forEach((palette,i)=>palette[4]=names[i])
}
translateSkins()
onLanguageChange(translateSkins)
const tau=Math.PI*2
export function mage(parent,skin,detail=false,outfit=0) {
  outfit=normalizeOutfit(outfit)
  const palette=skins[skin]||skins[0]
  const [color,dark,,gem]=palette
  const staff=piece(outfit,2)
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
  const animateCloak=dressCloak(body,suit,piece(outfit,1),palette,detail)
  bake(suit,false,detail)
  const hat=group(body,0,1.055)
  dressHat(hat,piece(outfit,0),palette,detail)
  bake(hat,false,detail)
  const arms=[-1,1].map((s,i)=>{
    const arm=group(body,s*.3,.439,.018)
    paint(bar(arm,color,[0,0,0],[s*.213,-.167,.17],.14,.186,9),'hide')
    paint(bar(arm,dark,[s*.165,-.131,.13],[s*.238,-.187,.19],.19,.189,9),'hide')
    bar(arm,gold,[s*.198,-.149,.152],[s*.217,-.167,.168],.198,.198,9)
    paint(ball(arm,boot,s*.279,-.188,.24,.135,.141,.129,1),'hide')
    ball(arm,leather,s*.222,-.139,.331,.072,.076,.068,1)
    if(i===1)dressStaff(arm,staff,palette,detail)
    bake(arm,false,detail);return arm
  })
  const stone=group(arms[1],.709,.984,.303)
  dressStone(stone,staff,palette,detail)
  const jewel=bake(stone,false,detail)
  jewel.material.emissive.set(gem).multiplyScalar(.28)
  glow(stone,0,0,0,gem,.93,.69)
  const phase=Math.random()*tau
  let stride=0,attack=0
  g.scale.setScalar(detail?1:.77)
  return {g,outfit,cast(){attack=1},update(t,dt,speed=0,air=0){
    const a=t*2.7+phase,w=Math.min(1,speed/5),step=Math.sin(stride)
    stride+=dt*(2+w*12)
    attack=Math.max(0,attack-dt*3.4)
    const power=Math.sin(attack*Math.PI)
    body.position.y=.4+.015*Math.sin(a)+w*.045*Math.abs(step)
    body.rotation.z=.022*Math.sin(a*.51)+step*w*.068
    body.rotation.x=w*.11+power*.18
    legs.forEach((f,i)=>{f.rotation.x=(i?1:-1)*(.62*w*step+air*.45);f.position.y=.36+w*.066*Math.max(0,step*(i?1:-1))})
    animateCloak(a,w)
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
