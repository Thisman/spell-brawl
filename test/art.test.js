import test from 'node:test'
import assert from 'node:assert/strict'
import {book} from '../client/common.js'
import {items} from '../client/catalog.js'
import {drawSpell} from '../client/spell-art.js'
import {drawItem} from '../client/item-art.js'
import {draft,library,lobby,settings} from '../client/views.js'
import {Battle} from '../client/battle.js'

test('Every skill, ultimate and item has its own bounded pixel painting',()=>{
  const signatures=new Set()
  for(const card of Object.values(book)){
    const pixels=new Array(48*48).fill('')
    const canvas={
      fillRect(x,y,w,h){
        assert.match(this.fillStyle,/^#[0-9a-f]{6}$/i)
        assert.ok(x>=0&&y>=0&&x+w<=48&&y+h<=48,card.id)
        for(let i=y;i<y+h;i++)pixels.fill(this.fillStyle,i*48+x,i*48+x+w)
      }
    }
    const draw=items.includes(card)?drawItem:drawSpell
    draw(canvas,card.id)
    assert.ok(pixels.filter(Boolean).length>120,card.id)
    assert.ok(pixels.includes(''))
    assert.ok(new Set(pixels).size>=6)
    const key=pixels.join(',')
    assert.ok(!signatures.has(key),card.id)
    signatures.add(key)
  }
  assert.equal(signatures.size,59)
})

test('All draft steps, book and 8 combat tiles use the same illustrations',t=>{
  const bar={},bag={}
  let images=0
  global.document={
    querySelector:sel=>({'#bar':bar,'#bag':bag})[sel],
    querySelectorAll:()=>[],
    createElement:()=>({
      getContext:()=>({fillRect(){},createLinearGradient:()=>({addColorStop(){}})}),
      toDataURL:()=>`data:image/png;base64,${++images}`
    })
  }
  t.after(()=>delete global.document)
  const picks=['chain','scatter','vortex','meteor','plate','glass','boots']
  const choice=['chain','vortex','scatter']
  const count=html=>(html.match(/class="pixel-icon"/g)||[]).length
  for(let i=0;i<7;i++){
    const choices=i<3?choice:i===3?['meteor','blackhole','tempest']:['plate','glass','boots']
    const screen=draft({picks:picks.slice(0,i),choices,step:i})
    assert.equal(count(screen),3+i)
    assert.equal((screen.match(/class="art"/g)||[]).length,3)
  }
  assert.equal(count(library(0))+count(library(1))+count(library(2)),59)
  assert.equal(images,59)
  Battle.prototype.setupHud.call({},{picks,id:'p'})
  assert.equal(count(bar.innerHTML),5)
  assert.equal(count(bag.innerHTML),3)
  assert.equal(images,59)
  assert.equal((bag.innerHTML.match(/tile passive/g)||[]).length,3)
  assert.equal((bar.innerHTML.match(/tile skill/g)||[]).length,5)
  assert.doesNotMatch(bar.innerHTML,/<small>/)
  assert.equal((bar.innerHTML.match(/<kbd>/g)||[]).length,5)
  assert.equal((bar.innerHTML.match(/<strong><\/strong>/g)||[]).length,5)
  for(const id of ['bolt',...picks.slice(0,4)]){
    assert.ok(bar.innerHTML.includes('aria-label="'+book[id].name+' ('))
  }
  for(const card of items){
    Battle.prototype.setupHud.call({},{id:'p',picks:[...picks.slice(0,4),card.id]})
    assert.ok(bag.innerHTML.includes('aria-label="'+card.name+'"'))
    assert.ok(bag.innerHTML.includes('title="'+card.desc+'"'))
    assert.equal(bag.innerHTML.replace(/<[^>]+>/g,''),'')
  }
  const panel=settings('teams')
  const room=lobby({host:'p',code:'AAAAA',players:[],map:'isles'},'p')
  for(const screen of [panel,room]){
    assert.doesNotMatch(screen,/data-a="(local-)?map"|Острова|Руины|Карта и режим/)
    assert.match(screen,/Каждый за себя/)
    assert.match(screen,/5 на 5/)
  }
  assert.match(panel,/data-id="teams" aria-pressed="true"/)
  assert.equal(images,59)
})
