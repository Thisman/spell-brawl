import test from 'node:test'
import assert from 'node:assert/strict'
import {Links} from '../client/links.js'
import {setTimeout as wait} from 'node:timers/promises'

const pcs = new Map()
let id=0
class DC {
  constructor(label){this.label=label;this.readyState='connecting';this.bufferedAmount=0}
  send(raw){
    assert.equal(this.readyState,'open')
    queueMicrotask(()=>this.remote?.onmessage?.({data:raw}))
  }
  open(){this.readyState='open';this.onopen?.()}
  close(){
    if(this.readyState==='closed')return
    this.readyState='closed'
    this.onclose?.()
    this.remote?.close()
  }
}
class Mock {
 constructor(config){
   this.id=++id
   this.state='new'
   this.remote=false
   this.ice=[]
   pcs.set(this.id,this)
   assert.ok(config.iceServers.length>=1)
 }
 createDataChannel(name,params){
   assert.deepEqual(params,{ordered:false,maxRetransmits:0})
   this.dc=new DC(name)
   return this.dc
 }
 desc(type){return {type,sdp:'v=0\r\n'+this.id}}
 async createOffer(){return this.desc('offer')}
 async createAnswer(){return this.desc('answer')}
 async setLocalDescription(){
    this.onicecandidate({candidate:{candidate:'candidate:'+this.id+' local'}})
    this.onicecandidate({candidate:{candidate:'candidate:'+this.id+' remote'}})
    this.onicecandidate({candidate:null})
 }
 async setRemoteDescription(desc){
    this.remote=pcs.get(+desc.sdp.slice(5))
    assert.ok(this.remote)
    if(desc.type==='answer'){
      const dc=this.remote.dc=new DC(this.dc.label)
      this.remote.ondatachannel({channel:dc})
      this.dc.remote=dc;dc.remote=this.dc
    }
 }
 async addIceCandidate(row){
   assert.ok(this.remote)
   assert.equal(row.sdpMLineIndex,0)
   this.ice.push(row)
   this.connect()
 }
 connect(){
   if(this.ice.length&&this.remote.ice.length&&this.dc?.readyState==='connecting'){
     this.dc.open()
     this.remote.dc.open()
   }
 }
 close(){
   this.dc?.close()
   pcs.delete(this.id)
 }
}

function harness(t,n){
  globalThis.RTCPeerConnection=Mock
  const mesh={},signals=[],frames=[],users=Array.from({length:n},(_,i)=>'p'+i)
  const add=from=>{
    mesh[from]=new Links(from,(to,data)=>{
      assert.ok(JSON.stringify(data).length<=12000)
      signals.push({from,to,data})
      mesh[to]?.receive(from,data)
    },(source,frame)=>frames.push({from:source,to:from,frame}))
  }
  users.forEach(add)
  const sync=()=>users.forEach(id=>mesh[id].sync(users))
  const tick=()=>users.forEach(id=>{
    for(const peer of mesh[id].peers.values())peer.tick(performance.now()+2300)
  })
  t.after(()=>{
    for(const l of Object.values(mesh))l.close()
    delete globalThis.RTCPeerConnection
    assert.equal(pcs.size,0)
  })
  sync()
  return {mesh,users,add,sync,tick,signals,frames}
}
test('10 players only 45 links, bounded traffic, peer removal and close',async t=>{
  const {mesh,users,signals,frames,sync}=harness(t,10)
  await wait(260)
  assert.equal(pcs.size,90)
  assert.equal(signals.length,90)
  assert.ok(signals.every(s=>s.data.c.length===2))
  for(const id of users){
    assert.equal(mesh[id].stats().count,9)
    assert.ok(mesh[id].stats().rtt>=1)
    mesh[id].broadcast({from:id})
  }
  await wait(2)
  assert.equal(frames.length,90)
  assert.ok(frames.every(({from,to,frame})=>from===frame.from&&from!==to))
  for(const s of signals.slice())mesh[s.to].receive(s.from,s.data)
  mesh.p1.receive('fake',{t:'offer',g:'zz',s:'v=0\r\n123'})
  await wait(80)
  assert.equal(signals.length,90)
  mesh.p1.broadcast({raw:'a'.repeat(15000)})
  mesh.p1.peers.get('p2').dc.bufferedAmount=64000
  mesh.p1.broadcast({n:1})
  await wait(2)
  assert.equal(frames.length,98)
  mesh[users.pop()].close()
  sync()
  assert.equal(mesh.p1.stats().count,8)
})
test('offerer and answerer may reload without leaving the room, failed ICE retries',async t=>{
  const {mesh,sync,tick,frames,add}=harness(t,2)
  await wait(225)
  assert.equal(mesh.p0.stats().count,1)
  for(const id of ['p1','p0']){
    mesh[id].close()
    add(id)
    sync()
    tick()
    await wait(240)
    assert.equal(mesh.p1.stats().count,1)
    mesh.p0.broadcast({jump:true})
    await wait(2)
    assert.equal(frames.at(-1)?.to,'p1')
  }
  const pc=mesh.p0.peers.get('p1').pc
  pc.iceConnectionState='failed'
  pc.oniceconnectionstatechange()
  assert.equal(mesh.p0.stats().count,0)
  tick()
  await wait(220)
  assert.equal(mesh.p0.stats().count,1)
})
test('ICE unavailable falls back quietly',()=>{
 const l=new Links('a',()=>assert.fail(),()=>assert.fail())
 l.sync(['a','b'])
 assert.deepEqual(l.stats(),{count:0,rtt:0})
 l.broadcast({x:1})
 l.receive('b',null)
 l.close()
})
test('ICE arriving before offer and before answer stays in its generation',async t=>{
  globalThis.RTCPeerConnection=Mock
  let a,b
  const forward=(get,from)=>async(_to,{t,g,s,c})=>{
    if(c)await get().receive(from,{t:'ice',g,c})
    await get().receive(from,{t,g,s})
  }
  a=new Links('a',forward(()=>b,'a'),()=>{})
  b=new Links('b',forward(()=>a,'b'),()=>{})
  t.after(()=>{a.close();b.close();delete globalThis.RTCPeerConnection})
  a.sync(['a','b'])
  b.sync(['a','b'])
  b.receive('a',{t:'ice',g:'other',c:[{candidate:'candidate:unrelated'}]})
  await wait(250)
  assert.equal(a.stats().count,1)
  assert.equal(b.stats().count,1)
  assert.equal(b.peers.get('a').pc.ice.length,2)
  assert.equal(a.peers.get('b').pc.ice.length,2)
})
test('browser with RTC disabled by policy respects retry limits',t=>{
  let attempts=0
  globalThis.RTCPeerConnection=class {
    constructor(){attempts++;throw new Error('disabled')}
  }
  const link=new Links('a',()=>assert.fail(),()=>assert.fail())
  t.after(()=>{link.close();delete globalThis.RTCPeerConnection})
  link.sync(['a','b'])
  for(let n=0;n<12;n++)link.peers.get('b').tick(performance.now()+100)
  assert.equal(attempts,1)
  assert.equal(link.stats().count,0)
})
