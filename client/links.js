// Short-lived peer links. Only signaling uses the room API. The game continues
// on the normal server path if a browser, network or NAT prevents direct play.
const rtc={
  iceServers:[{urls:'stun:stun.cloudflare.com:3478'},{urls:'stun:stun.l.google.com:19302'}],
  bundlePolicy:'max-bundle'
}
const label='spell-brawl'
const limit=12000
const utf8=new TextEncoder()
const bytes=s=>s.length>limit?Infinity:utf8.encode(s).length
const now=()=>performance.now()
const nonce=()=>Array.from(crypto.getRandomValues(new Uint32Array(3)),n=>n.toString(36)).join('-')
const pause=n=>Math.min(45000,900*2**Math.min(6,n))

class Peer {
  constructor(mesh,id){
    this.mesh=mesh
    this.id=id
    this.initiator=mesh.id<id
    this.buffer=new Map()
    this.seen=new Set()
    this.failures=0
    this.retry=now()+1600
    this.disposed=false
    this.pingNo=0
    if(this.initiator)this.start(nonce())
  }

  signal(data){
    if(this.disposed||bytes(JSON.stringify(data))>limit)return
    try{Promise.resolve(this.mesh.signal(this.id,data)).catch(()=>{})}catch{}
  }
  // Batch trickled ICE with the description whenever possible. Do not wait
  // for slow/unreachable STUN servers before trying local network candidates.
  flushSoon(pc){
    if(this.timer||this.pc!==pc)return
    this.timer=setTimeout(()=>{
      this.timer=null
      if(this.pc!==pc||!this.localReady)return
      let message=this.description||{t:'ice',g:this.g}
      this.description=null
      for(const row of this.local){
        const c=[...(message.c||[]),row]
        if(bytes(JSON.stringify({...message,c}))>limit){
          this.signal(message)
          message={t:'ice',g:this.g,c:[row]}
        }else message.c=c
      }
      this.local=[]
      if(message.s||message.c)this.signal(message)
    },60)
  }
  candidates(g,rows){
    if(!Array.isArray(rows)||(!this.initiator&&this.seen.has(g)&&this.g!==g))return
    if(!this.buffer.has(g)){
      if(this.buffer.size>3)this.buffer.delete(this.buffer.keys().next().value)
      this.buffer.set(g,[])
    }
    const queue=this.buffer.get(g)
    for(const c of rows.slice(0,32)){
      if(queue.length>=32)break
      if(typeof c?.candidate!=='string'||!c.candidate.startsWith('candidate:')||c.candidate.length>1600)continue
      queue.push({candidate:c.candidate,sdpMLineIndex:0})
    }
    if(this.g===g)this.drain()
  }
  drain(){
    if(!this.remoteReady||!this.pc)return
    const queue=this.buffer.get(this.g)||[]
    for(const row of queue.splice(0)){
      try{this.pc.addIceCandidate(row).catch(()=>{})}catch{}
    }
  }
  async start(g,offer){
    this.stop()
    this.g=g
    this.seen.add(g)
    if(this.seen.size>32)this.seen.delete(this.seen.values().next().value)
    this.started=now()
    this.local=[]
    let pc=null
    try{
      pc=this.pc=new RTCPeerConnection(rtc)
      pc.onicecandidate=({candidate:c})=>{
        if(this.pc!==pc||!c?.candidate||this.local.length>=32||c.candidate.length>1600)return
        this.local.push({candidate:c.candidate})
        this.flushSoon(pc)
      }
      const check=()=>{
        if(this.pc===pc&&[pc.connectionState,pc.iceConnectionState].some(s=>s==='failed'||s==='closed'))this.retryLater()
      }
      pc.onconnectionstatechange=check
      pc.oniceconnectionstatechange=check
      if(this.initiator){
        this.attach(pc,pc.createDataChannel(label,{ordered:false,maxRetransmits:0}))
      }else{
        pc.ondatachannel=e=>this.attach(pc,e.channel)
        await pc.setRemoteDescription({type:'offer',sdp:offer})
        if(this.pc!==pc)return
        this.remoteReady=true
        this.drain()
      }
      const desc=await (this.initiator?pc.createOffer():pc.createAnswer())
      if(this.pc!==pc)return
      await pc.setLocalDescription(desc)
      if(this.pc!==pc)return
      this.description={t:desc.type,g,s:desc.sdp}
      this.localReady=true
      this.flushSoon(pc)
    }catch{if(this.pc===pc)this.retryLater()}
  }
  async receive(data){
    const {t,g,s,c}=data
    if(typeof g!=='string'||!g||g.length>64||this.disposed)return
    if(t==='hello'){
      // A freshly reloaded responder can ask the initiator to reoffer even
      // when the old connection has not yet been declared dead by ICE.
      const elapsed=now()
      const stale=!this.pc?elapsed>=this.retry:(this.ready?elapsed-this.lastRx>1200:elapsed-this.started>1350)
      if(this.initiator&&this.hello!==g&&stale){
        this.hello=g
        this.start(nonce())
      }
      return
    }
    if(this.initiator&&this.g!==g)return
    if(t==='ice'){this.candidates(g,c);return}
    if(typeof s!=='string'||!s.startsWith('v=0'))return
    if(t==='offer'&&!this.initiator&&!this.seen.has(g)){
      this.candidates(g,c)
      this.start(g,s)
    }
    if(t==='answer'&&this.initiator&&this.pc&&!this.answering){
      this.answering=true
      const pc=this.pc
      this.candidates(g,c)
      try{
        await pc.setRemoteDescription({type:'answer',sdp:s})
        if(this.pc!==pc)return
        this.remoteReady=true
        this.drain()
      }catch{if(this.pc===pc)this.retryLater()}
    }
  }

  attach(pc,dc){
    if(this.pc!==pc||this.dc||dc.label!==label){dc.close();return}
    this.dc=dc
    dc.onopen=()=>{
      if(this.dc!==dc||this.ready)return
      this.ready=true
      this.failures=0
      this.lastRx=now()
      this.ping(this.lastRx)
    }
    dc.onmessage=({data})=>{
      if(this.dc!==dc||typeof data!=='string'||bytes(data)>limit)return
      const time=now()
      if(!this.bucket||time-this.bucket>=1000){this.bucket=time;this.n=0}
      if(++this.n>180)return
      this.lastRx=time
      if(data[0]==='?'){
        if(data.length<=18)this.write('!'+data.slice(1))
      }else if(data[0]==='!'){
        if(data==='!'+this.pingNo){
          const elapsed=Math.max(1,time-this.sentAt)
          this.rtt=this.rtt ? .72*this.rtt+.28*elapsed : elapsed
        }
      }else if(data[0]==='{'){
        let frame
        try{frame=JSON.parse(data)}catch{return}
        this.mesh.frame(this.id,frame)
      }
    }
    dc.onerror=dc.onclose=()=>{if(this.dc===dc)this.retryLater()}
    if(dc.readyState==='open')dc.onopen()
  }
  write(raw){
    const dc=this.dc
    if(dc?.readyState!=='open'||dc.bufferedAmount>24000)return
    try{dc.send(raw)}catch{}
  }
  ping(time){
    this.sentAt=time
    this.write('?'+(++this.pingNo))
  }
  tick(time){
    if(this.ready){
      if(time-this.lastRx>15000)this.retryLater()
      else if(time-this.sentAt>=1000)this.ping(time)
    }else if(this.pc){
      if(time-this.started>12500)this.retryLater()
    }else if(time>=this.retry){
      if(this.initiator)this.start(nonce())
      else{
        this.signal({t:'hello',g:nonce()})
        this.retry=time+Math.max(8000,pause(this.failures++))
      }
    }
  }
  retryLater(){
    this.stop()
    this.retry=now()+pause(this.failures++)+Math.random()*350
  }
  stop(){
    clearTimeout(this.timer)
    this.timer=this.rtt=this.description=null
    this.ready=this.localReady=this.remoteReady=this.answering=false
    this.buffer.delete(this.g)
    const dc=this.dc,pc=this.pc
    this.dc=this.pc=null
    try{dc?.close()}catch{}
    try{pc?.close()}catch{}
  }
  dispose(){
    this.disposed=true
    this.stop()
    this.buffer.clear()
  }
}

export class Links {
  constructor(myId,sendSignal,onFrame){
    this.id=myId
    this.signal=sendSignal
    this.frame=onFrame
    this.peers=new Map()
    this.disabled=typeof RTCPeerConnection!=='function'
  }
  sync(ids){
    if(this.disabled)return
    const wanted=new Set(ids.filter(id=>typeof id==='string'&&id!==this.id&&id.length>0&&id.length<=96).slice(0,9))
    for(const [id,p] of this.peers)if(!wanted.has(id)){
      p.dispose()
      this.peers.delete(id)
    }
    for(const id of wanted)if(!this.peers.has(id))this.peers.set(id,new Peer(this,id))
    if(this.peers.size&&!this.timer)this.timer=setInterval(()=>{
      const time=now()
      for(const p of this.peers.values())p.tick(time)
    },500)
    if(!this.peers.size){clearInterval(this.timer);this.timer=null}
  }
  receive(peerId,data){
    const p=this.peers.get(peerId)
    if(!p||!data||typeof data!=='object')return
    try{if(bytes(JSON.stringify(data))<=limit)return p.receive(data)}catch{}
  }
  broadcast(frame){
    if(!this.peers.size)return
    let raw
    try{raw=JSON.stringify(frame)}catch{return}
    if(!raw||raw[0]!=='{'||bytes(raw)>limit)return
    for(const p of this.peers.values())if(p.ready)p.write(raw)
  }
  stats(){
    let count=0
    const samples=[]
    for(const p of this.peers.values())if(p.ready){
      count++
      if(p.rtt)samples.push(p.rtt)
    }
    samples.sort((a,b)=>a-b)
    const n=samples.length
    return {count,rtt:n?Math.round((samples[n>>1]+samples[(n-1)>>1])/2):0}
  }
  close(){
    clearInterval(this.timer)
    for(const p of this.peers.values())p.dispose()
    this.peers.clear()
    this.disabled=true
  }
}
