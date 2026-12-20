import {pillars,islandDistance} from './maps.js'

// One set of world-space pixel paintings for both the GPU and CPU renderers.
// Pixels are RGBA bytes, as in ImageData. No per-frame texture uploads.
const TAU=Math.PI*2
const rng=seed=>()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
const rgba=(r,g,b)=>(0xff000000|b<<16|g<<8|r)>>>0
const pixel=rgb=>rgba(rgb>>16,(rgb>>8)&255,rgb&255)
const palette=(...rgb)=>rgb.map(pixel)
const clamp=(v,n)=>Math.max(0,Math.min(v,n))
function image(width,height=width){
  return {width,height,pixels:new Uint32Array(width*height)}
}

function meadow(map,flowers){
  const ruins=map==='ruins',isles=map==='isles'
  const rand=rng(4763)
  const field=image(576)
  const {width:n,pixels}=field
  const turf=palette(0x446764,0x4c7166,0x547c69,0x5b826b,0x60886c,0x6a8f69,0x779664,0x849e65,0x95ac66)
  const blocks=palette(0x5e6166,0x737378,0x85848a,0x918e8c,0x999495,0xa9a09b,0xb9aca0,0xc0b39f)
  const moss=palette(0x595c42,0x656e46,0x7d8554,0x888d5d,0x99a567)
  const wood=palette(0x594146,0x865546,0xa76849,0xb57a54,0xc18657,0xd19361,0xe5ab6e,0xf5c990)
  const slate=ruins?palette(0x676978,0x727383,0x82818b,0x848692,0x8e8d95,0x9a949a):palette(0x34565d,0x3a6066,0x3e666b,0x446d70,0x4a7272,0x517777)
  const gold=palette(0xce985a,0xe6b365,0xf2c776,0xf6d68d,0xffe6a3,0xffefb8)
  const gem=palette(0x7abab0,0x9fe0c8,0xc0f4d2)
  const seam=pixel(0x34555e)
  const paths=Array.from({length:64*64},rand)
  function noise(x,z,period){
    const u=x/period,v=z/period,i=(u|0)&63,j=(v|0)&63,p=(i+1)&63,q=(j+1)&63
    const a=u-(u|0),b=v-(v|0)
    return (paths[64*j+i]*(1-a)+paths[64*j+p]*a)*(1-b)+(paths[64*q+i]*(1-a)+paths[64*q+p]*a)*b
  }

  for(let y=0;y<n;y++)for(let x=0;x<n;x++){
    const dx=x+.5-n/2,dz=y+.5-n/2
    const r2=dx*dx+dz*dz
    const u=x&~1,v=y&~1
    // Large, quiet color fields interrupted by ragged, two-texel tufts.
    const patches=noise(u,v,31)*3.2+noise(u,v,10)*2.65+noise(u,v,5)*1.6+rand()*.32
    if(r2>84*84 && (r2<265*265 || isles)){
      const a=Math.max(Math.abs(dx),Math.abs(dz)),b=Math.min(Math.abs(dx),Math.abs(dz))
      if(isles && a>139 && a<187 && b<24){
        const i=(a-139)|0,t=i%5
        const knots=paths[Math.floor(i/5)*64+Math.floor(b/3)]
        const nail=b>18 && b<20 && t===2
        pixels[y*n+x]=wood[nail?0:t===0?1:t===1?6:b>=21?2:3+(knots*3|0)]
      }else if(ruins){
        // Staggered ashlar with chipped, moss-lined mortar.
        const row=Math.floor(y/10),col=x+(row%2)*8
        const u=col%16,v=y%10,weather=paths[row*64+Math.floor(col/16)]
        const gap=u===0||v===0||(u===15||u===1)&&(v===1||v===9)
        const chip=rand()<.22&&(u===1||v===1||v===9||u===15)
        const edge=u===1||v===1?1:u===15||v===9?-1:0
        const l=(2+2.6*weather+.3*(patches-3.5))|0
        pixels[y*n+x]=patches>(gap?4.1:chip?4.3:6.1)?moss[clamp((patches|0)-3,4)]:
          blocks[gap?0:clamp(l+(chip?-1:edge),7)]
      }else pixels[y*n+x]=turf[clamp((patches|0)+(isles?1:0),8)]
      continue
    }
    const r=Math.sqrt(r2)
    const outer=r>200
    const angle=Math.atan2(dz,dx)+TAU
    const a=angle-Math.round(angle*16/TAU)*TAU/16
    const radial=Math.abs(a)*r
    // Irregular tesserae with a lighter edge along each line of brass.
    const block=paths[(x>>2&63)+64*(y>>2&63)]
    const worn=block<.15?-1:block>.81?1:0
    let tint=slate[clamp((patches*.6+worn)|0,5)]
    let brass=-1
    if(outer){
      if(r<268||r>282||Math.abs(r-271)<.75)brass=2
      const d=Math.abs(r-273)+radial*1.52
      if(d<20){
        brass=d>17||d<13&&d>8?2:-1
        tint=d>5?seam:gem[1+worn]
      }else if(radial>19&&radial<23&&Math.abs(r-275)<1)brass=1
    }else{
      if(Math.abs(r-81)<1||Math.abs(r-84)<.6||Math.abs(r-64)<1||Math.abs(r-61)<.6)brass=2
      if(r>64){
        const dist=Math.abs(r-80)+radial*1.45
        if(dist<8 && Math.cos(angle*8)>.7){
          brass=dist>6||dist<3.6?2:-1
          tint=seam
        }
      }else{
        // Eight compass points split down the middle like folded gold leaf.
        const sector=Math.round(angle*8/TAU)
        const alpha=angle-sector*TAU/8
        const reach=sector%2?44:60
        const along=r*Math.cos(alpha),across=r*Math.sin(alpha)
        const half=7.8*(reach-along)/(reach-16)
        if(along>=12 && Math.abs(across)<half)brass=across>0?4:1
        if(Math.abs(r-16)<1.5)brass=2
        if(r<14){
          const d=Math.abs(dx)+Math.abs(dz)
          tint=d<6?gem[worn+1]:seam
          brass=d>=8&&d<13?2:-1
        }
      }
    }
    pixels[y*n+x]=brass<0?tint:gold[brass+worn]
  }
  // Individually placed 5x7 pixel runes, facing the center of the dial.
  const glyphs=[[4,10,17,14,4,4,4],[17,18,20,24,20,18,17],[16,8,31,2,4,8,16],
    [4,10,17,10,4,10,17],[4,12,22,5,4,4,4],[17,17,10,4,10,17,17]]
  for(let j=0;j<32;j++){
    if(j%4===0)continue
    const a=j*TAU/32,cos=Math.cos(a),sin=Math.sin(a)
    const glyph=glyphs[j%6]
    for(let i=0;i<7;i++)for(let k=-2;k<=2;k++)if(glyph[i]&(1<<(2-k))){
      const x=Math.floor(288+(75-i)*cos-k*sin)
      const y=Math.floor(288+(75-i)*sin+k*cos)
      pixels[y*n+x]=pixels[y*n+x+1]=gold[2]
    }
  }

  // Flat painted stones, clumps of shamrock and tiny cross-shaped wildflowers.
  const rock=palette(0x475e57,0x686772,0x827a81,0x9c9090,0xb3a99e,0xc3b7aa)
  const petal=palette(0xffe692,0xfff0cc,0xf1a5b8,0xffda73)
  function stamp(cx,cy,rows,colors){
    for(let j=0;j<rows.length;j++){
      const row=rows[j]
      for(let i=0;i<row.length;i++)if(row[i]!=='.'){
        pixels[(cy+j)*n+cx+i]=colors[+row[i]]
      }
    }
  }
  for(let j=ruins?40:0;j<(ruins?156:610);j++){
    const a=rand()*TAU,r=Math.sqrt(91**2+rand()*(248**2-91**2))
    const x=Math.floor(288+r*Math.cos(a)),y=Math.floor(288+r*Math.sin(a))
    if(isles&&Math.max(Math.abs(x-288),Math.abs(y-288))>130&&Math.min(Math.abs(x-288),Math.abs(y-288))<34)continue
    if(j<38){
      stamp(x,y,['..55444...','.544443333','4444333322','4333322221','3222222111','.11111110.','..000000..'],rock)
    }else if(j<130){
      const wx=(x+2.5)/12-24,wz=(y+2.5)/12-24
      if(isles&&islandDistance(wx,wz)>-.54)continue
      flowers.push({x:wx,z:wz,petal:petal[j%4]})
      stamp(x,y,['..1..','.100.','4.2.3','.222.'],turf)
    }else{
      stamp(x,y,j%2?['.6..7','..61.','..1..']:['.2...7.', '..61.6.', '...1..2'],turf)
    }
  }
  if(ruins||isles)castShadows(field,ruins)
  return field
}

// Bake contact and angled shadows into the floor atlas. A single max-union
// mask avoids stacking the arch and pier shadows at their joins.
function castShadows({width:n,pixels},ruins){
  const mask=new Uint8Array(n*n)
  function brush(x,z,r,value){
    const u=(x+24)*12,v=(z+24)*12,l=r*12
    for(let i=Math.floor(u-l);i<=u+l;i++)for(let j=Math.floor(v-l);j<=v+l;j++){
      const d2=((i+.5-u)**2+(j+.5-v)**2)/(l*l)
      if(d2>=1)continue
      const k=i+j*n
      mask[k]=Math.max(mask[k],d2<.63?value:d2<.87?value*.7:value*.36)
    }
  }
  const shade=(x,z,h,r)=>brush(x+h*.59,z-h*.41,r,42)
  if(ruins){
    for(let i=0;i<pillars.length;i++){
      const {x,z,r,h}=pillars[i]
      for(let y=0;y<=h;y+=.2)shade(x,z,y,r*1.17)
      brush(x,z,r*1.67,53)
      brush(x,z,r*1.3,70)
      if(i<8&&i%2===0){
        const q=pillars[i+1]
        for(let k=0;k<=24;k++){
          const t=k/24
          shade(x+(q.x-x)*t,z+(q.z-z)*t,h+Math.sin(Math.PI*t)*1.15,.85)
        }
      }
    }
  }else{
    for(const a of [-15.6,-11.6,11.6,15.6])for(const b of [-1.94,1.94]){
      brush(a,b,.55,56)
      brush(b,a,.55,56)
    }
  }
  for(let i=0;i<mask.length;i++)if(mask[i]){
    const a=mask[i]/255,c=pixels[i]
    pixels[i]=rgba((c&255)*(1-a),((c>>8)&255)*(1-a),((c>>16)&255)*(1-a*.57))
  }
}

function magma(){
  const rand=rng(704)
  const lava=image(128)
  const tones=palette(0x803855,0x944052,0xab464b,0xc45541,0xe66a39,0xff9340,0xffb95a,0xffdb74)
  // Tileable cellular crust. Distance to the bisector of the closest two
  // sites defines branching fissures, with the brightest light in the gaps.
  const n=11
  const points=Array.from({length:n*n},()=>[rand(),rand(),rand()])
  for(let y=0;y<128;y++)for(let x=0;x<128;x++){
    const u=n+x*n/128+.17*Math.sin(y*TAU/32)+.067*Math.cos((x-2*y)*TAU/16)
    const v=n+y*n/128+.19*Math.cos(x*TAU/32)+.08*Math.sin((x+y)*TAU/16)
    let a=10,b=10,value=0
    for(let i=(u|0)-1;i<=(u|0)+1;i++)for(let j=(v|0)-1;j<=(v|0)+1;j++){
      const p=points[(j%n)*n+(i%n)]
      const d=(u-i-p[0])**2+(v-j-p[1])**2
      if(d<a){b=a;a=d;value=p[2]}
      else if(d<b)b=d
    }
    const gap=Math.sqrt(b)-Math.sqrt(a)
    const heat=1.2*value+.3*rand()
    const c=gap<.11?6+heat-3*gap:gap<.21?4+heat:heat+Math.sqrt(a)*2.6
    lava.pixels[y*128+x]=tones[clamp(c|0,7)]
  }
  return lava
}

function panorama(map){
  const sky=image(1024,160)
  const {width:w,height:h,pixels}=sky
  const rand=rng(153)
  // The panorama wraps at +/- pi. Its bottom row lies below the horizon.
  const colors=map==='ruins'?[[253,223,191],[225,206,201],[197,194,205],[179,181,199],[161,171,193],[149,164,188],[138,158,181]]:
    map==='isles'?[[255,219,179],[255,207,181],[189,183,211],[147,172,212],[125,155,201],[110,142,195],[97,128,183]]:
      [[255,183,143],[242,149,154],[200,126,174],[142,112,171],[91,89,150],[70,72,133],[68,65,123]]
  for(let y=0;y<h;y++){
    const f=y/27,i=f|0,k=f-i
    const c=colors[i].map((v,j)=>Math.round(v*(1-k)+colors[i+1][j]*k))
    pixels.fill(pixel((c[0]<<16)|(c[1]<<8)|c[2]),y*w,(y+1)*w)
  }
  // Hand-stacked stair steps, sparse enough to leave the UI legible.
  for(let j=0;j<66;j++){
    const x=rand()*w|0,y=22+(rand()**1.5*84|0)
    const shade=map==='ruins'?palette(0xffe6c6,0xf1dfd4,0xe0d5cf):map==='isles'?palette(0xffcfaa,0xffe2ca,0xffecd4):y<36?palette(0xffbc92,0xffac97,0xec92a3):y<63?palette(0xf7a99e,0xec99a2,0xdb91a9):palette(0xdd98ac,0xd18faf,0xc087ae)
    const length=5+rand()*17|0
    for(let u=-length;u<length;u++){
      const t=1-Math.abs(u/length)
      const height=1+Math.floor(t*(1+Math.sin(u*.54)*.42)*length*.66)
      for(let v=0;v<height;v++)pixels[(y+v)*w+((x+u)&1023)]=shade[v===0?0:v<3?1:2]
    }
  }
  return sky
}

function mist(){
  const sea=image(128)
  const colors=palette(0x8193bf,0x8da1ca,0x99aed8,0xa2b9df,0xb3c6e4,0xc5cfe9,0xcfd9eb)
  for(let y=0;y<128;y++)for(let x=0;x<128;x++){
    const u=x*TAU/128,v=y*TAU/128
    const billows=Math.cos(2*u-v)+Math.sin(2*v+u)+.68*Math.cos(u*4+v*5)+.19*Math.sin(u*19-v*11)
    sea.pixels[y*128+x]=colors[clamp(Math.round(3+billows),6)]
  }
  return sea
}

const cache=new Map()
export function terrainMaps(map='arena'){
  if(!cache.has(map)){
    const flowers=[]
    cache.set(map,{grass:meadow(map,flowers),fire:map==='arena'?magma():mist(),sky:panorama(map),flowers})
  }
  return cache.get(map)
}
