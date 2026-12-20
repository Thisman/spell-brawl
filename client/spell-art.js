// Each spell is painted on the same 48px grid. The silhouettes, facet planes and
// glints are laid out in texels so they also survive reduction to the combat HUD.
const ramp = s => s.split(' ').map(c => '#' + c)
const gold = ramp('7d3538 cb5d2b f99932 ffd757 fff39a ffffe1')
const fire = ramp('83203e c43331 f75726 ff9934 ffdf50 fff6b4')
const violet = ramp('38226c 6234af 9752e3 c789ff eebcff fff4ff')
const pink = ramp('70215e a73188 e04a9a ff86bb ffbadf fff5f4')
const blue = ramp('212765 304ab2 388bf1 66ceff abfaff f1fffd')
const cyan = ramp('162963 1064a1 0fa7c9 37dfe3 99fff0 f4ffef')
const mint = ramp('133c55 0f787d 22b896 62e79e b7ffae f0ffdc')
const lime = ramp('243952 28654b 69b136 b0ea42 e7ff7c fcffe1')
const steel = ramp('232044 453a70 796ea2 a89dc7 d4d8ec fffbf4')
const stone = ramp('372642 633e52 955f56 c88a69 f6c48c fff3b9')
const ink = '#180f32'
const tau = Math.PI * 2
const {round, ceil, cos, sin, sqrt, abs, max} = Math

export function drawSpell(ctx, id) {
  const grid = new Array(48 * 48)
  function dot(c, x, y) {
    x = round(x); y = round(y)
    if (x > 0 && x < 47 && y > 0 && y < 47) grid[y * 48 + x] = c
  }
  function box(c, x, y, w, h) {
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) dot(c, x + i, y + j)
  }
  function oval(c, x, y, rx, ry = rx) {
    for (let j = ceil(-ry); j <= ry; j++) {
      const dx = rx * sqrt(max(0, 1 - (j / ry) ** 2))
      for (let i = ceil(-dx); i <= dx; i++) dot(c, x + i, y + j)
    }
  }
  function line(c, w, ...p) {
    for (let i = 2; i < p.length; i += 2) {
      const x = p[i-2], y = p[i-1], dx = p[i]-x, dy = p[i+1]-y
      const n = max(1, ceil(max(abs(dx), abs(dy))))
      for (let j = 0; j <= n; j++) {
        const a = x + j * dx/n, b = y + j * dy/n
        if (w === 1) dot(c, a, b)
        else if (w === 2) box(c, a, b, 2, 2)
        else oval(c, a, b, w / 2)
      }
    }
  }
  function poly(c, ...p) {
    for (let y = 1; y < 47; y++) {
      const cuts = []
      for (let i = 0, j = p.length-2; i < p.length; j = i, i += 2) {
        const a = p[j+1], b = p[i+1]
        if ((a <= y) !== (b <= y)) cuts.push(p[j] + (p[i]-p[j]) * (y-a)/(b-a))
      }
      cuts.sort((a,b) => a-b)
      for (let i = 0; i < cuts.length; i += 2) {
        for (let x = ceil(cuts[i]); x < cuts[i+1]; x++) dot(c,x,y)
      }
    }
    line(c,1,...p,p[0],p[1])
  }
  // Start and end are fractions of a revolution, clockwise from the right.
  function arc(c,w,x,y,rx,ry = rx,from = 0,to = 1,tilt = 0) {
    const n = ceil(8 * max(rx,ry) * (to-from))
    const path = []
    for (let i = 0; i <= n; i++) {
      const t = tau * (from + (to-from) * i/n)
      const u = rx*cos(t), v = ry*sin(t)
      path.push(x + u*cos(tilt) - v*sin(tilt), y + u*sin(tilt) + v*cos(tilt))
    }
    line(c,w,...path)
  }
  function twinkle(p,x,y,r = 3) {
    if (r > 2) oval(p[2],x,y,r*.76)
    line(p[3],1,x-r,y,x+r,y)
    line(p[3],1,x,y-r,x,y+r)
    oval(p[4],x,y,Math.floor(r*.5))
    if (r >= 3) {
      line(p[5],1,x-r+2,y,x+r-2,y)
      line(p[5],1,x,y-r+2,x,y+r-2)
    }
    dot(p[5],x,y)
  }
  function dust(p,...points) {
    for (let i=0; i<points.length; i+=2) {
      if (i%6 === 0) twinkle(p,points[i],points[i+1],2)
      else if (i%6 === 2) box(p[2],points[i],points[i+1],2,2)
      else dot(p[4],points[i],points[i+1])
    }
  }
  function gem(p,x,y,r) {
    const point = (a,b) => [round(x+a*r),round(y+b*r)]
    const a=point(-1,.03), b=point(-.3,-1), d=point(.57,-.84), e=point(1,.02),
      f=point(.4,.99), g=point(-.5,.85), h=point(-.23,-.16), i=point(.56,.08)
    poly(ink,...a,...b,...d,...e,...f,...g)
    poly(p[2],...a,...h,...g)
    poly(p[4],...a,...b,...h)
    poly(p[3],...b,...d,...h)
    poly(p[1],...h,...i,...f,...g)
    poly(p[2],...d,...e,...i,...h)
    poly(p[0],...i,...e,...f)
    line(p[4],1,...a,...h,...i)
    line(p[5],1,...a,...b,...d)
    if (r>4) twinkle(p,x-r*.57,y-r*.27,2)
  }
  function pearl(p,x,y,r) {
    oval(p[0],x,y,r+1)
    oval(p[2],x,y,r)
    oval(p[1],x+1,y+1,r-1)
    oval(p[3],x-1,y-1,r-1.6)
    oval(p[4],x-r*.34,y-r*.34,r*.42)
    oval(p[5],x-r*.32,y-r*.38,max(1,r*.2))
    arc(p[4],1,x,y,r-.7,r-.7,.04,.22)
  }
  function rock(p,x,y,r) {
    const facet=(index,...points)=>poly(p[index],...points.map((a,i)=>round((i%2 ? y : x) + a*r/10)))
    facet(0,-10,0,-6,-8,3,-10,9,-4,10,3,4,9,-5,9,-9,6)
    facet(1,-9,-1,-1,-5,8,-2,7,5,0,9,-8,4)
    facet(3,-9,-2,-6,-8,3,-10,7,-5,0,-3,-5,1)
    facet(2,-9,-2,-4,0,-3,6,-8,4)
    facet(2,0,-3,7,-5,9,-1,6,3,1,1)
    facet(4,-9,-2,-6,-8,1,-9,-4,-7)
    if (r>=6) {
      box(p[0], x-1,y+2,3,2)
      box(p[1], x-4,y-5,2,2)
      line(p[3],1,x+4,y-2,x+6,y-3)
    }
  }
  function zap(...p) {
    line(violet[1],5,...p)
    line(violet[3],3,...p)
    line(violet[5],1,...p)
  }
  const rings = (p,x,y,rx,ry) => {
    oval(p[0],x,y,rx,ry)
    arc(p[2],3,x,y,rx-1,ry-1)
    arc(p[4],1,x,y,rx-1,ry-1,.04,.42)
    arc(p[3],1,x,y,rx-1,ry-1,.52,.86)
    arc(p[1],1,x,y,rx-4,ry-3)
  }

  switch (id) {
    case 'bolt': {
      // A brass, four-point compass star with a tiny violet inlay.
      for (const [r,q,c] of [[21,7,gold[1]],[20,6,gold[3]],[15,4,gold[4]]]) {
        poly(c,23,24-r,23+q,24-q,23+r,24,23+q,24+q,23,24+r,23-q,24+q,23-r,24,23-q,24-q)
      }
      poly(gold[5],23,6,23,24,5,24,18,19)
      poly(gold[2],24,41,24,25,40,25,29,30)
      gem(violet,23,24,4)
      twinkle(gold,37,8,4); twinkle(gold,10,36,3)
      dust(gold,9,13,35,34,32,14)
      break
    }
    case 'dash': {
      for (let i=0;i<5;i++) line(cyan[i%3+1],2,2+i%3*3,14+i*5,25-i,12+i*5)
      for (const [x,p] of [[7,cyan],[22,mint]]) {
        poly(p[0],x,8,x+11,8,x+22,23,x+10,40,x,40,x+10,24)
        poly(p[2],x,7,x+11,7,x+22,22,x+10,37,x,37,x+10,22)
        poly(p[4],x,7,x+11,7,x+22,22,x+10,22)
        poly(p[3],x,37,x+10,22,x+16,22,x+6,37)
        line(p[5],2,x,7,x+9,7,x+19,20)
      }
      twinkle(mint,38,12,3); dust(cyan,8,30,17,42,18,5)
      break
    }
    case 'blink': {
      // Two spatial echoes dissolving into squares.
      for (const [x,y,r,c] of [[11,36,6,0],[20,28,8,1],[32,15,10,2]]) {
        poly(blue[c],x-r,y,x,y-r,x+r,y,x,y+r)
        poly(blue[c+1],x-r,y,x,y-r,x,y+r)
        poly(blue[c+2],x-r,y,x,y-r,x+r,y,x,y+2)
        line(blue[c+3],1,x-r,y,x,y-r,x+r,y)
      }
      poly(cyan[3],4,42,12,32,19,30,24,21,30,19,26,29,15,35)
      line(blue[5],2,13,34,21,29,26,21,31,18)
      twinkle(blue,32,15,5)
      dust(blue,12,16,6,24,12,22,32,34,39,26,36,39,20,7)
      break
    }
    case 'rewind': {
      arc(violet[0],6,24,24,17,17,.29,1.21)
      arc(violet[2],4,24,23,17,17,.29,1.21)
      arc(violet[4],2,24,22,17,17,.42,.99)
      poly(violet[1],10,31,25,29,24,44)
      poly(violet[3],10,31,22,28,22,42)
      line(violet[5],1,10,31,22,28)
      box(gold[1],17,14,15,3); box(gold[1],17,30,15,3)
      poly(blue[3],19,17,29,17,28,20,24,24,29,29,29,30,19,30,19,29,23,24,19,20)
      poly(gold[3],20,18,28,18,24,22)
      poly(gold[3],20,29,24,26,28,29)
      line(gold[4],1,17,14,31,14); line(gold[4],1,17,30,31,30)
      twinkle(violet,36,10,4); dust(gold,9,20,32,38,40,31)
      break
    }
    case 'leap': {
      // A rabbit mid-hop, leaving a mint impact ripple.
      arc(mint[1],3,21,37,17,5)
      arc(mint[3],2,21,36,17,5,.02,.66)
      for (const [x,y] of [[6,22],[16,18],[27,22]]) line(mint[3],2,x,y,19,37)
      oval(blue[4],14,22,5)
      oval(cyan[3],24,23,11,8)
      oval(mint[5],23,20,9,6)
      poly(cyan[4],29,14,16,6,15,3,20,3,31,10,25,3,30,3,36,11)
      line(pink[3],2,19,5,29,12)
      oval(mint[5],33,15,7,6)
      box(ink,35,13,2,3); box(pink[3],39,16,2,2)
      line(cyan[3],5,22,26,11,32); line(mint[5],3,23,25,11,31)
      line(mint[5],4,29,22,40,22)
      dust(mint,7,15,30,30,36,28,41,8)
      break
    }
    case 'rush': {
      for (const [x,y,r,p] of [[25,13,8,cyan],[35,22,9,mint],[22,34,7,cyan]]) {
        const sign = y===34 ? -1 : 1
        const base = y + (r-2)*sign
        line(p[1],5,6,base+2,x,base+1)
        arc(p[1],5,x,y+2,r-2,r-2,sign===1?-.61:-.25,sign===1?.25:.61)
        poly(p[3],2,base-3,x,base-2,x,base+2,10,base)
        arc(p[3],4,x,y,r-2,r-2,sign===1?-.61:-.25,sign===1?.25:.61)
        line(p[5],1,5,base-3,x,base-2)
        arc(p[5],1,x,y-1,r-2,r-2,-.44,.05)
      }
      dust(mint,9,9,35,34,14,38,37,9)
      break
    }
    case 'veil': {
      poly(violet[1],7,37,11,18,15,10,24,5,32,7,37,15,37,27,42,36,35,34,30,42,23,37,15,43,15,35)
      poly(violet[3],8,34,12,16,17,9,25,5,33,9,36,17,36,27,39,34,33,30,29,38,22,33,16,39,17,30)
      oval(violet[4],23,17,11,10)
      oval(violet[5],21,15,8,8)
      oval(violet[0],20,19,2,4); oval(violet[0],29,19,2,4)
      box(pink[3],14,23,4,2); box(pink[3],31,23,4,2)
      line(violet[5],2,12,20,11,27); line(violet[4],2,23,26,20,30)
      dust(violet,6,18,39,23,30,44,41,10,9,40,25,40)
      break
    }
    case 'recoil': {
      poly(fire[1],3,44,9,33,4,33,21,22,26,27,19,43,17,38)
      poly(fire[3],6,42,13,33,10,33,20,25,23,28,17,37,17,35)
      line(fire[5],3,12,36,21,27)
      poly(fire[1],9,26,11,20,25,15,32,22,29,36,21,40,22,29)
      poly(steel[2],13,22,25,10,35,6,43,4,41,14,37,23,25,34)
      poly(steel[4],13,22,26,9,37,11,17,27)
      poly(steel[5],14,22,26,9,32,10,16,25)
      poly(fire[2],27,9,34,6,43,4,41,14,38,20)
      line(fire[4],2,30,9,41,5)
      oval(steel[0],28,19,6); pearl(blue,28,19,4)
      line(gold[2],3,13,23,23,33); line(gold[4],1,14,22,24,32)
      dust(gold,6,17,32,38,8,10,40,29)
      break
    }
    case 'hook': {
      line(steel[0],8,29,12,37,29,35,36,28,40,19,40,11,34,10,26)
      line(steel[3],6,28,12,36,28,34,35,27,39,19,39,11,33,10,26)
      line(steel[5],2,28,13,35,29,32,34,24,37,18,36,12,31)
      poly(steel[2],4,29,10,13,20,26,11,24)
      poly(steel[4],4,29,10,13,12,24)
      line(steel[5],1,5,27,10,13)
      arc(gold[1],5,26,10,6); arc(gold[3],3,26,9,6)
      arc(gold[5],1,26,8,6,6,.47,.86)
      line(gold[1],5,25,20,35,15); line(gold[4],2,25,19,34,15)
      twinkle(gold,10,14,4); dust(gold,42,23,5,35,15,10,12,40)
      break
    }
    case 'swap': {
      for (const [s,p] of [[1,cyan],[-1,pink]]) {
        const points=(...v)=>v.map(n=>s===1?n:47-n)
        const shape=(c,...v)=>poly(c,...points(...v))
        shape(p[0],4,26,10,15,18,11,30,11,30,4,44,16,30,27,30,21,15,21)
        shape(p[2],4,25,10,15,18,11,30,11,30,4,43,15,31,24,31,19,15,19)
        shape(p[4],6,22,12,14,18,11,30,11,30,4,43,15,17,15)
        line(p[5],1,...points(12,14,18,11,30,11,30,4,42,14))
      }
      twinkle(violet,24,23,4); dust(cyan,9,8,4,14,19,6); dust(pink,38,39,42,33,25,41)
      break
    }
    case 'tether': {
      for (const [x,y] of [[15,32],[32,15]]) {
        const loop=(c,w,a,b)=>arc(c,w,x,y+a,13,7,b,1+b,-.79)
        loop(violet[0],7,1,0); loop(violet[2],5,0,0)
        loop(violet[3],3,-1,0)
        arc(violet[5],1,x-1,y-2,13,7,.38,.95,-.79)
        arc(pink[4],1,x,y,13,7,.09,.26,-.79)
      }
      line(ink,8,16,31,31,16); line(violet[2],6,16,31,31,16)
      line(violet[4],3,16,30,30,16); line(violet[5],1,16,29,29,16)
      twinkle(violet,39,9,4); dust(violet,8,13,16,9,13,17,34,36,29,39,39,30)
      break
    }
    case 'repulse': {
      arc(gold[0],5,24,24,13); arc(gold[3],3,24,23,13)
      arc(gold[5],1,24,22,13)
      for (let a=0;a<tau;a+=Math.PI/2) {
        const arrow=(c,...v)=>{
          const p=[]
          for(let i=0;i<v.length;i+=2) p.push(round(24+v[i]*cos(a)-v[i+1]*sin(a)),round(24+v[i]*sin(a)+v[i+1]*cos(a)))
          poly(c,...p)
        }
        arrow(gold[1],6,0,14,-3,14,-7,22,0,14,7,14,3)
        arrow(gold[3],6,0,15,-3,15,-6,22,0,15,5,15,2)
        arrow(gold[5],6,0,15,-3,15,-6,22,0)
      }
      twinkle(gold,24,24,7); dust(fire,8,9,36,9,15,14,39,38,10,36,35,34)
      break
    }
    case 'vortex': {
      // Receding bands of water turn back underneath the lip of the whirlpool.
      poly(cyan[0],3,18,9,11,20,6,34,7,44,15,43,23,37,27,37,32,27,38,20,43,16,42,18,38,8,29)
      for (const [x,y,r,d] of [[23,38,6,3],[24,33,11,5],[23,27,16,7],[24,19,20,10]]) {
        oval(cyan[1],x,y+2,r,d)
        oval(cyan[2],x,y,r,d)
        oval(cyan[0],x-1,y+1,r*.69,d*.64)
        arc(cyan[3],3,x,y,r-1,d,.46,.98,.08)
        arc(cyan[4],2,x,y,r-1,d,.58,.84,.08)
        arc(cyan[2],2,x,y+1,r-4,d*.54,.64,1.14,-.27)
        arc(cyan[3],2,x,y,r,d,.06,.36,-.17)
      }
      poly(cyan[1],5,15,9,20,17,21,24,20,15,24,22,26,31,26,24,30,13,28,7,24)
      poly(cyan[4],3,18,6,18,7,21,15,23,20,23,13,25,7,24)
      poly(cyan[4],26,10,30,5,34,5,36,8,39,8,43,13,45,16,44,21,41,17,37,17,34,13)
      line(cyan[5],3,27,9,31,6,34,6,36,9,39,9,43,14)
      line(cyan[3],2,10,19,16,16,23,15,28,16,30,18,26,20,20,20)
      line(cyan[4],1,13,17,18,15,23,15)
      line(cyan[2],1,20,20,24,18)
      line(cyan[5],1,25,11,20,11,17,13,12,13)
      line(cyan[5],2,4,17,6,21,11,23)
      line(cyan[4],2,14,29,20,31,28,30)
      line(cyan[5],1,27,36,30,35,34,32)
      rock(stone,8,32,4); rock(stone,38,29,4)
      dust(cyan,10,11,5,10,17,5,40,37,13,38,32,41)
      break
    }
    case 'rootfield': {
      for (const s of [1,-1]) {
        const points=(...v)=>v.map((n,i)=>i%2===1||s===1?n:47-n)
        poly(lime[0],...points(21,44,9,38,9,29,3,22,5,12,8,18,16,23,13,32,23,36))
        poly(lime[2],...points(21,42,9,37,10,28,4,20,5,14,8,20,14,23,12,32,23,37))
        poly(lime[4],...points(10,30,4,20,5,14,7,21,12,24))
        poly(lime[3],...points(10,28,15,11,21,8,18,15,21,23,15,18))
        line(lime[4],1,...points(9,35,19,39))
      }
      poly(stone[1],20,43,25,29,21,20,28,9,28,17,34,13,29,23,31,29,24,43)
      line(stone[3],2,20,42,26,29,22,20,27,12)
      poly(lime[3],25,30,29,23,36,22,32,27)
      poly(lime[4],25,28,21,21,14,20,17,25)
      gem(lime,25,9,6)
      dust(lime,7,8,38,10,40,26,34,39)
      break
    }
    case 'mute': {
      // Enchanted bell sealed by a red sash.
      arc(gold[2],3,22,8,4)
      oval(gold[2],22,37,5)
      poly(violet[0],5,36,11,27,12,17,17,11,23,9,31,13,34,18,35,27,40,35)
      poly(violet[2],7,34,12,27,13,16,19,10,25,10,31,15,33,27,38,34)
      poly(violet[4],9,33,14,24,15,17,20,12,24,12,20,18,19,27,16,33)
      line(gold[2],4,6,35,39,35); line(gold[4],1,6,34,39,34)
      line(ink,8,7,39,40,6); line(pink[1],6,7,39,40,6)
      line(pink[3],4,7,38,39,6); line(pink[5],1,6,37,38,5)
      dust(violet,6,15,37,23,30,5,39,41)
      break
    }
    case 'fireball': {
      poly(fire[1],7,35,5,25,10,18,10,23,17,14,15,8,25,14,25,3,32,9,36,19,39,14,42,24,39,34,32,41,18,43)
      poly(fire[2],8,30,14,19,14,24,20,16,18,11,27,18,26,6,32,13,34,23,39,18,40,26,33,38,21,43,13,39)
      poly(fire[3],11,32,20,20,20,25,27,20,29,12,33,23,31,29,37,25,35,35,28,40,19,41)
      oval(fire[4],23,31,10); oval(fire[5],22,30,7)
      twinkle(gold,21,29,5)
      dust(fire,8,11,37,5,16,4,39,39,6,41,4,20)
      break
    }
    case 'scatter': {
      // A wand firing exactly seven sparks, alternating long and short shots.
      const fan = [[6,13],[15,17],[15,6],[24,12],[31,6],[32,20],[41,13]]
      for (const [x,y] of fan) line(fire[1],2,14,34,x,y)
      for (const [x,y] of fan) {
        line(fire[3],1,14,34,x,y)
        line(gold[4],1,round((x+14)/2),round((y+34)/2),x,y)
      }
      for (const [x,y] of fan) twinkle(gold,x,y,4)
      line(stone[0],7,6,42,15,33)
      line(stone[2],5,6,42,15,33)
      line(stone[4],1,5,41,14,32)
      poly(gold[1],7,33,7,27,11,29,15,25,20,31,24,33,19,38,12,38)
      line(gold[3],3,7,30,9,34,15,38,21,35)
      line(gold[4],1,8,29,10,33,15,36,20,34)
      gem(cyan,15,31,5)
      dust(gold,32,29,39,24,27,35,4,23)
      break
    }
    case 'ray': {
      for(const [x,y,r] of [[30,16,13],[15,31,9]]) {
        arc(cyan[0],5,x,y,r,r*.49,0,1,.76)
        arc(cyan[3],3,x,y,r,r*.49,0,1,.76)
        arc(cyan[5],1,x,y-1,r,r*.49,0,1,.76)
      }
      poly(blue[2],3,45,11,30,41,6,17,37)
      poly(cyan[3],4,44,12,31,44,3,16,36)
      line(cyan[5],3,7,41,42,5)
      twinkle(cyan,31,16,6)
      dust(blue,10,14,15,8,8,21,35,35,26,38,32,41)
      break
    }
    case 'chain': {
      zap(9,32,14,27,13,23,17,23,15,18,21,17,24,10)
      zap(25,11,24,17,31,18,29,23,35,23,34,28,39,31)
      zap(9,34,16,31,18,35,25,32,25,36,32,33,37,34)
      for (const [x,y] of [[24,10],[9,34],[38,34]]) {
        gem(violet,x,y,7)
        arc(violet[4],1,x,y,8,3,.04,.48,-.4)
        twinkle(violet,x+3,y-3,3)
      }
      dust(violet,7,17,11,9,6,24,40,14,35,9,41,22,22,42,29,40,19,28)
      break
    }
    case 'boomerang': {
      arc(cyan[1],3,22,24,19,18,.03,.53,-.42)
      arc(cyan[4],1,22,22,19,18,.03,.53,-.42)
      arc(cyan[3],1,24,20,19,17,.6,.95)
      poly(cyan[0],5,33,9,25,22,10,28,10,33,14,39,35,34,38,24,22,9,37)
      poly(cyan[2],4,32,19,11,24,8,30,11,38,33,34,36,24,19,8,35)
      poly(cyan[4],4,32,19,11,24,8,30,11,24,15,8,35)
      line(cyan[5],2,6,30,20,11,24,8)
      line(gold[2],4,12,21,17,25); line(gold[4],2,12,20,17,24)
      line(gold[2],4,29,25,34,22); line(gold[4],2,29,24,34,21)
      gem(gold,24,14,5)
      dust(cyan,6,16,19,33,34,40,42,19)
      break
    }
    case 'rock': {
      for (let i=0;i<4;i++) line(gold[i+1],2,3+3*i,16+6*i,19+3*i,11+6*i)
      rock(stone,27,23,17)
      poly(stone[1],24,12,23,19,31,19,25,29,28,21,20,20)
      line(gold[3],1,22,16,21,19,30,20,27,25)
      rock(stone,8,34,5); rock(stone,10,10,4); rock(stone,38,39,4)
      dust(gold,6,24,18,39,13,42,37,8)
      break
    }
    case 'frost': {
      poly(blue[1],4,43,15,16,24,13,34,4,42,6,44,14,34,24,32,31)
      poly(blue[3],4,43,15,16,25,12,34,4,42,6,33,18)
      poly(cyan[4],4,43,16,17,25,12,33,6,30,14,18,26)
      poly(blue[2],4,43,34,18,42,9,39,19,32,26,32,30)
      poly(cyan[5],4,43,19,24,32,14)
      line(blue[4],1,4,43,29,28,34,20)
      gem(blue,33,14,7)
      twinkle(cyan,33,14,5)
      dust(cyan,11,10,6,19,7,29,36,35,24,36,31,42)
      break
    }
    case 'dart': {
      poly(lime[2],8,34,7,23,20,12,19,25,29,25,29,29,19,40)
      poly(lime[4],9,34,7,23,19,13,12,27)
      poly(lime[3],12,36,25,29,35,31,22,40)
      poly(steel[3],10,35,22,21,43,4,28,26,13,39)
      poly(steel[5],10,35,23,21,43,4)
      line(lime[1],5,17,23,24,30); line(lime[4],2,18,22,25,29)
      gem(lime,15,32,6)
      for(const [x,y] of [[6,40],[34,21],[33,40]]) {
        poly(lime[3],x,y-6,x-3,y,x+3,y)
        pearl(lime,x,y,3)
      }
      dust(lime,9,12,39,29,27,10,40,12)
      break
    }
    case 'ricochet': {
      line(pink[0],6,4,31,18,10,28,34,39,19)
      line(pink[2],4,4,30,18,9,28,33,39,18)
      line(pink[5],1,4,29,18,8,28,32,39,17)
      for(const [x,y] of [[18,6],[28,38]]) {
        line(violet[2],4,x-7,y+2,x+7,y+2)
        line(violet[4],2,x-7,y,x+7,y)
        twinkle(gold,x,y,4)
      }
      pearl(pink,37,16,8)
      twinkle(pink,34,13,3)
      dust(pink,11,20,8,38,34,31,18,31)
      break
    }
    case 'ice': {
      poly(blue[1],3,25,10,16,30,11,44,21,44,29,30,38,10,36,3,31)
      poly(blue[2],4,25,10,22,10,34,4,30)
      poly(blue[3],12,23,29,31,29,36,12,34)
      poly(blue[4],3,25,10,16,30,11,44,21,30,32,10,30)
      poly(blue[3],8,25,15,19,29,15,40,21,29,29,12,28)
      poly(blue[5],10,23,19,17,28,15,15,24)
      line(blue[5],1,21,26,34,17); line(blue[5],2,26,26,35,20)
      for (const [x,y,r] of [[10,13,5],[18,10,7],[24,14,4]]) gem(blue,x,y,r)
      twinkle(blue,39,22,4)
      dust(cyan,36,10,41,33,27,42,10,40)
      break
    }
    case 'geyser': {
      rings(fire,23,37,20,7)
      poly(fire[1],9,37,14,31,12,18,18,23,18,11,15,5,21,7,24,16,29,4,32,10,29,22,39,14,34,26,37,37)
      poly(fire[2],10,36,17,32,14,20,20,25,20,12,18,7,25,22,30,7,28,26,37,17,31,32,35,37,21,40)
      poly(fire[3],13,36,19,31,17,24,22,27,21,18,24,25,28,14,26,30,33,23,29,33,32,37,22,40)
      poly(fire[5],17,36,20,34,21,27,24,31,27,24,27,35,31,37,21,38)
      rock(stone,8,24,4); rock(stone,36,8,3); rock(stone,40,29,4)
      dust(gold,8,11,12,15,25,6,40,17)
      break
    }
    case 'mine': {
      for (let i=0;i<8;i++) {
        const a=tau*i/8,x=24+14*cos(a),y=25+14*sin(a)
        line(steel[0],8,x,y,24+19*cos(a),25+19*sin(a))
        line(steel[3],5,x,y-1,24+19*cos(a),24+19*sin(a))
        line(pink[3],3,x,y-1,24+19*cos(a),24+19*sin(a))
      }
      pearl(steel,24,25,15)
      oval(steel[0],24,24,13)
      arc(steel[2],3,24,24,12)
      arc(pink[2],2,24,24,10)
      pearl(pink,24,24,7)
      box(pink[5],21,21,5,3)
      dust(pink,6,8,9,38,38,9,42,36)
      break
    }
    case 'bomb': {
      line(stone[1],4,27,15,31,6,36,5,40,9)
      line(gold[3],1,27,14,31,5,36,4,40,8)
      twinkle(fire,40,9,6)
      line(steel[2],6,22,10,33,15); line(steel[4],2,22,9,33,14)
      pearl(steel,21,28,16)
      oval(steel[0],21,28,14)
      arc(fire[2],3,21,28,12); arc(gold[4],1,21,28,12,12,.46,.88)
      for(let i=0;i<12;i++) {
        const a=i*tau/12
        box(gold[3],20+9*cos(a),27+9*sin(a),2,2)
      }
      line(gold[3],3,21,20,21,28,27,25)
      line(gold[5],1,21,20,21,28,27,25)
      oval(fire[3],21,28,2)
      dust(gold,9,8,38,19,40,34,35,41)
      break
    }
    case 'trail': {
      // Two offset burning footprints.
      for (const [x,y,k] of [[13,30,1],[32,22,-1]]) {
        const flame=(c,...p)=>poly(c,...p.map((v,i)=>i%2 ? y+v : x+k*v))
        flame(fire[1],-3,13,-8,3,-8,-11,-4,-7,-5,-19,1,-11,5,-18,5,-8,9,-11,7,6,3,13)
        flame(fire[2],-3,11,-7,3,-7,-9,-3,-5,-4,-16,1,-8,4,-14,4,-5,7,-8,6,4,3,11)
        flame(fire[4],-2,10,-6,3,-3,-9,0,-4,4,-8,5,3,2,10)
        oval(stone[1],x,y-1,4,6); oval(stone[1],x+k,y+9,3)
        line(fire[3],1,x-3,y-2,x+3,y-2)
        line(fire[3],1,x-3,y+1,x+3,y+1)
      }
      dust(gold,9,7,20,9,6,15,38,39,29,41,39,32)
      break
    }
    case 'portal': {
      arc(violet[1],3,24,28,19,12,.01,.46)
      for (const [x,y,p] of [[33,18,violet],[15,30,pink]]) {
        rings(p,x,y,12,14)
        oval(ink,x,y,8,10)
        arc(p[2],2,x,y,7,8,.08,.92,.3)
        arc(p[4],2,x,y+1,4,6,.49,1.31,-.4)
        arc(p[4],1,x,y,11,13,.44,.84)
        twinkle(p,x+7,y-10,3)
        twinkle(p,x-7,y+10,2)
      }
      dust(violet,9,10,17,5,5,17,35,38,42,34,28,41)
      break
    }
    case 'aegis': {
      oval(mint[0],23,24,19)
      arc(mint[2],4,23,24,18)
      arc(mint[4],2,23,23,18,18,.48,.86)
      arc(cyan[3],2,23,24,15,15,.03,.35)
      arc(mint[5],2,23,24,15,15,.56,.67)
      poly(mint[1],12,19,23,13,34,19,32,29,23,37,14,29)
      poly(mint[3],12,18,23,13,34,18,31,28,23,35,15,28)
      poly(mint[4],12,18,23,13,23,35,15,28)
      poly(mint[1],16,20,23,17,30,20,28,27,23,32,18,27)
      poly(mint[2],16,20,23,17,23,32,18,27)
      twinkle(mint,23,23,5); twinkle(mint,36,11,4)
      dust(mint,7,8,42,30,11,37,36,40)
      break
    }
    case 'heal': {
      for(const x of [15,23,30]) line(mint[4],2,x,15,x-2,12,x+1,8,x+1,5)
      arc(gold[2],5,36,25,8,7)
      arc(gold[4],2,36,24,8,6)
      oval(steel[2],22,38,18,5); oval(steel[4],22,37,18,4)
      poly(mint[1],5,20,36,20,33,32,27,38,15,38,9,32)
      poly(mint[3],6,21,31,21,29,31,24,36,15,36,9,31)
      oval(gold[3],21,20,16,5); oval(mint[0],21,20,13,3)
      oval(mint[2],21,21,11,2)
      poly(lime[3],24,21,27,13,40,8,35,16)
      line(lime[1],1,24,21,36,12)
      box(mint[5],18,24,4,11); box(mint[5],15,27,10,4)
      dust(mint,6,11,36,4,38,35,8,33)
      break
    }
    case 'mirror': {
      poly(gold[1],5,41,15,26,22,32,10,45)
      line(gold[3],4,7,41,17,30)
      gem(violet,8,41,4)
      for(const [w,p] of [[6,gold[1]],[4,gold[3]],[1,gold[5]]]) arc(p,w,27,20,12,17,0,1,.65)
      poly(blue[2],14,24,17,16,25,7,32,7,37,11,37,19,32,27,24,33,18,33,14,30)
      poly(blue[4],14,23,17,16,25,7,32,7,35,10,15,28)
      poly(blue[3],20,32,36,12,37,19,25,31)
      line(blue[5],2,16,22,29,8); line(blue[5],1,22,28,35,13)
      twinkle(blue,34,11,5); dust(gold,10,10,6,21,12,30,38,36)
      break
    }

    case 'blackhole': {
      // An edge-on accretion disc. Its outer arc passes behind the event
      // horizon; the foreground arc and lensing halo catch the hot inner rim.
      const orbit=(c,w,r,h,a=0,b=1)=>arc(c,w,24,24,r,h,a,b,-.38)
      orbit(violet[1],3,22,9)
      orbit(violet[3],1,22,9,.48,.95)
      orbit(pink[2],4,21,6,.49,1)
      orbit(gold[3],1,21,5,.51,1)
      oval(violet[1],24,24,17)
      oval(violet[2],24,24,15)
      arc(violet[4],3,24,24,13)
      arc(violet[5],1,24,24,12)
      arc(pink[3],2,24,24,14,14,.62,.9)
      oval('#060519',24,24,11)
      arc(violet[0],1,24,24,9,9,.55,.72)
      orbit(violet[2],6,21,6,0,.5)
      orbit(pink[3],4,21,5,0,.5)
      orbit(gold[4],2,21,4,0,.5)
      orbit(violet[5],1,20,4,.03,.48)
      orbit(violet[3],2,22,9,.04,.45)
      orbit(violet[4],1,22,10,.17,.4)
      twinkle(violet,37,23,4); twinkle(pink,11,33,3)
      dust(violet,8,12,15,6,26,4,39,37,29,42,7,21)
      break
    }
    case 'meteor': {
      poly(fire[0],3,31,8,17,18,10,16,16,32,3,28,13,45,2,40,16,44,12,37,29,23,41,10,43)
      poly(fire[2],4,30,10,17,16,13,13,20,31,4,26,16,44,3,37,20,42,16,35,29,20,42,8,40)
      poly(fire[3],6,30,15,17,17,20,27,9,23,18,42,5,33,24,39,19,31,30,22,36)
      poly(fire[4],12,28,21,20,26,19,39,9,29,26,36,23,28,33,16,37)
      poly(fire[5],13,28,21,22,33,15,26,25,29,26,23,32)
      oval(fire[2],17,31,14); oval(fire[4],17,31,13)
      rock(stone,17,31,12)
      poly(stone[0],8,30,14,25,23,24,17,28,23,30,16,33,16,38,10,36)
      line(fire[2],3,19,21,16,28,21,30,18,35,20,40)
      line(fire[4],1,19,21,16,28,21,30,18,35,20,40)
      line(fire[3],2,7,35,12,31,16,32)
      line(fire[4],1,6,35,12,31,17,32)
      twinkle(gold,22,22,3); dust(fire,8,11,23,6,11,5,38,36,31,39,31,33)
      break
    }
    case 'swarm': {
      for(const [x,y,r] of [[8,18,3],[16,8,3],[27,6,4],[40,9,3],[41,22,4],[36,33,4],[23,40,4],[9,36,3]]) {
        line(violet[2],2,24,24,x,y)
        twinkle(gold,x,y,r)
      }
      poly(gold[1],23,9,28,19,39,21,31,28,33,38,23,33,13,38,15,28,7,21,18,19)
      poly(gold[3],23,9,28,19,38,21,30,27,32,36,23,31,15,36,16,27,8,21,18,19)
      poly(gold[4],23,9,23,24,8,21,18,19)
      poly(gold[2],23,24,38,21,30,27,32,36)
      twinkle(gold,23,24,7)
      break
    }
    case 'tempest': {
      for(const [x,y,r] of [[12,18,9],[22,14,11],[32,17,9],[39,20,6],[24,19,9]]) {
        oval(blue[0],x,y,r)
        oval(blue[1],x,y-1,r-1)
        oval(blue[2],x-1,y-3,r-3)
        arc(blue[4],2,x-1,y-2,r-2,r-2,.55,.78)
      }
      for(const [x,y] of [[6,30],[34,30],[12,37],[38,37]]) line(cyan[3],2,x,y,x-3,y+5)
      poly(gold[1],23,16,35,16,27,26,34,26,15,45,21,32,13,32)
      poly(gold[3],23,16,33,16,25,27,32,27,16,43,22,30,14,30)
      poly(gold[5],23,16,28,16,22,26,14,30)
      line(gold[4],2,23,30,28,28,18,40)
      twinkle(blue,13,10,3); dust(blue,38,7,10,25,26,41)
      break
    }
    case 'quake': {
      for(const k of [-1,1]) {
        const points=(...p)=>p.map((n,i)=>i%2?n:24+n*k)
        poly(stone[0],...points(3,43,4,32,1,25,9,17,21,22,20,34))
        poly(stone[2],...points(4,40,5,31,2,25,20,22,20,29,12,31,11,37))
        poly(stone[3],...points(2,25,9,17,21,21,15,26,7,28))
        line(stone[5],1,...points(2,25,8,28,15,26,20,22))
        line(fire[3],3,...points(3,41,5,31,1,25,7,19))
        line(fire[4],1,...points(3,41,5,31,1,25,7,19))
      }
      rock(stone,10,11,5); rock(stone,37,12,4); rock(stone,24,7,4)
      line(fire[3],2,23,28,22,14); twinkle(gold,23,22,6)
      dust(gold,6,39,16,6,4,15,39,39,29,13,42,18)
      break
    }
    case 'sanctuary': {
      oval(mint[0],24,24,20)
      arc(mint[2],4,24,25,19,20,.43,1.08)
      arc(mint[5],1,24,24,20,20,.46,.99)
      arc(mint[3],2,24,25,16,16,.47,.86)
      rings(mint,24,36,21,7)
      for (const [x,y,p] of [[13,23,cyan],[35,23,cyan],[24,16,mint]]) {
        box(p[1],x-5,y,11,38-y); box(p[3],x-5,y,7,37-y)
        box(p[4],x-5,y,2,37-y)
        box(gold[1],x-6,y,13,3); box(gold[4],x-6,y,13,1)
        for(let i=-6;i<=4;i+=5)box(gold[3],x+i,y-3,3,3)
        box(p[0],x-1,y+5,3,5)
      }
      oval(mint[0],24,32,4); box(mint[0],20,32,9,6)
      twinkle(gold,24,8,5); dust(mint,7,11,37,8,41,17,40,36)
      break
    }
    case 'juggernaut': {
      // Horned, flame-lit helm.
      for (const k of [1,-1]) {
        const points=(...p)=>p.map((n,i)=>i%2?n:23+n*k)
        poly(gold[1],...points(7,24,16,22,22,15,21,3,17,12,8,16))
        poly(gold[3],...points(8,21,15,20,21,14,21,3,17,12,8,16))
        line(gold[5],1,...points(12,16,17,13,21,4))
        poly(fire[0],...points(0,6,9,10,14,18,14,34,4,43,0,38))
        poly(fire[2],...points(0,6,9,10,13,18,13,32,5,39,0,36))
        poly(fire[3],...points(0,7,8,11,12,19,3,15))
        poly(ink,...points(0,27,12,21,10,28,5,30,6,39,0,35))
        line(fire[4],2,...points(3,27,10,24))
        line(gold[3],2,...points(12,19,1,24))
      }
      poly(gold[2],20,13,23,5,26,13,23,41)
      line(gold[4],1,23,6,23,37)
      gem(fire,23,17,5); dust(fire,6,31,9,40,18,5,42,29,39,37,31,6)
      break
    }
    case 'solar': {
      for(let i=0;i<12;i++){
        const a=tau*i/12
        line(gold[2],3,16+8*cos(a),31+8*sin(a),16+14*cos(a),31+14*sin(a))
      }
      oval(fire[1],16,31,12)
      oval(fire[3],16,31,10)
      oval(gold[4],16,31,8)
      poly(fire[2],11,27,37,2,39,8,45,10,21,36)
      poly(gold[3],12,28,37,3,38,9,44,10,20,35)
      line(gold[4],7,16,31,38,9)
      line(gold[5],4,16,31,40,7)
      twinkle(gold,16,31,9)
      arc(gold[4],2,28,19,14,6,0,1,.75)
      arc(gold[5],1,28,18,14,6,.03,.45,.75)
      dust(gold,9,11,21,7,5,17,36,35,41,27,39,40)
      break
    }
    case 'shuffle': {
      for (const [x,y,from,p] of [[23,9,.8,violet],[37,32,.12,cyan],[10,32,.45,pink]]) {
        arc(p[1],6,24,24,16,16,from,from+.24)
        arc(p[3],4,24,23,16,16,from,from+.24)
        arc(p[5],1,24,22,16,16,from,from+.24)
        gem(p,x,y,7)
      }
      poly(violet[4],38,25,30,16,44,14)
      poly(cyan[4],17,39,29,34,29,45)
      poly(pink[4],15,11,12,23,3,16)
      twinkle(gold,24,25,6)
      dust(violet,37,7,9,7,17,19,17,43)
      break
    }
    case 'blizzard': {
      for (let i=0;i<6;i++) {
        const a=tau*i/6+Math.PI/6
        const at=(u,v=0)=>[round(23+u*cos(a)-v*sin(a)),round(23+u*sin(a)+v*cos(a))]
        for (const [w,c] of [[5,blue[1]],[3,blue[3]],[1,blue[5]]]) {
          line(c,w,...at(0),...at(20))
          line(c,w,...at(16,6),...at(11),...at(16,-6))
        }
        gem(cyan,...at(21),2)
      }
      gem(blue,23,23,9); twinkle(cyan,23,23,6)
      dust(cyan,6,6,36,5,42,20,40,41,6,40,3,27)
      break
    }
    default: return false
  }

  // A single-texel outline around the union of the layers, then one draw per
  // horizontal color run. This stays sharp even on a scaled canvas context.
  const colorAt = i => grid[i] || ((grid[i-1] || grid[i+1] || grid[i-48] || grid[i+48]) && ink)
  for (let y=0;y<48;y++) {
    for (let x=0;x<48;) {
      const i=y*48+x, color=colorAt(i)
      let end=x+1
      while (end<48 && colorAt(y*48+end)===color) end++
      if (color) {
        ctx.fillStyle=color
        ctx.fillRect(x,y,end-x,1)
      }
      x=end
    }
  }
  return true
}
