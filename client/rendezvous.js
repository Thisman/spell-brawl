import {Links} from './links.js'

// Independent signaling requests keep negotiation and reconnections from
// competing with gameplay commands for a slot in the simulation's pipeline.
export class Rendezvous {
  constructor(id,exchange,receive){
    this.exchange=exchange
    this.read=0
    this.out=[]
    this.links=new Links(id,(to,data)=>{
      if(this.closed||this.out.length>=64)return
      this.out.push({to,data,nonce:crypto.randomUUID()})
      this.schedule(24)
    },receive)
  }
  sync(ids){
    this.links.sync(ids)
    if(!this.timer&&!this.busy)this.schedule(80)
  }
  schedule(ms){
    if(this.closed||this.busy)return
    clearTimeout(this.timer)
    this.timer=setTimeout(()=>this.poll(),ms)
  }
  async poll(){
    if(this.closed||this.busy)return
    this.busy=true
    const out=[]
    let bytes=0
    for(const entry of this.out.slice(0,12)){
      bytes+=JSON.stringify(entry).length
      if(bytes>52000)break
      out.push(entry)
    }
    let retry=false
    try{
      const answer=await this.exchange({t:'signal',out,read:this.read})
      if(this.closed)return
      if(!Array.isArray(answer.inbox))throw Error('Signaling unavailable')
      this.out.splice(0,out.length)
      for(const row of answer.inbox){
        this.read=Math.max(this.read,row.n)
        if(this.links.peers.has(row.from))this.links.receive(row.from,row.data)?.catch(()=>{})
      }
    }catch{retry=true}
    this.busy=false
    const connected=this.links.stats().count===this.links.peers.size
    this.schedule(retry?1700:this.out.length?15:connected?3200:420)
  }
  close(){
    this.closed=true
    clearTimeout(this.timer)
    this.out=[]
    this.links.close()
  }
}
