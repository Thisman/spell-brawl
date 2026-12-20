// Capture changes between round trips, including a complete tap between polls.
// The vector averaged over the packet interval never exceeds running speed.
export class Steering {
  constructor(now=performance.now()){
    this.changes=[{x:0,z:0,at:now}]
    this.sent=now
  }
  record(x,z,at=performance.now()){
    const n=Math.max(1,Math.hypot(x,z))
    x/=n;z/=n
    const prev=this.changes.at(-1)
    if(prev.x!==x||prev.z!==z)this.changes.push({x,z,at})
    while(this.changes.length>1&&this.changes[1].at<at-1100)this.changes.shift()
  }
  integral(start,end){
    let x=0,z=0
    for(let i=this.changes.length-1;i>=0&&end>start;i--){
      const p=this.changes[i]
      if(p.at>=end)continue
      const duration=end-Math.max(p.at,start)
      x+=p.x*duration;z+=p.z*duration
      end=p.at
    }
    return {x,z}
  }
  packet(end=performance.now()){
    const start=Math.max(this.sent,end-500)
    this.sent=end
    const {x:dx,z:dz}=this.changes.at(-1)
    const moving=dx!==0||dz!==0
    const held=this.held
    this.held=moving
    // Send a fresh direction immediately. Integrate only a complete tap
    // that started AND ended while we were waiting for a send slot.
    if(moving||held||end<=start)return {x:dx,z:dz}
    const {x,z}=this.integral(start,end)
    return {x:x/(end-start),z:z/(end-start)}
  }
}
