import test from 'node:test'
import assert from 'node:assert/strict'
import {readdir} from 'node:fs/promises'
import {getLanguage,setLanguage,language} from '../client/locale.js'
import {seconds,t} from '../client/i18n.js'
import {keys,playerName} from '../client/common.js'
import {slots} from '../client/outfit.js'
import {skins} from '../client/mage.js'
import {noticeLabel,startText} from '../client/screen-notice.js'
import {help,results,wardrobe} from '../client/views.js'

test('All locale files have matching keys, list lengths and interpolation variables',async()=>{
  const files=await readdir(new URL('../client/locales/',import.meta.url))
  const pairs=new Set(files.map(file=>file.replace(/\.(ru|en)\.js$/,'')))
  const keys=new Set()
  const variables=text=>String(text).match(/\{\w+\}/g)?.sort()??[]
  for(const name of pairs){
    const {default:ru}=await import('../client/locales/'+name+'.ru.js')
    const {default:en}=await import('../client/locales/'+name+'.en.js')
    assert.deepEqual(Object.keys(en).sort(),Object.keys(ru).sort(),name)
    for(const key in ru){
      assert.ok(!keys.has(key),'Duplicate translation key '+key)
      keys.add(key)
      assert.ok(ru[key]&&en[key],key)
      assert.doesNotMatch(String(en[key]),/[а-яё]/i,key)
      assert.deepEqual(variables(ru[key]),variables(en[key]),key)
      if(Array.isArray(ru[key]))assert.equal(en[key].length,ru[key].length,key)
      assert.deepEqual((name==='start'?startText:t)(key),ru[key],key)
    }
  }
})

test('A saved preference wins over an invite, and switching works with storage blocked',ctx=>{
  const localStorage={getItem:()=>null,setItem(){throw Error('blocked')}}
  globalThis.window={location:{search:'?lang=en'},localStorage}
  ctx.after(()=>{
    delete globalThis.window
    setLanguage('ru')
  })
  assert.equal(getLanguage(),'en')
  localStorage.getItem=()=> 'ru'
  assert.equal(getLanguage(),'ru')
  localStorage.getItem=()=>{throw Error('blocked')}
  assert.equal(getLanguage(),'en')
  setLanguage('en')
  setLanguage('invalid')
  assert.equal(language,'en')
  assert.equal(seconds(.82),'0.82 s')
  setLanguage('ru')
  assert.equal(seconds(.82),'0,82 с')
})

test('The same outfit, controls and screen notices update in both directions',ctx=>{
  ctx.after(()=>setLanguage('ru'))
  const hat=slots[0],palette=skins[0]
  const ru=wardrobe(0,1)
  assert.match(ru,/Корона/)
  setLanguage('en')
  assert.equal(hat.styles[1],'Crown')
  assert.equal(palette[4],'Amethyst')
  assert.equal(keys[0],'LMB')
  assert.match(wardrobe(0,1),/Crown/)
  assert.match(noticeLabel('rotate'),/Rotate your tablet/)
  assert.doesNotMatch(help(),/[а-яё]/i)
  setLanguage('ru')
  assert.equal(keys[0],'ЛКМ')
  assert.equal(palette[4],'Аметист')
  assert.equal(wardrobe(0,1),ru)
  assert.match(noticeLabel('rotate'),/Поверните планшет/)
})

test('Results translate bot and team names while preserving user names and input data',ctx=>{
  ctx.after(()=>setLanguage('ru'))
  const human={id:'a',name:'Гречка <&>',team:0,bot:true}
  const bot={id:'bot-1',name:'Гречка',team:0,bot:true}
  const state={players:[human,bot],time:42,winner:{id:bot.id,name:bot.name}}
  const render=()=>results({quick:true},state,human.id)
  const ru=render()
  setLanguage('en')
  assert.equal(playerName(human),human.name)
  assert.match(render(),/Last mage standing — Buckwheat/)
  assert.match(render(),/Гречка &lt;&amp;&gt;/)
  setLanguage('ru')
  assert.equal(render(),ru)
  state.winner={team:1,name:'Синие'}
  setLanguage('en')
  assert.match(render(),/The Blue team wins!/)
  assert.doesNotMatch(render(),/Синие/)
})
