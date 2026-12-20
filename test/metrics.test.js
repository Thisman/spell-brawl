import test from 'node:test'
import assert from 'node:assert/strict'
import {Metrics} from '../client/metrics.js'
import {Match} from '../client/match.js'

const me='private-key'
const other='peer-key'
const players=[me,other,'bot-key'].map((id,i)=>({
  id,name:'Private Name',bot:i===2,team:i===1?2:1,alive:true,kills:0
}))
const picks=['ray','dash','heal','meteor','watch','feather','boots']
const room=(overrides={})=>({mode:'ffa',phase:'play',players,picks,code:'ABCDE',...overrides})
const snapshot=(time,events=[],mine={},winner=null)=>({time,events,winner,
  players:[{...players[0],...mine},...players.slice(1)]})

test('Draft counts offered cards by step only, including repeated options and passive items',t=>{
  let now=1000
  t.mock.method(Date,'now',()=>now)
  const m=new Metrics()
  m.room(room({phase:'lobby'}),me,false)
  assert.equal(m.report(),null)
  const offers=picks.map((id,i)=>[id,...(i===3?['swarm','quake']:i<3?['blink','hook']:['glass','plate'])])
  for(let i=0;i<7;i++){
    const r=room({phase:'draft',picks:picks.slice(0,i),choices:offers[i],step:i,left:20})
    m.room(r,me,false)
    now+=1000
    m.room({...r,left:19},me,false)
    now+=i===6?20000:600
  }
  m.room(room({phase:'countdown'}),me,false)
  m.room(room(),me,false)
  const report=m.report()
  assert.deepEqual(report.offers,offers)
  assert.deepEqual(report.picks,picks)
  assert.deepEqual(report.draft,[1.6,1.6,1.6,1.6,1.6,1.6,20])
  assert.equal(report.humans,2)
  assert.equal(report.bots,1)
  assert.doesNotMatch(JSON.stringify([report,m.save()]),/Private Name|ABCDE|private-key|peer-key|bot-key/)
})

test('Confirmed events count once across an out-of-order frame and a reload',()=>{
  const a=new Metrics()
  a.room(room(),me,false)
  const action={owner:me,spell:'ray',seq:7}
  const first=snapshot(1,[
    {...action,kind:'cast'}, {...action,kind:'beam'}, {...action,kind:'jump'},
    {...action,kind:'hit',target:other,damage:14,push:true},
    {...action,kind:'hit',target:players[2].id,damage:14,applied:3.5,push:true},
    {...action,kind:'death',target:players[2].id},
    {kind:'hit',owner:other,target:me,spell:'solar',damage:36},
    {kind:'cast',owner:other,spell:'solar'},
    {kind:'hit',owner:null,target:me,damage:3},
    {kind:'heal',owner:me,amount:3,applied:2.5}
  ],{kills:1,outside:true})
  a.frame(first)
  a.frame(first)
  a.network({rtt:100,directRtt:30,direct:1,total:1,fps:60})
  const b=new Metrics()
  assert.equal(b.restore(JSON.parse(JSON.stringify(a.save()))),true)
  b.room(room(),me,false)
  b.frame(first)
  b.frame(snapshot(.5,first.events))
  b.frame(snapshot(1.5,[],{kills:1}))
  b.network({rtt:200,directRtt:0,direct:0,total:1,fps:30})
  b.frame(snapshot(2,[],{alive:false,kills:1}))
  b.frame(snapshot(4,[],{alive:false,kills:1},{id:other,team:0}))
  b.frame(snapshot(5,first.events))
  const report=b.report()
  assert.deepEqual(report.skills,{ray:{casts:1,hits:2,damage:17.5,pushes:2,kills:1}})
  assert.deepEqual(report.net,{ping:150,p95:200,jitter:100,directPing:30,
    directP95:30,fps:45,samples:2,directSamples:1,directPct:50})
  assert.deepEqual([report.damage,report.taken,report.lava,report.healing,report.pushes,report.jumps],
    [17.5,39,3,2.5,2,1])
  assert.deepEqual([report.outcome,report.duration,report.survival,report.outside,report.place,report.kills,report.deaths],
    ['loss',4,2,.5,3,1,1])
  assert.equal(b.save(),null)
  b.room(room({phase:'lobby'}),me,false)
  assert.equal(b.report(),null)
})

test('A fallen ally can still win the team round. Solo FPS does not pollute ping',()=>{
  const m=new Metrics()
  m.room(room({mode:'teams',quick:true}),me,true)
  m.network({rtt:120,directRtt:30,direct:2,total:2,fps:55})
  m.frame(snapshot(3,[],{alive:false}))
  m.frame(snapshot(15,[],{alive:false},{team:1,id:null}))
  const report=m.report()
  assert.equal(report.outcome,'win')
  assert.equal(report.place,1)
  assert.equal(report.survival,3)
  assert.equal(report.net.samples,0)
  assert.equal(report.net.directSamples,0)
  assert.equal(report.net.fps,55)
  assert.equal(m.save(),null)
})

test('Confirmed Match actions are distinct from overlapping cosmetic spell effects',()=>{
  const m=new Metrics()
  m.room(room({players:players.slice(0,2)}),me,false)
  const battle=new Match(players.slice(0,2).map(p=>({...p,picks})))
  battle.players[1].z=13
  battle.input(me,{ax:0,az:-1,cast:1,seq:1})
  battle.step(1/30)
  m.frame(battle.snapshot())
  battle.input(me,{ax:0,az:-1,cast:0,seq:2})
  for(let i=0;i<15;i++)battle.step(1/30)
  m.frame(battle.snapshot())
  const report=m.report()
  assert.equal(report.skills.ray.casts,1)
  assert.equal(report.skills.bolt.casts,1)
  assert.equal(report.damage,20)
  assert.equal(report.pushes,2)
  assert.equal(report.outcome,'left')
})

test('Local basic shots count without sequence IDs, including shield and lethal overkill',()=>{
  const m=new Metrics()
  const roster=players.slice(0,2).map(p=>({...p,picks}))
  m.room(room({players:roster}),me,true)
  const battle=new Match(roster)
  Object.assign(battle.players[1],{z:13,hp:3,shield:2,buffs:{shield:1}})
  battle.input(me,{ax:0,az:-1,cast:0})
  for(let i=0;i<15;i++)battle.step(1/30)
  m.frame(battle.snapshot())
  const report=m.report()
  assert.equal(report.outcome,'win')
  assert.equal(report.damage,3)
  assert.equal(report.place,1)
  assert.deepEqual(report.skills.bolt,{casts:1,hits:1,damage:3,pushes:1,kills:1})
})

test('A winner produces one completion before or after the results announcement',()=>{
  for(const first of ['room','frame']){
    const m=new Metrics()
    m.room(room(),me,false)
    const results=room({phase:'results',players:players.slice(0,1)})
    const final=snapshot(10,[{kind:'jump',owner:me}],{healed:9.25},{id:me,team:0})
    assert.equal(m.frame(snapshot(5)),false)
    if(first==='room')m.room(results,me,false)
    assert.equal(m.frame(final),true)
    const report=m.report()
    m.room(results,me,false)
    assert.equal(m.frame(final),false)
    m.room(results,me,false)
    assert.equal(m.frame({...final,time:11}),false)
    assert.deepEqual(m.report(),report)
    assert.equal(report.healing,9.3)
    assert.equal(report.jumps,1)
    assert.equal(report.humans,2)
    assert.equal(report.bots,1)
    assert.equal(report.outcome,'win')
    assert.equal(m.save(),null)
  }
})
