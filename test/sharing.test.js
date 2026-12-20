import test from 'node:test'
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
import {shareMeta} from '../worker/share.js'

const origin='https://game.example/'
const tags=path=>shareMeta(new URL(path,origin))
const field=(html,key)=>html.match(new RegExp(`(?:property|name)="${key}" content="([^"]+)"`))?.[1]

test('The game card is in the first HTML head and references a public JPEG',async()=>{
  const html=await readFile(new URL('../client/index.html',import.meta.url),'utf8')
  const head=html.split('<link rel="stylesheet"')[0].replace('<!-- share-meta -->',tags('/'))
  assert.equal(field(head,'og:url'),origin)
  assert.equal(field(head,'og:title'),'Spell Brawl · Арена магов')
  assert.match(field(head,'og:description'),/5 на 5/)
  assert.equal(field(head,'og:image:type'),'image/jpeg')
  assert.equal(field(head,'og:image:width'),'1200')
  assert.equal(field(head,'og:image:height'),'630')
  const image=field(head,'og:image')
  assert.equal(image,origin+'spell-brawl-duel.jpg')
  assert.equal(field(head,'twitter:image'),image)
  const data=await readFile(new URL('../client/spell-brawl-duel.jpg',import.meta.url))
  assert.equal(data.readUInt16BE(0),0xffd8)
  assert.equal(data.readUInt16BE(data.length-2),0xffd9)
})

test('An invite keeps its room in the card and discards unrelated parameters',()=>{
  const card=tags('/?room=%20m2xp9%20&tracking=discard')
  assert.equal(field(card,'og:url'),origin+'?room=M2XP9')
  assert.ok(card.includes('rel="canonical" href="'+origin+'?room=M2XP9"'))
  assert.match(field(card,'og:title'),/M2XP9/)
  assert.match(field(card,'og:description'),/Войти в M2XP9/)
  assert.equal(field(card,'og:image'),field(tags('/'),'og:image'))
  assert.doesNotMatch(card,/tracking|discard/)
})

test('English cards keep the language and point to a matching room invite',()=>{
  const card=tags('/?lang=en&room=m2xp9&tracking=discard')
  assert.equal(field(card,'og:locale'),'en_US')
  assert.equal(field(card,'og:url'),origin+'?room=M2XP9&amp;lang=en')
  assert.match(field(card,'og:description'),/Join M2XP9/)
  assert.doesNotMatch(card,/tracking|discard|[а-яё]/iu)
  assert.equal(field(tags('/?lang=en'),'og:title'),'Spell Brawl · Mage Arena')
  assert.equal(tags('/?lang=unknown'),tags('/'))
})

test('Invalid room codes cannot add text or tags to the game card',()=>{
  for(const code of ['','BAD','A01BC','ABCDEF','"><b>oops</b>','AB&CD']){
    assert.equal(tags('/?room='+encodeURIComponent(code)),tags('/'))
  }
})
