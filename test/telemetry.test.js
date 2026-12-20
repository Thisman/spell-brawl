import test from 'node:test'
import assert from 'node:assert/strict'
import {Telemetry,startMetrica} from '../client/telemetry.js'
import {book} from '../client/common.js'
import {items} from '../client/catalog.js'
import {setLanguage} from '../client/locale.js'
const origin='https://spell-brawl.arcane-orbit-5779.chatgpt.site'
const cards=['dash','rush','blink','solar','boots','watch','fang']
const roster=[{id:'one',name:'SensitiveExample',team:0,bot:false,alive:true,kills:0},{id:'two',name:'HiddenExample',team:0,bot:false,alive:true,kills:0}]
const room=(phase,step=0)=>({host:'one',code:'S3CRT',phase,step,mode:'ffa',picks:cards.slice(0,step),
 players:roster,left:15,choices:step===0?['dash','blink','rush']:[]})
function fakeMetrica(t){
  const original=globalThis.location
  globalThis.location=new URL(origin+'/?room=S3CRT')
  const scripts=[],calls=[]
  globalThis.window={}
  globalThis.document={createElement:()=>({}),head:{appendChild:x=>scripts.push(x)}}
  t.after(()=>{delete globalThis.window;delete globalThis.document;globalThis.location=original})
  const goal=startMetrica()
  const init=window.ym.a[0]
  assert.equal(init[2].url,origin+'/')
  assert.equal(init[2].webvisor,false)
  assert.ok(scripts[0].src.endsWith('id=115218575'))
  window.ym=(id,cmd,g,p)=>calls.push({id,cmd,g,p})
  return {a:new Telemetry(goal),calls,init}
}
function rows(calls,key){
  const packets=calls.filter(c=>c.cmd==='params'&&c.g[key]).map(c=>c.g[key])
  const entries=packets.flatMap(p=>Object.entries(p))
  const result=Object.fromEntries(entries)
  assert.equal(entries.length,Object.keys(result).length,'Duplicate report for '+key)
  return result
}
test('Only Metrica receives sanitized visit parameters and the seven configured goals',t=>{
  const {a,calls,init}=fakeMetrica(t)
  const posts=[]
  t.mock.method(globalThis,'fetch',(...args)=>posts.push(args))
  a.room(room('lobby'),'one',false)
  a.room(room('lobby'),'one',false)
  a.room(room('draft'),'one',false)
  a.room(room('draft',1),'one',false)
  a.room(room('play',7),'one',false)
  a.sample({rtt:123,direct:1,directRtt:32,total:1,fps:56})
  const end={time:24,players:roster,winner:{id:'one',team:0},events:[
    {kind:'cast',owner:'one',spell:'dash'},{kind:'hit',spell:'dash',owner:'one',target:'two',push:true,applied:10}
  ]}
  a.frame(end);a.frame(end)
  a.room(room('results',7),'one',false)
  a.exit()
  assert.equal(rows(calls,'Соединение')['Сервер, мс'],123)
  assert.equal(rows(calls,'Соединение')['Напрямую, мс'],32)
  assert.equal(rows(calls,'Урон способностей')['Локтями!'],10)
  assert.equal(rows(calls,'Победы с картой, %')['Локтями!'],100)
  assert.equal(rows(calls,'Бой')['Отбрасываний'],1)
  a.room(room('draft'),'one',false)
  a.exit()
  assert.deepEqual(calls.filter(c=>c.cmd==='reachGoal').map(c=>c.g),
    ['sb_room','sb_pick','sb_round_start','sb_pvp','sb_round_end','sb_win','sb_exit'])
  assert.doesNotMatch(JSON.stringify({calls,init}),/S3CRT|SensitiveExample|HiddenExample/)
  assert.deepEqual(posts,[])
})
test('Card reports keep their historical labels when the UI switches to English',t=>{
  const reports=[]
  const a=new Telemetry((goal,data)=>reports.push(data))
  a.room(room('draft'),'one',false)
  setLanguage('en')
  t.after(()=>setLanguage('ru'))
  a.room(room('draft',1),'one',false)
  a.room(room('play',7),'one',false)
  a.frame({time:10,players:roster,winner:{id:'one'},events:[{owner:'one',kind:'cast',spell:'dash'}]})
  const group=key=>reports.find(data=>data?.[key])[key]
  assert.equal(group('Выбор карты')['Карта'],'Локтями!')
  assert.equal(group('Выбрано')['Локтями!'],1)
  assert.equal(group('Применения')['Локтями!'],1)
  assert.equal(group('Победы с картой, %')['Локтями!'],100)
})
test('Reload resumes one participation and only confirmed impacts enter reports',t=>{
  const cache=new Map(),reports=[],goals=[]
  globalThis.sessionStorage={setItem:(k,v)=>cache.set(k,v),getItem:k=>cache.get(k),removeItem:k=>cache.delete(k)}
  t.after(()=>delete globalThis.sessionStorage)
  const create=()=>new Telemetry((name,data)=>name?goals.push(name):reports.push(data))
  const a=create()
  a.room(room('play',7),'one',false)
  a.frame({time:2,players:roster,events:[{owner:'one',kind:'contact',spell:'dash',damage:10}]})
  a.checkpoint()
  const b=create()
  b.resume()
  b.room(room('play',7),'one',false)
  b.frame({time:5,players:roster,events:[{owner:'one',kind:'hit',spell:'dash',damage:10}],winner:{id:'two'}})
  b.exit()
  assert.equal(reports.find(r=>r['Бой'])['Бой']['Урон'],10)
  assert.equal(reports.find(r=>r['Победы с картой, %'])['Победы с картой, %']['Локтями!'],0)
  assert.equal(reports.filter(r=>r['Выбрано']).length,1)
  assert.equal(goals.filter(g=>g==='sb_round_start').length,1)
  assert.equal(cache.size,0)
})
test('Seven fast choices, repeated cards, and compact packets for the full draft and battle',t=>{
  t.mock.timers.enable({apis:['Date','setTimeout'],now:100})
  const {a,calls}=fakeMetrica(t)
  const offers=[['dash','fireball','recoil'],['rush','bomb','recoil'],['blink','repulse','chain'],
    ['solar','blizzard','tempest'],['boots','glove','heart'],['watch','anchor','plate'],['fang','potion','spark']]
  for(let i=0;i<7;i++)a.room({...room('draft',i),choices:offers[i]},'one',false)
  a.room(room('play',7),'one',false)
  assert.equal(calls.filter(c=>c.g==='sb_pick').length,1)
  assert.equal(rows(calls,'Выпало')[book.recoil.name],2)
  assert.equal(Object.values(rows(calls,'Выпало')).reduce((a,b)=>a+b),12)
  assert.equal(Object.values(rows(calls,'Выпало предметов')).reduce((a,b)=>a+b),9)
  assert.equal(Object.keys(rows(calls,'Выбрано')).length,4)
  assert.equal(Object.keys(rows(calls,'Выбрано предметов')).length,3)
  for(let i=0;i<6;i++)t.mock.timers.tick(1100)
  assert.deepEqual(calls.filter(c=>c.g==='sb_pick').map(c=>c.p['Выбор карты']['Шаг']),[1,2,3,4,5,6,7])
  a.frame({time:110,players:roster,winner:{id:'one'},events:['bolt',...cards.slice(0,4)].map(spell=>({kind:'cast',owner:'one',spell}))})
  assert.equal(Object.keys(rows(calls,'Применения')).length,5)
  assert.equal(Object.keys(rows(calls,'Победы с картой, %')).length,4)
  assert.equal(Object.keys(rows(calls,'Победы с предметом, %')).length,3)
  for(const entry of calls.filter(c=>c.cmd==='params')){
    assert.ok(encodeURIComponent(JSON.stringify(entry.g)).length<=1500)
    assert.ok(Object.keys(Object.values(entry.g)[0]).length)
  }
})
test('Metrica rankings isolate every passive item and keep losses in the win-rate denominator',()=>{
  for(const {id,name} of items){
    const calls=[]
    const a=new Telemetry((goal,g)=>{if(!goal)calls.push({cmd:'params',g})})
    a.room({...room('draft',4),choices:[id]},'one',false)
    a.room({...room('play',7),picks:[...cards.slice(0,4),id]},'one',false)
    a.frame({time:10,players:roster,winner:{id:'two'}})
    for(const key of ['Выпало','Выбрано','Победы с картой, %'])assert.ok(!(name in rows(calls,key)))
    assert.equal(rows(calls,'Выпало предметов')[name],1)
    assert.equal(rows(calls,'Выбрано предметов')[name],1)
    assert.equal(rows(calls,'Победы с предметом, %')[name],0)
    assert.equal(rows(calls,'Победы с картой, %')[book.solar.name],0)
  }
})
test('A partial draft and an early leave have no win rate or spurious connection samples',()=>{
  const params=[]
  const a=new Telemetry((name,data)=>params.push({name,data}))
  a.room(room('draft'),'one',false)
  a.exit()
  assert.equal(params.filter(c=>c.name==='sb_exit').length,1)
  assert.equal(params.filter(c=>c.data?.['Выпало']).length,1)
  assert.ok(!params.some(c=>c.data?.['Победы с картой, %']||c.data?.['Соединение']))
})
