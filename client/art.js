import {drawItem} from './item-art.js'
import {drawSpell} from './spell-art.js'
import {items} from './catalog.js'

const passive = new Set(items.map(item=>item.id))
const cache = new Map()
// The small originals are generated once per card. A single bitmap serves
// draft, spellbook, pause and both parts of the combat HUD, with no fetches.
function sprite(id,w,h,paint) {
  if(!cache.has(id)){
    const c=document.createElement('canvas')
    c.width=w;c.height=h
    const g=c.getContext('2d')
    g.imageSmoothingEnabled=false
    paint(g,id)
    cache.set(id,c.toDataURL())
  }
  return cache.get(id)
}
export function illustration(card){
  const id=card.id
  const src=sprite(id,48,48,passive.has(id)?drawItem:drawSpell)
  return `<img class="pixel-icon" alt="" draggable="false" src="${src}">`
}

export function landscape(id){
  return `<img alt="" class="landscape" draggable="false" src="${sprite('map-'+id,108,58,g=>miniature(g,id))}">`
}

// Map selection thumbnails are independent of the live WebGL context.
function miniature(g,id) {
  const box=(c,x,y,w=1,h=1)=>{g.fillStyle=c;g.fillRect(Math.floor(x),Math.floor(y),w,h)}
  const ruins=id==='ruins',sea=id==='isles'
  const palette=ruins?['#7596a9','#ffd8a1','#b0abab','#7a7f88','#52596a']:
    sea?['#6b8dbc','#ffead3','#a09fc6','#8884b7','#574e8d']:
    ['#9c659b','#ffb984','#ae7396','#975182','#733f6d']
  const grad=g.createLinearGradient(0,0,0,39)
  grad.addColorStop(0,palette[0]);grad.addColorStop(1,palette[1])
  box(grad,0,0,108,58)
  for(const [x,y] of [[6,13],[25,8],[66,14],[92,7]]){
    box('#ffead9aa',x,y,16,1);box('#ffead988',x+3,y-1,10,1);box('#ffead999',x+7,y-2,4,1)
  }
  for(let i=0;i<3;i++) for(let x=0;x<108;x++){
    const y=25+5*i+5*Math.sin(x*.107+i)+3*Math.cos(.32*x)+1.4*Math.cos(x*.6+i)
    box(palette[2+i],x,y,1,39)
  }
  const pine=(x,y,n)=>{
    box('#493b59',x-1,y-n,2,n+1)
    for(let i=0;i<n;i++){
      const r=Math.floor(i*.25)
      box('#315368',x-r,y-n+i,2*r+1,1)
      box('#538272',x-r,y-n+i,r+1,1)
    }
  }
  const island=(x,y,s)=>{
    for(let i=-s;i<=s;i++){
      const v=Math.sqrt(1-i*i/s/s)*s
      box(['#554968','#695b77','#73647f'][Math.abs(Math.floor(i/3)%3)],x+i,y,1,1+Math.floor(v*.65))
      box('#99af68',x+i,y-v*.18,1,2+Math.floor(.36*v))
      box('#5a9265',x+i,y+v*.18,1,2+Math.floor(1.5*Math.cos(i)))
      if(i%4===0)box('#fcc974',x+i,y+v*.18)
    }
  }
  if(sea){
    for(let i=0;i<108;i++)box('#b0c7de',i,34+3*Math.sin(i/9),1,30)
    for(let i=0;i<108;i++)box('#dae2e5',i,43+3*Math.cos(i/8),1,20)
    box('#704657',12,34,84,3)
    for(let i=15;i<95;i+=3)box('#f6c889',i,34,2,2)
    for(const [x,s] of [[7,12],[99,11],[54,23]]){
      island(x,34,s)
      pine(x-3,33,s*.9)
      pine(x+2,33,s*.6)
    }
    box('#fff2d6',51,35,7,1);box('#fff2d6',54,33,1,4)
  }else if(ruins){
    box('#647b64',0,37,108,23);box('#799568',0,37,108,4)
    for(const [x,n] of [[6,22],[82,14],[90,21],[14,12]])pine(x,38,n)
    for(let x=26;x<=66;x+=2){
      const a=Math.sqrt(Math.max(0,20**2-(x-46)**2))
      const inner=Math.sqrt(Math.max(0,11**2-(x-46)**2))
      const y=26-a
      const end=inner?26-inner:42
      box('#545464',x,y,2,Math.ceil(end-y)+1)
      for(let j=0;j<end-y;j++)box(['#a69b8c','#dbbfa2','#baa89b'][(Math.floor((y+j)/4)+x)%3],x,y+j,2,1)
      box('#89934c',x,y-1,2,2+(x*7%5))
    }
    box('#316873',62,11,9,21);box('#ffd179',63,19,7,1);box('#ffd179',66,16,1,7)
    for(let y=42;y<58;y+=3)box('#bbb29e',35-(y-42),y,22+2*(y-42),2)
  }else{
    box('#ba4c42',0,35,108,24)
    for(let i=0;i<66;i++)box(i%3?'#ff8b38':'#ffce70',i*61%108,35+i*11%24,6,1)
    island(16,30,12);pine(12,30,14);pine(20,30,9)
    island(87,28,12)
    for(let i=-5;i<=5;i++){
      const y=Math.abs(i)*2
      box(i<0?'#dca0ff':'#8e58e1',86+i,6+y,1,21-y)
      if(i<0)box('#ffe4fe',86+i,6+y,1,3)
    }
    island(54,48,46)
    for(let x=-28;x<=28;x++){
      const y=4*Math.sqrt(1-x*x/784)
      box('#40827e',54+x,48-y,1,1+Math.floor(2*y))
      for(const sign of [-1,1])box('#ffdf97',54+x,48+y*sign,1,1)
    }
    box('#ffdf97',39,48,31,1);box('#ffdf97',53,44,3,9)
  }
}
