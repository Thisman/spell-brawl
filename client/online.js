import {Rendezvous} from './rendezvous.js'
import {frameOf,readFrame} from './inputs.js'
import {Prediction} from './prediction.js'
import {t} from './i18n.js'
const secret=()=>Array.from(crypto.getRandomValues(new Uint8Array(32)),v=>v.toString(16).padStart(2,'0')).join('')
async function request(data){
  const abort=new AbortController()
  const timer=setTimeout(()=>abort.abort(),6000)
  try {
    const reply=await fetch('/api',{method:'POST',headers:{'Content-Type':'application/json'},cache:'no-store',body:JSON.stringify(data),signal:abort.signal})
    if(!reply.ok)throw Error('Network')
    const result=await reply.json()
    if(result.retry)throw Error('Busy')
    return result
  }finally{clearTimeout(timer)}
}
export class Online {
  constructor(receive,connected){
    this.receive=receive
    this.connected=connected
    this.direct=typeof RTCPeerConnection==='function'
    try{if(localStorage.getItem('spellbrawl.direct')==='off')this.direct=false}catch{}
    this.reset()
    this.readyState=1
  }
  reset(){
    this.dropLinks()
    this.round=0
    this.n=Math.floor((performance.timeOrigin+performance.now())*1000)
    this.lastDirect=this.lastPriority=-Infinity
    this.sampleRTT=0
    this.priority=false
    clearTimeout(this.timer)
    this.epoch=(this.epoch||0)+1
    this.queue=[]
    this.session=null
    this.actionSeq=0
    this.actions=[]
    this.move=null
    this.prediction=null
    this.stream=0
    this.inflight=0
    this.cursor=Math.floor((performance.timeOrigin+performance.now())*1000)
    this.lastSend=-Infinity
    this.rtt=210
    this.retryAt=0
    this.urgent=false
    this.lastBolt=-Infinity
    this.since=0
    this.summary=''
    this.busy=false
    this.failures=0
    this.phase=''
  }
  dropLinks(){
    this.signaling?.close()
    this.signaling=null
    this.links=null
    this.others=[]
  }
  syncLinks(r){
    const peers=r.players.filter(p=>!p.bot&&p.id!==this.id)
    const enabled=r.players.find(p=>p.id===this.id)?.direct
    this.others=peers.map(p=>p.id)
    const ids=peers.filter(p=>p.direct).map(p=>p.id)
    if(!this.direct||!enabled||!ids.length||!['draft','countdown','play'].includes(r.phase)){
      this.dropLinks()
      this.others=peers.map(p=>p.id)
      return
    }
    if(!this.signaling){
      const session=this.session
      this.signaling=new Rendezvous(this.id,data=>request({...data,...session}),(id,f)=>this.fastInput(id,f))
      this.links=this.signaling.links
    }
    this.signaling.sync(ids)
  }
  fastInput(peerId,frame){
    if(this.phase!=='play'||!this.prediction||!this.others.includes(peerId))return
    const input=readFrame(frame,this.round)
    if(input)this.prediction.remote(peerId,input)
  }
  quality(){
    const {count,rtt}=this.links?.stats()||{count:0,rtt:0}
    const total=this.others.length
    if(!total)return ''
    if(!count)return t('network.server')
    return t('network.direct')+(total>1?' '+count+'/'+total:'')+(rtt?' · '+t('network.ms',{ms:rtt}):'')
  }
  // Request the next authoritative tick promptly, never send a client
  // verdict. Multiple hits in a burst share a single priority checkpoint.
  expedite(){
    const t=performance.now()
    if(this.phase!=='play'||!this.session||t-this.lastPriority<110||this.priority)return
    this.lastPriority=t
    this.priority=this.urgent=true
    this.tick()
  }
  async ping(){
    if(this.session)return
    try{
      const ms=Date.now(),p=await request({t:'ping'})
      if(!p.online)throw Error()
      this.connected(true)
      this.receive({t:'pong',ms})
    }catch{this.connected(false)}
  }
  send(raw){
    const m=JSON.parse(raw)
    if(m.t==='ping'){this.ping();return}
    if(m.t==='input'){
      if(!this.session||this.phase!=='play')return
      const now=performance.now()
      const change=Math.hypot((this.move?.x||0)-m.x,(this.move?.z||0)-m.z)>.22
      this.move=m
      let action
      if(m.jump||m.cast>0||(m.cast===0&&now-this.lastBolt>=65)){
        if(m.cast===0)this.lastBolt=now
        action={...m,seq:++this.actionSeq}
        this.actions.push(action)
        if(this.actions.length>10)this.actions.shift()
      }
      this.n++
      if(this.links&&(action||change||now-this.lastDirect>=24)){
        this.lastDirect=now
        this.links.broadcast(frameOf(this.n,this.round,m,this.actions))
      }
      this.prediction?.input(m,action,now)
      if(change||action){
        this.urgent=true
        this.tick()
      }
      return
    }
    if(m.t==='direct'){
      this.direct=m.direct===true
      try{localStorage.setItem('spellbrawl.direct',this.direct?'on':'off')}catch{}
      if(!this.direct)this.dropLinks()
    }
    if(['join','create','resume'].includes(m.t)){
      if(m.t!=='resume')m.direct=this.direct
      if(this.session)return
      this.reset()
      try{
        this.session=m.t==='resume'?JSON.parse(m.token):{key:secret(),code:m.code}
        if(!this.session?.key)throw Error()
      }catch{this.reset();this.receive({t:'error',expired:true,messageKey:'error.expired'});return}
      delete m.token
    }
    if(!this.session)return
    this.queue.push({...m,op:crypto.randomUUID()})
    this.tick()
  }
  // Serialize mutations and phase changes. In play, keep a small bounded
  // pipeline to avoid one round-trip of queueing ahead of each action.
  tick(){
    if(!this.session||this.busy)return
    clearTimeout(this.timer)
    const now=performance.now()
    const live=this.phase==='play'&&!this.queue.length
    const cap=this.urgent?4:3
    if(live&&this.inflight>=cap)return
    if(!live&&this.inflight)return
    const spacing=live?this.urgent?14:Math.max(50,Math.min(140,this.rtt/2.7)):0
    const wait=Math.max(this.retryAt-now,this.lastSend+spacing-now)
    if(wait>1){
      this.timer=setTimeout(()=>this.tick(),Math.ceil(wait))
      return
    }
    const cmd=this.queue[0]||{t:'sync'}
    const priority=this.priority
    this.priority=this.urgent=false
    this.lastSend=now
    if(live)this.inflight++
    else this.busy=true
    this.transmit(cmd,live,now,priority)
    if(live)this.tick()
  }
  async transmit(cmd,live,start,priority){
    const epoch=this.epoch,stream=this.stream
    const initial=['join','create','resume'].includes(cmd.t)
    const cursor=++this.cursor
    const move=live&&this.prediction?this.prediction.packet(cursor,start):this.move
    let data
    try {
      const relay=live&&this.others.length>(this.links?.stats().count||0)
      data=await request({...cmd,...this.session,protocol:2,cursor,n:this.n,relay,priority,since:this.since,move,actions:this.actions})
    }catch{}
    if(this.epoch!==epoch||live&&stream!==this.stream)return
    if(live)this.inflight--
    else this.busy=false
    const now=performance.now()
    if(!data){
      if(cursor<=this.lastSuccess){this.tick();return}
      this.failures++
      if(!live||this.failures>2)this.connected(false)
      if(this.failures>=3&&['join','create','leave'].includes(cmd.t)){
        this.reset()
        this.receive(cmd.t==='leave'?{t:'left'}:{t:'error',messageKey:'error.unavailable'})
        return
      }
      this.retryAt=now+Math.min(2800,(live?115:350)*this.failures)
      this.tick()
      return
    }
    this.lastSuccess=Math.max(this.lastSuccess||0,cursor)
    this.connected(true)
    this.failures=0
    this.retryAt=0
    if(this.queue[0]===cmd)this.queue.shift()
    if(data.error){
      if(live&&cursor<this.lastSuccess){this.tick();return}
      if(initial||data.expired)this.reset()
      this.receive({t:'error',message:data.error,messageKey:data.messageKey,expired:data.expired||cmd.t==='resume'})
    }else if(data.left){
      this.reset()
      this.receive({t:'left'})
    }else if(!live||data.rev>this.since){
      this.consume(cmd,initial,data,start,now)
    }
    if(live&&data.rev>=this.since&&this.phase==='play'&&data.relay){
      for(const [id,frame] of data.relay){
        if(this.links?.peers.get(id)?.ready)continue
        const remote=readFrame(frame,this.round)
        if(remote)this.prediction.remote(id,remote,now)
      }
    }
    if(epoch!==this.epoch||!this.session)return
    if(live){this.sampleRTT=now-start;this.rtt=.8*this.rtt+.2*this.sampleRTT}
    if(this.queue.length||this.phase==='play'){this.tick();return}
    const period={lobby:815,draft:620,countdown:158,results:1250}[this.phase]||500
    this.timer=setTimeout(()=>this.tick(),Math.max(5,period-(now-start)))
  }
  consume(cmd,initial,data,start,now){
    const r=data.room
    if(initial){
      this.session.code=r.code
      this.id=data.id
      this.receive({t:'welcome',code:r.code,id:data.id,token:JSON.stringify(this.session)})
    }
    this.actionSeq=Math.max(this.actionSeq,data.ack)
    this.actions=this.actions.filter(a=>a.seq>data.ack)
    const repr=JSON.stringify({...r,left:r.phase==='countdown'?Math.ceil(r.left*10):Math.ceil(r.left)})
    const prev=this.since
    this.since=Math.max(prev,data.rev)
    if(this.phase!==r.phase){
      this.move=null
      this.actions=[]
      this.prediction=r.phase==='play'?new Prediction(this.id,now):null
      this.stream++
      this.inflight=0
      this.priority=this.urgent=false
      this.phase=r.phase
    }
    this.round=data.round||0
    if(repr!==this.summary)this.syncLinks(r)
    const frame=data.sim?this.prediction.accept(data,start,now):
      data.frame&&(data.rev>prev||initial)?data.frame:null
    if(frame&&data.eventRows){
      frame.events=data.eventRows.filter(([rev])=>rev>prev).flatMap(row=>row[1])
    }
    if(r.phase==='results'&&frame)this.receive(frame)
    if(repr!==this.summary){
      this.summary=repr
      this.receive(r)
    }
    if(r.phase!=='results'&&frame)this.receive(frame,this.prediction)
  }
}
