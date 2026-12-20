import {format} from '../client/locale.js'
import ru from '../client/locales/network.ru.js'
import en from '../client/locales/network.en.js'

export const messages=url=>url.searchParams.get('lang')==='en'?en:ru

// Link crawlers read the initial HTML without running the client or joining a room.
export function shareMeta(url){
  const code=(url.searchParams.get('room')||'').trim().toUpperCase()
  const room=/^[A-Z2-9]{5}$/.test(code)?code:''
  const root=url.origin.replaceAll('&','&amp;').replaceAll('"','&quot;')+'/'
  const copy=messages(url)
  const params=new URLSearchParams()
  if(room)params.set('room',room)
  if(copy===en)params.set('lang','en')
  const page=root+(params.size?'?'+params.toString().replaceAll('&','&amp;'):'')
  const image=root+'spell-brawl-duel.jpg'
  const title=room?format(copy['share.invite'],{code:room}):copy['share.title']
  const description=room?format(copy['share.invitation'],{code:room}):copy['share.description']
  const alt=copy['share.alt']
  return `<meta name="description" content="${description}">
  <link rel="canonical" href="${page}">
  <meta property="og:type" content="website">
  <meta property="og:locale" content="${copy===en?'en_US':'ru_RU'}">
  <meta property="og:site_name" content="Spell Brawl">
  <meta property="og:title" content="${title}">
  <meta property="og:description" content="${description}">
  <meta property="og:url" content="${page}">
  <meta property="og:image" content="${image}">
  <meta property="og:image:type" content="image/jpeg">
  <meta property="og:image:width" content="1200">
  <meta property="og:image:height" content="630">
  <meta property="og:image:alt" content="${alt}">
  <link rel="image_src" href="${image}">
  <meta name="twitter:card" content="summary_large_image">
  <meta name="twitter:title" content="${title}">
  <meta name="twitter:description" content="${description}">
  <meta name="twitter:image" content="${image}">
  <meta name="twitter:image:alt" content="${alt}">`
}
