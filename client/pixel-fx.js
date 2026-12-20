import {clipRows} from './spell-clips.js'

// Both renderers sample one bottom-up RGBA atlas. Small sprites use bigger
// texels than the two ults. The last rows hold the imported animations.
const {sin,cos,hypot,floor,max,min,abs,atan2,PI}=Math
const TAU=2*PI
export const tile=64, frames=8
const gold=[0x752039,0xc43228,0xff612b,0xff9b2e,0xffdb53,0xfff095,0xffffef]
const voids=[0x240e48,0x431777,0x672ac3,0x9951ff,0xd18aff,0xffb3bd,0xffe6ac,0xfffcec]
const hash=(x,y)=>((Math.imul(x,3020177)^Math.imul(y,909791))>>>6)%97/97
const ramp=(colors,v)=>colors[max(0,min(colors.length-1,floor(v)))]
const tint=(c,a=1)=>((a*255)<<24)|c

function horizon(x,y,t){
  // Lensed arcs recede behind the black disc. The near side of the
  // accretion disc crosses the front of it in a second, flatter ellipse.
  const u=x*.974+y*.227, v=y*.974-x*.227
  const d=hypot(u,v), a=atan2(v,u)
  const l=hypot(u,v*5.2), b=atan2(v*5.2,u)
  const ray=sin(a*4+t*2)+.55*cos(a*8-t)
  let col=0
  if(d<20+ray)col=tint(0x6730ae,.32)
  if(d<16+ray*.5)col=tint(0x41138a,.82)
  const band=l+1.25*sin(b*3+t+l*.15)+.85*cos(b*5+t*2)
  if(band<29 && band>13 && (v<0 || d>11)){
    const heat=6.9-abs(band-20)*.69+sin(b*4+t*3+l*.31)
    col=tint(ramp(voids,heat))
  }
  if(d<14+ray*.48 && d>=10.5)col=tint(ramp(voids,6.6-1.6*abs(d-11.1)+ray))
  if(d<11)col=tint(d<9.5?0x080419:0x230f40)
  if(v<0 && band>15 && band<22)col=tint(ramp(voids,7.8-abs(band-18)*1.13+cos(5*b+t*2)))
  if(abs(u)<21 && v>0 && abs(hypot(u,v*1.14)-17-ray*.43)<.52 && sin(a*6+t)>-.38)col=tint(0xc782ff)
  if(d>14 && d<29 && hash(floor(x),floor(y))>.987 && cos(a*13+t)>.15)col=tint(0xffdac7)
  return col
}

function meteor(x,y,t){
  const u=x+.19*y, v=y+11
  const a=atan2(v,u), d=hypot(u,v)
  const wave=sin(u*1.2+v*.45-t*2)+2*cos(u*.63+v*.18-t)
  const tail=abs(u+wave*.85)+max(v,0)*.35+wave
  let col=0
  if(v>=0&&tail<18)col=tint(ramp(gold,5.9-tail*.29+sin(v*.24-t)),v>35?.78:1)
  if(d<19+wave*.93)col=tint(ramp(gold,7.5-(d-13)*.75+.46*wave))
  if(d<13+sin(5*a+t)*.87+cos(3*a-t)*.65){
    // Joints between the turning plates reveal molten rock.
    const X=u*cos(t)+v*sin(t), Y=v*cos(t)-u*sin(t)
    const crack=min(abs(sin(.34*X+.18*sin(Y))),abs(cos(.36*Y+.58*sin(.53*X))))
    if(crack<.18)return tint(crack<.07?0xffdc54:0xff752d)
    const face=1.6+.1*u-.076*v+.85*cos(.34*X)*sin(.36*Y)
    return tint(ramp([0x361733,0x542139,0x802538,0xb53a30,0xed5527],face))
  }
  if(!col&&v>0&&abs(u)<22&&sin(v*.52-t*2)>0&&hash(x,v)>.964)col=tint(0xffc334)
  return col
}

function flame(x,y,t){
  const h=y+11
  const v=h<0?-h*1.15:h*.51
  const tongue=x+sin(h*.32-t)*1.9+cos(h*.42-t*2)*.75
  const d=hypot(tongue,v)+sin(.97*x+h*.35-t)*min(2.5,max(.25,h*.2))+.8*cos(h*.64+t)
  if(d<6.35 && h<5)return tint(ramp(gold,6.8-.45*d))
  if(d<11.5)return tint(ramp(gold,5.3-d*.35))
  return h>0&&hash(x,y)>.968&&sin(t-h)>.5?tint(0xffc951):0
}

function star(x,y,t){
  const d=abs(x)+abs(y),k=abs(x*y)
  const l=7+sin(t)*1.5
  if(d<3.75||(d<l-1&&k<3))return tint(0xfffee4)
  if(d<5||k<6&&d<l+1)return tint(0xffd441)
  if(d<6||k<8&&d<l+1)return tint(0xff8126)
  return 0
}

function flash(x,y,t){
  const d=hypot(x,y),a=atan2(y,x),k=t/TAU
  const radius=4+9*k, ray=cos(a*8+t*.14)*2.1+sin(a*4)*1.5
  if(abs(d-radius-ray*.74)<1.9*(1-k))return tint(0xfff5cc)
  if(d<radius+ray&&d<12*(1-k))return tint(ramp(gold,7-d*.5))
  if(d>radius&&d<radius+2&&cos(5*a-2*k)>.65)return tint(0xff9e43)
  return 0
}

function cross(x,y,t){
  const u=abs(x),v=abs(y)
  if(max(u,v)>6+cos(t)||min(u,v)>2)return 0
  return tint(min(u,v)<1&&max(u,v)<5?0xf9ffe0:0x72ffb5)
}

// Grayscale sprites are tinted per instance. The shield stays clear in the
// middle so the mage and nearby projectiles remain visible.
export const BLOCK=0, BALL=1, BUBBLE=2, RING=3, ARC=4, SHARD=5
function shape(x,y,t){
  const d=hypot(x,y)
  switch(Math.round(t*frames/TAU)){
    case BLOCK:return tint(0xffffff)
    case BALL:
      if(d>15.5)return 0
      if(hypot(x+5,y-6)<3.5)return tint(0xffffff)
      return tint(d>13?0x868686:x-y>5?0xc6c6c6:0xf2f2f2)
    case BUBBLE:
      if(d>15.8)return 0
      if(d>14.5||d>12&&d<13.4&&x<0&&y>5)return tint(0xffffff)
      return tint(0xffffff,d>12?.26:.075)
    case RING:return d>14&&d<15.9?tint(0xffffff):0
    case ARC:return d>13&&d<15.9&&cos(atan2(y,x)*6)>-.48?tint(0xffffff):0
    case SHARD:return abs(x)+abs(y)<16?tint(x<0?0xffffff:0xb7b7b7):0
    default:return 0
  }
}

function boulder(x,y,t){
  const u=x*cos(t)+y*sin(t), v=y*cos(t)-x*sin(t)
  const d=hypot(u,v)+sin(atan2(v,u)*6)
  if(d>15)return 0
  const split=abs(sin(u*.32+sin(v*.39)))<.17||abs(cos(v*.33+sin(u*.22)))<.12
  return tint(d>13.6?0x482337:split?0x693645:x-y<-5?0xe19069:x-y<6?0xa85a50:0x763847)
}

const art=[[horizon,1],[meteor,1],[flame,2],[star,3.2],[flash,2],[cross,4],[shape,2],[boulder,2]]
export const clipStart=art.length, rows=clipStart+clipRows, width=frames*tile
export const BH=0, METEOR=1, FIRE=2, STAR=3, FLASH=4, HEAL=5, SHAPE=6, BOULDER=7
let data
export function atlas(){
  if(data)return data
  data=new Uint8Array(width*tile*rows*4)
  for(const [row,[paint,q]] of art.entries())for(let f=0;f<frames;f++){
    for(let i=0;i<tile;i++)for(let j=0;j<tile;j++){
      const x=floor((j+.5-tile*.5)/q), y=floor((i+.5-tile*.5)/q)
      const rgba=paint(x+.5,y+.5,f*TAU/frames)
      const k=((row*tile+i)*width+tile*f+j)*4
      data[k]=rgba>>16;data[k+1]=rgba>>8;data[k+2]=rgba;data[k+3]=rgba>>>24
    }
  }
  return data
}

// Decode before creating either renderer's texture. Keep frame order and
// flip only the scanlines inside each tile (PNG starts at the top).
export async function prepareEffects(){
  const image=new Image()
  image.src='./spell-fx.png'
  await image.decode()
  const canvas=document.createElement('canvas')
  canvas.width=width
  canvas.height=tile*clipRows
  if(image.naturalWidth!==width||image.naturalHeight!==canvas.height)throw Error('Unexpected spell atlas size')
  const ctx=canvas.getContext('2d')
  ctx.drawImage(image,0,0)
  const pixels=ctx.getImageData(0,0,width,canvas.height).data
  const dest=atlas(),stride=width*4
  for(let y=0;y<canvas.height;y++){
    const line=floor(y/tile)*tile+tile-1-y%tile
    dest.set(pixels.subarray(line*stride,(line+1)*stride),(clipStart*tile+y)*stride)
  }
}

// The effects clock only animates ornament. The server's countdown controls
// the collapse, meteor arrival and burn, including for newly reconnected players.
export function singularity(fx,q){
  const {x,z,r,left,duration}=q,t=fx.clock
  const grow=.58+.42*min(1,(duration-left)*4)
  const s=r*.78*grow*(.95+.035*sin(8*t))*min(1,.34+left*3.1)
  fx.sprite(BH,floor(t*12),x,1.8,z,s,s,1)
  const count=fx.software?19:56
  for(let i=0;i<count;i++){
    const p=(t*.73+i*.618)%1, a=i*2.4+3.1*p+2.6*p*p+t*1.5
    const d=r*(.95-p*.83), y=.21+1.8*p*p+sin(i*7+p*4)*p*.38
    const size=.08+.123*(i%4)/4
    fx.mote(x+cos(a)*d,y,z+sin(a)*d,size,i%5===0?'#ffe5ab':i%3?'#d190ff':'#7023d2',min(1,left*8,p*7))
  }
}

export function fallingRock(fx,q){
  const t=fx.clock, k=q.left/q.duration, x=q.x+4*k,z=q.z,y=3.35+21*k*(1.38-.38*k)
  fx.sprite(METEOR,floor(t*14),x,y,z,6.18,7.3,1)
  const n=fx.software?6:21
  for(let i=0;i<n;i++){
    const p=(t*2.35+i/n)%1, a=i*2.4
    fx.mote(x+cos(a)*2+p*.9,y+p*6,z+sin(a)*1.7,.21*(1-p)+.05,i%2?'#ff8b38':'#ffce45',1-p)
  }
}

export function nova(fx,e,t){
  const {x,z,r}=e, collapse=e.spell==='blackhole'
  const wave=1-(1-t)**3, n=fx.software?15:49
  if(collapse){
    fx.sprite(BH,0,x,1.8,z,3.5*(1-t),3.5*(1-t),max(0,1-t*6))
    fx.sprite(STAR,floor(8*t),x,1.8,z,7*(1-t),5*(1-t),max(0,1-t*2))
    for(let i=0;i<8;i++){
      const a=i*TAU/8, d=r*wave*.86, size=1.36*(1-t)
      fx.sprite(STAR,floor(9*t)+i,x+cos(a)*d,1.5+sin(3*a)*wave,z+sin(a)*d,size,size,1-t)
    }
  }
  for(let i=0;i<n;i++){
    const a=2.4*i, d=(.38+.62*hash(i,8))*r*wave
    const h=(.7+4.4*hash(i,25))*4*t*(1-t)+.3
    const u=x+d*cos(a),v=z+d*sin(a), size=.18+.35*hash(i,6)
    if(!collapse&&i%3===0)fx.sprite(FIRE,floor(t*13+i),u,h,v,size*3,size*4,1-t*t)
    else fx.mote(u,h,v,size*(1-t),collapse?(i%2?'#ca7cff':'#ffefcc'):(i%2?'#281429':'#ffcf3a'),1-t*t)
  }
}

// A decal survives the damage zone, but loses its hot rim the moment the
// server stops reporting fire. At most one outstanding meteor per caster.
export class Scars {
  marks=new Map()
  track(t,source,remaining){
    const key=source.owner??source.id
    this.marks.set(key,{x:source.x,z:source.z,r:source.r,end:t+remaining})
  }
  render(fx,zones){
    const t=fx.clock
    for(const z of zones)if(z.kind==='fire'&&z.spell==='meteor')this.track(t,z,z.left)
    for(const [key,m] of this.marks){
      const age=t-m.end
      if(age>=2.4){this.marks.delete(key);continue}
      fx.scar(m.x,m.z,m.r,min(1,(2.4-age)/2.4),max(0,min(1,-age/5)))
    }
  }
}
