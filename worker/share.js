// Link crawlers read the initial HTML without running the client or joining a room.
export function shareMeta(url){
  const code=(url.searchParams.get('room')||'').trim().toUpperCase()
  const room=/^[A-Z2-9]{5}$/.test(code)?code:''
  const root=url.origin.replaceAll('&','&amp;').replaceAll('"','&quot;')+'/'
  const page=room?root+'?room='+room:root
  const image=root+'spell-brawl-duel.jpg'
  const title=room?'Spell Brawl · Приглашение в комнату '+room:'Spell Brawl · Арена магов'
  const description=room
    ?`Тебя зовут на арену! Открой ссылку на компьютере или планшете и нажми «Войти в ${room}».`
    :'Выбирай заклинания и сталкивай друзей в лаву. До 10 игроков в браузере. Каждый за себя или 5 на 5.'
  const alt='Два мага скрестили заклинания на парящих островах под логотипом Spell Brawl'
  return `<meta name="description" content="${description}">
  <link rel="canonical" href="${page}">
  <meta property="og:type" content="website">
  <meta property="og:locale" content="ru_RU">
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
