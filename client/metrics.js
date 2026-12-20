import {basic,spells,ults,items} from './card-data.js'

const active=new Set([basic,...spells,...ults].map(c=>c.id))
const deck=new Set([...active,...items.map(c=>c.id)])
const cards=(list,max)=>Array.isArray(list)?list.filter(id=>deck.has(id)).slice(0,max):[]
const count=n=>Number.isFinite(n)&&n>=0?n:0
const tenth=n=>Math.round(n*10)/10
const mean=a=>a.length?Math.round(a.reduce((sum,n)=>sum+n,0)/a.length):0
const p95=a=>a.length?[...a].sort((a,b)=>a-b)[Math.ceil(.95*a.length)-1]:0
const counters=()=>({casts:0,hits:0,damage:0,kills:0,pushes:0})
const totals=()=>({duration:0,survival:0,outside:0,place:0,kills:0,deaths:0,damage:0,
  taken:0,lava:0,healing:0,pushes:0,jumps:0})
const copyCounts=(target,src)=>{
  for(const key of Object.keys(target))target[key]=count(src?.[key])
  return target
}
const sample=(values,n)=>{
  // Sample once per second. Bound memory even if a caller samples every frame.
  if(n>0&&Number.isFinite(n)&&values.length<512)values.push(Math.round(n))
}

// One human perspective, including local quick play. The participant key is
// used only in memory to select the player. Neither report nor save exports it.
export class Metrics {
  #id
  constructor(){this.reset()}
  reset(){
    this.#id=null
    this.phase=''
    this.outcome='left'
    this.humans=this.bots=0
    this.picks=[]
    this.offers=Array.from({length:7},()=>[])
    this.draft=Array(7).fill(0)
    this.choosing=-1
    this.skills={}
    this.stats=totals()
    this.lastTime=-1
    this.outside=false
    this.server=[]
    this.direct=[]
    this.fps=[]
    this.links=this.possible=0
  }
  room(r,myId,solo){
    if(r.phase==='lobby'){if(this.phase)this.reset();return}
    if((this.phase==='results'&&r.phase==='draft')||(this.#id!=null&&myId!==this.#id))this.reset()
    this.#id=myId
    this.mode=r.mode==='teams'?'teams':'ffa'
    this.map=['isles','ruins'].includes(r.map)?r.map:'arena'
    this.solo=!!(solo||r.quick)
    // Keep the roster at the start of battle, including eventual leavers.
    if(!this.phase||this.phase==='draft'){
      this.bots=r.players.filter(p=>p.bot).length
      this.humans=r.players.length-this.bots
    }
    this.phase=r.phase
    const step=r.step??r.picks.length
    if(step!==this.choosing&&this.choosing>=0){
      this.draft[this.choosing]=tenth(Math.min(20,Math.max(0,(Date.now()-this.started)/1000)))
      this.choosing=-1
    }
    if(this.picks.length!==r.picks.length)this.picks=cards(r.picks,7)
    if(r.phase==='draft'&&step<7&&step>=0&&step!==this.choosing){
      this.choosing=step
      this.started=Date.now()-1000*(20-Math.min(20,count(r.left??20)))
      this.offers[step]=cards(r.choices,3)
    }
  }
  // Consume the unfiltered authoritative event stream, never the predicted
  // render. Multi-hit skills can legitimately have more hits than casts.
  // The return value signals a newly completed round exactly once. The room
  // can announce results before or after this final server checkpoint.
  frame(state){
    if(!this.phase||this.outcome!=='left'||!Number.isFinite(state.time)||state.time<this.lastTime)return false
    const me=state.players.find(p=>p.id===this.#id)
    if(!me)return false
    const s=this.stats,t=state.time
    if(t>this.lastTime){
      const dt=this.lastTime<0?0:t-this.lastTime
      if(this.outside&&!s.deaths&&dt<=1)s.outside+=dt
      this.outside=!!me.outside
      this.lastTime=s.duration=t
      if(!s.deaths){
        s.survival=t
        if(!me.alive){
          s.deaths=1
          if(this.mode==='ffa')s.place=1+state.players.filter(p=>p.alive).length
        }
      }
      s.kills=count(me.kills)
      for(const e of state.events||[]){
        if(e.kind==='hit'&&e.target===this.#id){
          const amount=count(e.applied??e.damage)
          s.taken+=amount
          if(e.owner==null)s.lava+=amount
        }
        if(e.owner!==this.#id)continue
        if(e.kind==='jump')s.jumps++
        if(e.kind==='heal')s.healing+=count(e.applied??e.amount)
        if(!active.has(e.spell)||!['shoot','cast','hit','death'].includes(e.kind))continue
        const skill=this.skills[e.spell]??=counters()
        if(e.kind==='cast'||e.kind==='shoot')skill.casts++
        if(e.kind==='death')skill.kills++
        if(e.kind==='hit'){
          const amount=count(e.applied??e.damage)
          s.damage+=amount
          skill.damage+=amount
          skill.hits++
          if(e.push){skill.pushes++;s.pushes++}
        }
      }
      // The cumulative counter includes passive regeneration and life steal.
      if(Number.isFinite(me.healed))s.healing=count(me.healed)
    }
    const winner=state.winner
    if(winner){
      const won=winner.id===this.#id||me.team&&winner.team===me.team
      this.outcome=won?'win':winner.id==null&&!winner.team?'draw':'loss'
      if(won)s.place=1
      else if(this.outcome==='draw')s.place=0
      else if(this.mode==='teams')s.place=2
      return true
    }
    return false
  }
  network({rtt,directRtt,direct,total,fps}){
    if(this.phase!=='play'||this.outcome!=='left')return
    sample(this.fps,fps)
    if(this.solo)return
    sample(this.server,rtt)
    if(direct>0)sample(this.direct,directRtt)
    this.links+=Math.min(count(direct),count(total))
    this.possible+=count(total)
  }
  report(){
    if(!this.phase)return null
    const {mode,solo,humans,bots,outcome,offers,picks,draft,server,direct}=this
    const net={ping:mean(server),p95:p95(server),
      jitter:mean(server.slice(1).map((v,i)=>Math.abs(v-server[i]))),
      directPing:mean(direct),directP95:p95(direct),fps:mean(this.fps),
      samples:server.length,directSamples:direct.length,
      directPct:this.possible?Math.round(this.links*100/this.possible):0}
    const stats={...this.stats}
    for(const key in stats)stats[key]=tenth(stats[key])
    const skills={}
    for(const [id,row] of Object.entries(this.skills))skills[id]={...row,damage:tenth(row.damage)}
    return {mode,map:this.map,solo,humans,bots,outcome,...stats,picks:[...picks],offers:offers.map(a=>[...a]),
      draft:[...draft],skills,net}
  }
  // Save only counters and catalogue keys, never player names, room codes,
  // authentication or connection details. Caller scopes this to a rejoin.
  save(){
    if(!this.phase||this.solo||this.outcome!=='left')return null
    return {version:1,phase:this.phase,report:this.report(),lastTime:this.lastTime,
      outside:this.outside,server:[...this.server],direct:[...this.direct],fps:[...this.fps],
      links:this.links,possible:this.possible}
  }
  restore(data){
    const r=data?.report
    if(data?.version!==1||!r||!['draft','countdown','play'].includes(data.phase))return false
    this.reset()
    this.mode=r.mode==='teams'?'teams':'ffa'
    this.map=['isles','ruins'].includes(r.map)?r.map:'arena'
    this.solo=false
    this.phase=data.phase
    this.humans=count(r.humans)
    this.bots=count(r.bots)
    this.picks=cards(r.picks,7)
    for(let i=0;i<7;i++){
      this.offers[i]=cards(r.offers?.[i],3)
      this.draft[i]=Math.min(20,count(r.draft?.[i]))
    }
    copyCounts(this.stats,r)
    for(const id of active)if(r.skills?.[id])this.skills[id]=copyCounts(counters(),r.skills[id])
    this.lastTime=data.lastTime===-1?-1:count(data.lastTime)
    this.outside=data.outside===true
    for(const key of ['server','direct','fps']){
      if(Array.isArray(data[key]))for(const n of data[key].slice(0,512))sample(this[key],n)
    }
    this.links=count(data.links)
    this.possible=count(data.possible)
    return true
  }
}
