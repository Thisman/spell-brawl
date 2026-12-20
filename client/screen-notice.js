import {drawWizard} from './small-wizard.js'

export function screenMode(width,height){
  if(Math.min(width,height)<600||Math.max(width,height)<768)return 'small'
  return width>height?'play':'rotate'
}

const messages={
  small:['Экран слишком','маленький','Откройте игру на компьютере','или планшете.','Минимум 768 × 600'],
  rotate:['Поверните','планшет','Игра работает только','в горизонтальном режиме.','']
}
export const noticeLabel=mode=>messages[mode].join(' ').trim()

// A single still frame. There is no render loop or 3D context on unsupported screens.
export function drawNotice(ctx,w,h,mode,{sky,logo}){
  const [first,second,line1,line2,minimum]=messages[mode]
  const wide=w>h*1.25
  const ink='#20112f'
  const box=(x,y,width,height,color)=>{
    ctx.fillStyle=color
    ctx.fillRect(x,y,width,height)
  }
  ctx.save()
  box(0,0,w,h,'#4b396b')
  if(sky){
    const cover=Math.max(w/sky.width,h/sky.height)
    ctx.drawImage(sky,(w-sky.width*cover)*.95,(h-sky.height*cover)*.5,sky.width*cover,sky.height*cover)
    box(0,0,w,h,'#18092f35')
  }
  ctx.translate(Math.round(w/2),Math.round(h/2))
  const zoom=wide?Math.min(w/744,h/396,1.4):Math.min(w/390,h/680,1.42)
  ctx.scale(zoom,zoom)
  function label(text,y,size,color,weight=400,shadow='#170d2a'){
    ctx.font=weight+' '+size+'px "Spell Brawl UI", sans-serif'
    ctx.textAlign='center'
    ctx.textBaseline='middle'
    ctx.fillStyle=shadow
    ctx.fillText(text,0,y+Math.round(size*.09),316)
    ctx.fillStyle=color
    ctx.fillText(text,0,y,316)
  }
  function star(x,y,p){
    box(x-p,y-3*p,2*p,6*p,'#ffb03d')
    box(x-3*p,y-p,6*p,2*p,'#ffb03d')
    box(x-p,y-2*p,2*p,4*p,'#fff290')
    box(x-2*p,y-p,4*p,2*p,'#fff290')
    box(x-p,y-p,2*p,2*p,'#fffce7')
  }
  // The logo and mage sit beside the message if a phone is turned sideways.
  ctx.save()
  if(wide)ctx.translate(-184,134)
  if(logo)ctx.drawImage(logo,-120,-310,240,160)
  else label('SPELL BRAWL',-228,35,'#ffd957',700)
  star(-109,-77,3)
  star(-130,-16,1.5)
  star(102,-106,2)
  star(123,-56,3)
  if(wide)drawWizard(ctx,-80,-126,4)
  ctx.restore()
  if(wide)ctx.translate(162,-158)
  const base=32, height=minimum?248:206
  function panel(inset,color,offset=0){
    const x=-174+inset,y=base+inset+offset,width=348-inset*2,h=height-inset*2
    box(x+12,y,width-24,h,color)
    box(x+6,y+6,width-12,h-12,color)
    box(x,y+12,width,h-24,color)
  }
  panel(0,ink,7)
  panel(0,ink)
  panel(4,'#78528e')
  panel(8,'#382653')
  box(-156,base+4,312,4,'#e5afcf')
  box(-153,base+8,306,4,'#70437f')
  if(!wide){
    box(-60,base+3,120,7,ink)
    drawWizard(ctx,-80,base-157,4)
  }
  for(const x of [-150,150])star(x,base+25,2)
  const headingSize=mode==='small'?29:34
  label(first,base+49,headingSize,'#fff3d4',700,'#803e44')
  label(second,base+86,headingSize,'#ffd458',700,'#a04c2d')
  for(const x of [-112,16])box(x,base+117,96,3,'#765080')
  star(0,base+118,2)
  label(line1,base+151,18,'#fff2e4')
  label(line2,base+175,18,'#fff2e4')
  if(minimum)label(minimum,base+215,17,'#d7bdea')
  ctx.restore()
}
