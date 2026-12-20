// Geometry shared by the authoritative simulation, client prediction and art.
export const maps = [
  {id:'arena', name:'Арена', hint:'Открытая площадка над лавой'},
  {id:'ruins', name:'Руины', hint:'Колонны укрывают от снарядов и лучей'},
  {id:'isles', name:'Острова', hint:'Держитесь на островах и мостах. В тумане вы теряете здоровье'}
]
export const isMap = key => maps.some(m => m.id === key)

export function islandDistance(x,z) {
  const u=Math.max(Math.abs(x),Math.abs(z)), v=Math.min(Math.abs(x),Math.abs(z))
  return Math.min(Math.sqrt(u*u+v*v)-12, Math.sqrt((u-19.5)**2+v*v)-4.5,
    Math.max(11-u,u-16,v-2))
}

export const pillars=[]
for (const side of [-10,10]) {
  for (const z of [-2.8,2.8]) pillars.push({x:side,z,r:1.1,h:4.7})
  for (const x of [-2.8,2.8]) pillars.push({x,z:side,r:1.1,h:4.7})
}
for (const x of [-7,7]) for (const z of [-7,7]) pillars.push({x,z,r:1.4,h:2.8})

export function islandSpawn(i,n,team) {
  // Opposite starting banks in teams, alternate opposite banks for small duels.
  const bank=team?(team===1?0:2):[0,2,1,3][i%4]
  const count=team?n:Math.ceil((n-i%4)/4)
  const seat=team?i:Math.floor(i/4)
  const angle=bank*Math.PI*.5 + Math.PI*2*seat/count
  const spread=count===1?0:2.75
  return {x:Math.sin(bank*Math.PI*.5)*19.5-Math.sin(angle)*spread,
    z:Math.cos(bank*Math.PI*.5)*19.5-Math.cos(angle)*spread}
}

// The first intersection along a unit vector. Start positions just inside a
// wall's padding may retreat, so a player hugging cover can shoot away from it.
export function wallRange(p,ax,az,range,padding=0) {
  for (const wall of pillars) {
    if(p.y>wall.h)continue
    const x=wall.x-p.x,z=wall.z-p.z, along=ax*x+az*z
    if(along<=0)continue
    const across=az*x-ax*z
    const disc=(wall.r+padding)**2-across*across
    if(disc>0)range=Math.min(range,Math.max(0,along-Math.sqrt(disc)))
  }
  return range
}

export function resolvePillars(p) {
  for (const wall of pillars) {
    if(p.y>wall.h)continue
    const x=p.x-wall.x,z=p.z-wall.z,r=wall.r+.53
    if(x*x+z*z>=r*r)continue
    const len=Math.hypot(x,z),nx=len?x/len:1,nz=len?z/len:0
    p.x=wall.x+r*nx;p.z=wall.z+r*nz
    // Slide along the stone instead of accumulating velocity into it.
    for(const key of ['walk','push']){
      const into=Math.min(0,nx*p[key+'X']+nz*p[key+'Z'])
      p[key+'X']-=into*nx;p[key+'Z']-=into*nz
    }
  }
}

export function steerMap(map,p,x,z,turn) {
  if(map==='isles'){
    const vertical=Math.abs(p.z)>Math.abs(p.x)
    const u=vertical?p.z:p.x,v=vertical?p.x:p.z
    // Aim through the nearest bridge entrance before heading for the hub.
    if(Math.hypot(u,v)>10.25){
      const offset=Math.max(-1,Math.min(1,-v*.85))
      const forward=-Math.sign(u)*(Math.abs(v)>1.1&&Math.abs(u)>16?.18:1)
      return vertical?[offset,forward]:[forward,offset]
    }
  }
  if(map==='ruins'){
    const len=Math.hypot(x,z)
    if(len>.1&&wallRange(p,x/len,z/len,3.8,.72)<3.8){
      const a=wallRange(p,z/len,-x/len,4,.72),b=wallRange(p,-z/len,x/len,4,.72)
      const side=a===b?turn:a>b?1:-1
      return [z*side+x*.12,-x*side+z*.12]
    }
  }
  return [x,z]
}
