import * as T from './three.js'
import {group,mesh,ball,bar,rings,star,gold,bronze,leather} from './model-parts.js'
import {paint} from './surfaces.js'

export function dressHat(hat,index,palette,detail){
  if(index===1)return crown(hat,palette,detail)
  if(index===2)return mushroom(hat,palette,detail)
  if(index===3)return topHat(hat,palette,detail)
  const [color,dark,,gem]=palette,n=detail?22:14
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
}

// Give the crown's points and the cut vanes of the feather real thickness.
function cutout(parent,color,points,depth){
  const shape=new T.Shape(points.map(([x,y])=>new T.Vector2(x,y)))
  shape.closePath()
  return mesh(parent,new T.ExtrudeGeometry(shape,{depth,bevelEnabled:false}),color)
}

function crown(hat,[color,dark,,gem],detail){
  const n=detail?24:16
  // A soft velvet cap billows above the engraved circlet.
  rings(hat,dark,[[.008,.34],[.023,.479],[.082,.515],[.126,.493]],n,0,'leather')
  rings(hat,color,[[.079,.465],[.26,.484],[.408,.45],[.526,.358],[.606,.196],[.61,0]],n,0,'coat')
  rings(hat,bronze,[[.072,.484],[.115,.529],[.301,.54],[.341,.499],[.328,.425]],n,0,'leather')
  rings(hat,gold,[[.073,.51],[.103,.546],[.145,.546],[.165,.526]],n,0,'braid')
  rings(hat,gold,[[.17,.532],[.278,.548],[.314,.55],[.339,.509]],n,0,'scarf')
  for(let i=0;i<8;i++){
    const side=group(hat),small=i%2
    side.rotation.y=i*Math.PI/4
    const point=group(side,0,.29,.476)
    point.rotation.x=.33
    const h=small?.321:.505
    const leaf=cutout(point,gold,[
      [-.205,0],[-.205,.052],[-.118,h*.35],[-.052,h*.68],[0,h],
      [.052,h*.68],[.118,h*.35],[.205,.052],[.205,0]
    ],.062)
    paint(leaf,'facet')
    ball(point,'#ffde81',0,h,.031,small?.046:.064)
    const jewel=group(side,0,.335,.554)
    jewel.rotation.x=.22
    const r=small?.082:.119
    mesh(jewel,new T.OctahedronGeometry(r*1.35),bronze).scale.set(.91,1.22,.44)
    mesh(jewel,new T.OctahedronGeometry(r*1.17),'#ffe39a',0,0,.033).scale.set(.9,1.22,.43)
    paint(mesh(jewel,new T.OctahedronGeometry(r),small?'#fa3e67':gem,0,0,.066),'facet').scale.set(.85,1.23,.69)
    if(detail)ball(jewel,'#fff6d0',-.021,.039,.11,.015,.022,.011)
    if(detail||!small)ball(point,'#fff1c3',0,h*.59,.06,.025)
  }
  rings(hat,gold,[[.581,.14],[.638,.105],[.657,0]],10,0,'braid')
  paint(mesh(hat,new T.OctahedronGeometry(.106),gem,0,.685),'facet')
}

function mushroom(hat,[color,dark],detail){
  const n=detail?24:16,cap=group(hat)
  cap.rotation.z=.046
  rings(hat,dark,[[.01,.327],[.014,.471],[.102,.479],[.137,.426]],n,0,'brim')
  rings(hat,color,[[.041,.473],[.069,.49],[.14,.462]],n,0,'scarf')
  // Fluted cream gills sit inside the curled lower lip.
  rings(cap,'#e7b384',[[.114,.406],[.116,.585],[.069,.822],[.115,.885]],n,0,'brim')
  for(let i=0;i<n;i++){
    const gill=group(cap)
    gill.rotation.y=i*Math.PI*2/n
    bar(gill,'#ffdfa1',[0,.119,.473],[0,.074,.812],.021,.034,4)
  }
  const red=new T.Color('#ed4142').lerp(new T.Color(color),.2)
  const dome=[[.083,.822],[.116,.882],[.19,.9],[.414,.805],[.63,.606],[.785,.356],[.849,.15],[.854,0]]
  rings(cap,red,dome,n,0,'hat')
  // Each patch lies tangent to the section of the dome underneath it.
  function spot(row,t,angle,r){
    const [y0,r0]=dome[row],[y1,r1]=dome[row+1]
    const patch=group(cap)
    patch.rotation.y=angle
    const dot=ball(patch,'#ffedbc',0,y0+(y1-y0)*t,r0+(r1-r0)*t,r,.031+r*.087,r*.91,detail?1:0)
    dot.rotation.x=Math.atan2(y1-y0,r0-r1)
  }
  for(let i=0;i<8;i++){
    const a=i*Math.PI/4
    spot(3,i%2?.28:.65,a+.095,i%2?.117:.158)
    spot(2,i%2?.45:.76,a+.455,i%2?.058:.083)
    if(i%2===0)spot(4,.69,a+.745,.123)
    if(detail&&i%2)spot(4,.32,a+.37,.05)
  }
  spot(5,.56,.05,.101)
  spot(5,.33,2.77,.121)
  spot(5,.14,4.76,.062)
}

function topHat(hat,[color,dark,accent,gem],detail){
  const n=detail?24:16
  // Satin lining, rolled brim, flared felt and an inset flat top.
  rings(hat,dark,[[.034,.32],[.021,.616,.578],[.073,.79,.722],[.126,.804,.736]],n,0,'brim')
  rings(hat,gold,[[.078,.795,.727],[.1,.808,.739],[.12,.808,.739]],n,0,'braid')
  rings(hat,color,[[.113,.806,.736],[.154,.772,.706],[.122,.49],[.453,.447],[.822,.503],[.972,.554],[1.026,.534],[1.034,.496],[1.021,0]],n,0,'hat')
  rings(hat,dark,[[.954,.551],[.986,.564],[1.029,.542],[1.041,.482],[1.024,.46]],n,0,'leather')
  rings(hat,dark,[[.133,.503],[.387,.479],[.409,.453]],n,0,'leather')
  rings(hat,accent,[[.16,.509],[.341,.492],[.38,.484]],n,0,'scarf')
  rings(hat,gold,[[.184,.512],[.215,.51]],n,0,'braid')
  for(const z of [-1,1]){
    const brooch=group(hat,0,.275,z*.51)
    if(z<0)brooch.rotation.y=Math.PI
    ball(brooch,bronze,0,0,0,.136,.136,.037)
    star(brooch,gold,0,0,.025,.164,5)
    paint(mesh(brooch,new T.OctahedronGeometry(.071),gem,0,0,.055),'facet')
  }
  // Two serrated vanes meet along a curved quill, visible from both sides.
  const feather=group(hat,-.367,.245,.324)
  feather.rotation.y=-.23
  const spine=[[0,0],[-.134,.264],[-.261,.622],[-.45,.892],[-.6,.988]]
  cutout(feather,accent,[
    ...spine,[-.62,.831],[-.582,.696],[-.474,.631],[-.564,.649],
    [-.505,.495],[-.383,.434],[-.478,.444],[-.397,.326],[-.267,.245],[-.099,.19]
  ],.034)
  const light=new T.Color(accent).lerp(new T.Color('#fff1be'),.4)
  cutout(feather,light,[
    ...spine,[-.369,.959],[-.23,.863],[-.232,.778],[-.18,.818],
    [-.111,.69],[-.135,.569],[-.078,.627],[-.055,.456],[-.103,.225]
  ],.034)
  for(let i=1;i<spine.length;i++){
    bar(feather,'#ffde86',[...spine[i-1],.017],[...spine[i],.017],.031-i*.002,.029-i*.002,6)
  }
  ball(feather,gold,-.039,.061,.022,.065)
}
