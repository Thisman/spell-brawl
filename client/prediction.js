import {restore} from '../worker/codec.js'
import {Steering} from './motion.js'

const tick=1000/30
const clamp=(x,a,b)=>Math.max(a,Math.min(x,b))

// Run the same 30 Hz physics as the authoritative room. A checkpoint replaces
// the temporary world, then only inputs not incorporated by that checkpoint
// are replayed. The local world can take damage and be pushed immediately.
// Only a server checkpoint can eliminate a player or end the round.
export class Prediction {
  constructor(id,now=performance.now()){
    this.id=id
    this.steering=new Steering(now)
    this.pending=[]
    this.peers=new Map()
    this.confirmed={}
    this.contacts=new Map()
    this.impacts=new Map()
    this.fastMotion=new Set()
    this.repeatedPush=new Set()
    this.generation=0
    this.packets=new Map()
    this.played=new Map()
    this.output=[]
    this.offsets=new Map()
    this.controls={x:0,z:0}
  }
  input(m,action,at=performance.now()){
    this.controls=m
    this.steering.record(m.x,m.z,at)
    if(action)this.pending.push({at,m:action})
  }
  remote(id,frame,at=performance.now()){
    if(id===this.id||!this.base?.players.some(p=>p.id===id&&p.alive&&!p.bot))return
    let peer=this.peers.get(id)
    if(!peer){
      peer={n:0,seq:0,pending:[],cursor:0,moves:[],index:0}
      this.peers.set(id,peer)
    }
    if(frame.n<=peer.n)return
    peer.n=frame.n
    // Keep 1.5 s of input history for correction, not peer coordinates.
    peer.moves.push({at,m:frame})
    if(peer.moves.length>90){peer.moves.shift();peer.index=Math.max(0,peer.index-1)}
    for(const action of frame.actions){
      if(action.seq<=Math.max(peer.seq,this.confirmed[id]||0))continue
      peer.seq=action.seq
      peer.pending.push({at,m:action})
      if(peer.pending.length>36){peer.pending.shift();peer.cursor=Math.max(0,peer.cursor-1)}
    }
  }
  replayPeers(end){
    for(const [id,p] of this.peers){
      while(p.cursor<p.pending.length&&p.pending[p.cursor].at<=end){
        this.sim.input(id,p.pending[p.cursor++].m)
      }
      while(p.index+1<p.moves.length&&p.moves[p.index+1].at<=end)p.index++
      const row=p.moves[p.index]
      if(row&&row.at<=end&&end-row.at<=220){
        const {x,z,ax,az,d}=row.m
        this.sim.input(id,{x,z,ax,az,d})
      }
    }
  }
  packet(cursor,now=performance.now()){
    this.packets.set(cursor,now)
    if(this.packets.size>48)this.packets.delete(this.packets.keys().next().value)
    const move={...this.controls,...this.steering.packet(now)}
    // A very short keypress and its release can overtake one another. Keep a
    // copy until the server confirms the press or the packet becomes stale.
    if(move.x||move.z)this.lastMotion={x:move.x,z:move.z,cursor,now}
    else if(this.lastMotion&&now-this.lastMotion.now<350){
      const {x,z,cursor}=this.lastMotion
      move.tap={x,z,cursor}
    }
    return move
  }
  accept(data,sent,now=performance.now()){
    const sim=this.sim=restore(data.sim)
    sim.preview=true
    this.generation++
    this.fastMotion.clear()
    this.repeatedPush.clear()
    const snapshot=sim.snapshot()
    this.base=snapshot
    this.confirmed={...data.acks,[this.id]:data.ack??data.acks?.[this.id]??0}
    for(const [id,peer] of this.peers){
      peer.pending=peer.pending.filter(a=>a.m.seq>(this.confirmed[id]||0)&&now-a.at<1100)
      peer.cursor=peer.index=0
      peer.moves=peer.moves.filter(a=>now-a.at<1500)
      if(!peer.moves.length&&!peer.pending.length)this.peers.delete(id)
    }
    for(const [k,until] of this.contacts)if(until<now)this.contacts.delete(k)
    // An acknowledgement of a cast is not an acknowledgement of its hit.
    // The shot may still be in flight in this older server checkpoint. Keep
    // the last observed post-hit values until replay reaches that contact.
    for(const [key,hit] of this.impacts){
      const inFlight=s=>s.origin&&s.owner.id===hit.owner&&hit.strike.startsWith(s.origin+'.')
      const pending=hit.owner===this.id?this.pending:this.peers.get(hit.owner)?.pending
      const waiting=pending?.some(a=>a.m.seq===hit.seq&&a.m.seq>(this.confirmed[hit.owner]||0))
      if(now>hit.expires||(!waiting&&sim.time+1e-6>=hit.time&&!sim.shots.some(inFlight)&&!sim.zones.some(inFlight)))
        this.impacts.delete(key)
    }
    const gap=this.arrival==null?0:now-this.arrival
    // Allow a longer gap on a slow link. A late state packet should not
    // block a new input, but do not continue a disconnected game indefinitely.
    this.horizon=clamp(Math.max((now-sent)*1.45,gap*1.6,(this.horizon||0)*.91),330,680)
    this.arrival=now
    const time=this.packets.get(data.cursor)
    const transit=time==null?(now-sent)*.5:now-time-Math.min(350,data.age||0)
    // Align simulation time with the acknowledged input, without following
    // individual network spikes. Never move the clock backwards on late replies.
    const guess=now-clamp(transit,0,490)-sim.time*1000
    this.epoch=this.epoch==null||Math.abs(this.epoch-guess)>350?guess:this.epoch+clamp((guess-this.epoch)*.18,-16,16)
    this.at=sim.time*1000+this.epoch
    if(this.lastMotion&&data.cursor>=this.lastMotion.cursor)this.lastMotion=null
    this.pending=this.pending.filter(a=>a.m.seq>this.confirmed[this.id]&&now-a.at<900)
    this.cursor=0
    this.rebase=true
    for(const [key,expiry] of this.played)if(expiry<now)this.played.delete(key)
    this.output.length=0
    return {...snapshot,t:'state'}
  }
  // An action can produce several beam segments, all in the same step. Record
  // groups after processing the entire step, so each segment is rendered once.
  events(events,preview=false,now=performance.now()){
    const keep=[],keys=[]
    for(const e of events){
      if(e.kind==='hit'&&e.strike){
        const key=[e.owner,e.target,e.spell,e.strike].join(':')
        const seen=this.contacts.has(key)
        this.contacts.set(key,now+6000)
        if(preview){
          const q=this.sim.players.find(p=>p.id===e.target)
          if(q){
            const strike=String(e.strike)
            this.impacts.set(key,{target:e.target,owner:e.owner,strike,
              seq:Number(strike.match(/^(?:instant|a)([0-9]+)/)?.[1]),
              generation:this.generation,time:this.sim.time,expires:now+1200,
              hp:e.applied===0?Infinity:Math.max(1,Math.ceil(q.hp)),push:e.push,shield:e.blocked>0?Math.ceil(q.shield):Infinity})
          }
          if(!seen)keep.push({...e,kind:'contact',predicted:true})
        }else{
          this.impacts.delete(key)
          keep.push(seen?{...e,seen:true}:e)
        }
        if(e.push)(seen?this.repeatedPush:this.fastMotion).add(e.target)
        continue
      }
      if(preview&&(e.kind==='death'||e.kind==='hit'))continue
      if(!e.seq&&e.kind==='blink')this.fastMotion.add(e.owner)
      const canPreview=e.seq&&(e.owner===this.id||this.peers.has(e.owner))
      if(preview&&!canPreview)continue
      if(e.seq){
        const key=e.owner+'-'+e.seq+'-'+e.kind
        if(this.played.has(key))continue
        keys.push(key)
      }
      if(e.kind==='blink'||e.kind==='beam'&&e.spell==='dash'||
         e.kind==='cast'&&['leap','recoil'].includes(e.spell))this.fastMotion.add(e.owner)
      keep.push(e)
    }
    for(const k of keys)this.played.set(k,now+6000)
    return keep
  }
  step(){
    const sim=this.sim
    const end=this.at+tick
    while(this.cursor<this.pending.length&&this.pending[this.cursor].at<=end){
      sim.input(this.id,this.pending[this.cursor++].m)
    }
    this.replayPeers(end)
    const v=this.steering.integral(this.at,end)
    sim.input(this.id,{x:v.x/tick,z:v.z/tick,ax:this.controls.ax,az:this.controls.az})
    sim.step(1/30)
    this.at=end
    this.output.push(...this.events(sim.events,true,this.at))
    sim.events.length=0
  }
  render(now,dt){
    if(!this.sim)return
    const direct=[...this.peers.values()].some(p=>p.pending[p.cursor]?.at<=now)
    const limit=this.pending[this.cursor]||direct?680:this.horizon
    const time=Math.min(now,this.arrival+limit)
    for(let i=0;i<38&&this.at+tick<=time&&!this.sim.winner;i++)this.step()
    // Give discrete actions feedback on the current render even if the
    // next physics tick is a fraction of a frame away.
    const action=this.pending[this.cursor]
    if((action&&action.at<=time||direct)&&this.at<=time&&!this.sim.winner)this.step()
    const sim=this.sim, base=this.base
    const ahead=clamp((time-this.at)/1000,0,1/30)
    const preview=sim.snapshot()
    const players=base.players.map((p,i)=>{
      if(!p.alive)return p
      const q=sim.players[i],local=p.id===this.id
      const prev=this.visible?.[i]
      let x=q.x+q.vx*ahead,z=q.z+q.vz*ahead,y=Math.max(0,q.y+q.vy*ahead-12*ahead*ahead)
      const out={...preview.players[i],alive:p.alive,kills:p.kills,
        hp:Math.max(1,Math.ceil(q.hp)),shield:Math.ceil(q.shield),
        x,y,z,vx:q.vx,vy:q.vy,vz:q.vz,pushX:q.pushX,pushZ:q.pushZ,ax:q.ax,az:q.az}
      // A stale pre-impact frame must not briefly refill a health bar.
      // This cap is display-only, never a second subtraction in the physics.
      let waiting=false
      for(const hit of this.impacts.values()){
        if(hit.target!==p.id||hit.generation===this.generation)continue
        out.hp=Math.min(out.hp,hit.hp)
        out.shield=Math.min(out.shield,hit.shield)
        if(hit.push)waiting=true
      }
      const drag=out.ice?1.35:3.6
      const fresh=this.fastMotion.has(p.id)
      if(waiting&&prev&&!fresh){
        // A delayed, pre-contact projectile checkpoint can precede replay
        // by several frames. Continue the existing impulse in that gap.
        const fade=Math.exp(-dt*drag)
        for(const [axis,push,v,walk] of [['x','pushX','vx','walkX'],['z','pushZ','vz','walkZ']]){
          out[push]=prev[push]*fade
          out[v]=q[walk]+out[push]
          out[axis]=prev[axis]+dt*q[walk]+(prev[push]-out[push])/drag
        }
        out.y=Math.max(0,prev.y+(prev.vy-12*dt)*dt)
        out.vy=out.y?prev.vy-24*dt:0
        return out
      }
      // Never ease away the first tick of a knockback or small teleport.
      // A replayed shove, on the other hand, is the SAME decaying impulse.
      // Preserve its progress even if its simulation tick moved backwards.
      const repeat=this.repeatedPush.has(p.id)
      if(fresh)this.offsets.delete(p.id)
      else if((this.rebase||repeat)&&prev){
        const same=repeat||this.offsets.get(p.id)?.impact&&
          (q.pushX*prev.pushX+q.pushZ*prev.pushZ>0||q.y>0)
        if(same||Math.hypot(prev.x-x,prev.z-z)<3.2){
          this.offsets.set(p.id,{x:prev.x+prev.vx*dt-x,y:prev.y-y,z:prev.z+prev.vz*dt-z,
            impact:same,dy:prev.vy-q.vy})
        }else this.offsets.delete(p.id)
      }
      const err=this.offsets.get(p.id)
      if(err){
        const fade=Math.exp(-dt*(err.impact?drag:local?15:19))
        err.x*=fade;err.z*=fade
        if(err.impact){
          // Horizontal position error between two phases of the same
          // exponential deceleration has derivative -drag * error.
          out.vx-=drag*err.x;out.vz-=drag*err.z
          out.pushX-=drag*err.x;out.pushZ-=drag*err.z
          err.y+=err.dy*dt
          out.vy+=err.dy
          if(!q.y)err.y=out.vy=0
        }else err.y*=fade
        out.x+=err.x;out.y=Math.max(0,y+err.y);out.z+=err.z
      }
      return out
    })
    this.fastMotion.clear()
    this.repeatedPush.clear()
    this.rebase=false
    this.visible=players
    // Replace the complete projectile set at each rebase, never append a
    // guessed projectile to an authoritative copy of the same volley.
    for(const s of preview.shots){s.x+=s.vx*ahead;s.z+=s.vz*ahead}
    const events=this.output.splice(0)
    return {players,shots:preview.shots,zones:preview.zones,events}
  }
}
