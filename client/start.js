import {screenMode,noticeLabel,drawNotice} from './screen-notice.js'

const game=document.getElementById('game')
const notice=document.getElementById('size-notice')
const loader=document.getElementById('loading')
const track=loader.querySelector('.load-track')
const label=document.getElementById('load-status')
const percent=document.getElementById('load-percent')
let phase='waiting'
const art={}

function progress(value,message){
  if(phase!=='loading')return
  track.setAttribute('aria-valuenow',value)
  track.firstElementChild.style.width=value+'%'
  percent.textContent=value+'%'
  if(label.textContent!==message)label.textContent=message
}

// Use the same decoded images for the small-screen notice and the game.
async function image(src){
  const img=new Image()
  img.src=src
  await img.decode()
  return img
}
const artwork=Promise.all([
  image('./dusk.webp').then(sky=>{art.sky=sky}),
  document.querySelector('.logo').decode().then(()=>{art.logo=document.querySelector('.logo')}),
  ...[400,700].map(w=>document.fonts.load(w+' 24px "Spell Brawl UI"'))
])
artwork.then(refreshNotice,refreshNotice)

async function launch(){
  phase='loading'
  try{
    const assets=Promise.all([artwork,image('./button-sheen.svg')])
    const gameModule=import('./main.js').then(async app=>{
      await app.prepareGame(progress)
      return app
    })
    const [app]=await Promise.all([gameModule,assets])
    progress(95,'Открываем меню…')
    await app.firstFrame()
    progress(100,'Готово!')
    // Keep the new frame covered until the browser has had a chance to paint it.
    await new Promise(requestAnimationFrame)
    phase='ready'
    game.inert=false
    loader.remove()
  }catch(error){
    console.error('Game startup failed',error)
    phase='failed'
    loader.classList.add('failed')
    label.textContent='Не удалось загрузить игру'
  }
}

function refreshNotice(){
  const mode=screenMode(innerWidth,innerHeight)
  if(mode==='play')return
  notice.setAttribute('aria-label',noticeLabel(mode))
  const scale=Math.min(2,devicePixelRatio||1)
  notice.width=Math.round(innerWidth*scale)
  notice.height=Math.round(innerHeight*scale)
  const ctx=notice.getContext('2d')
  ctx.scale(scale,scale)
  drawNotice(ctx,innerWidth,innerHeight,mode,art)
}
function update(){
  const playable=screenMode(innerWidth,innerHeight)==='play'
  game.hidden=!playable
  notice.hidden=playable
  loader.hidden=!playable
  if(!playable)refreshNotice()
  else if(phase==='waiting')launch()
}
addEventListener('resize',update)
update()
