// The direct channel is for controls only. Never accept positions, hit
// reports, health or the identity of another player supplied by a peer.
const clamp=(x,l,h)=>typeof x==='number'&&Number.isFinite(x)?Math.max(l,Math.min(x,h)):0
const direction=m=>({ax:clamp(m.ax,-1,1),az:clamp(m.az,-1,1),d:clamp(m.d,1,36)})
export function readFrame(f,round){
  if(!f||!round||f.round!==round||!Number.isSafeInteger(f.n)||f.n<=0||!Array.isArray(f.actions))return null
  const actions=[]
  for(const a of f.actions.slice(-5)){
    if(!a||!Number.isSafeInteger(a.seq)||a.seq<=0||!Number.isInteger(a.cast)||a.cast< -1||a.cast>4)continue
    actions.push({seq:a.seq,jump:a.jump===true,cast:a.cast,...direction(a)})
  }
  return {n:f.n,x:clamp(f.x,-1,1),z:clamp(f.z,-1,1),...direction(f),actions}
}
export function frameOf(n,round,m,actions){
  return {n,round,x:m.x,z:m.z,...direction(m),
    actions:actions.slice(-5).map(a=>({seq:a.seq,jump:!!a.jump,cast:a.cast??-1,...direction(a)}))}
}
