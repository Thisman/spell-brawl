import {screenMode,noticeLabel,drawNotice} from './screen-notice.js'

const game=document.getElementById('game')
const notice=document.getElementById('size-notice')
let art,started=false
function loadImage(src){
  const image=new Image()
  image.src=src
  return image.decode().then(()=>image).catch(()=>null)
}
function update(){
  const mode=screenMode(innerWidth,innerHeight)
  game.hidden=mode!=='play'
  notice.hidden=!game.hidden
  if(!game.hidden){
    if(!started){
      started=true
      import('./main.js')
    }
    return
  }
  notice.setAttribute('aria-label',noticeLabel(mode))
  if(!art){
    art={}
    Promise.all([
      loadImage('./dusk.webp'), loadImage('./title.webp'),
      ...[400,700].map(w=>document.fonts.load(w+' 24px "Spell Brawl UI"').catch(()=>{}))
    ]).then(([sky,logo])=>{art={sky,logo}; if(game.hidden)update()})
  }
  const scale=Math.min(2,devicePixelRatio||1)
  notice.width=Math.round(innerWidth*scale)
  notice.height=Math.round(innerHeight*scale)
  const ctx=notice.getContext('2d')
  ctx.scale(scale,scale)
  drawNotice(ctx,innerWidth,innerHeight,mode,art)
}
addEventListener('resize',update)
update()
