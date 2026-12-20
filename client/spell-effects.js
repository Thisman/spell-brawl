import {clips} from './spell-clips.js';
import {
  tile, frames, clipStart, FIRE, STAR, FLASH, HEAL, BOULDER, SHAPE, BLOCK, BALL, BUBBLE, RING, ARC, SHARD,
  singularity, fallingRock, nova, Scars
} from './pixel-fx.js';

const TAU = Math.PI * 2;
const {sin, cos, sqrt, min, max, hypot, floor} = Math;
const clamp = t => max(0, min(1, t));
const fract = t => t - floor(t);
const noise = i => fract(sin(i * 189.175) * 18329.34);
const white = '#fffce1', dark = '#251442', gold = '#ffd158', cyan = '#94faff';

const fps = 15;
const lifetimes = {cast:.23, jump:.32, hit:.32, death:1.04, blink:.55, beam:.26, burst:.59, heal:.48};
const impacts = {chain:clips.shock, frost:clips.frost, dart:clips.poison};
const explosions = {
  meteor:clips.eruption, geyser:clips.eruption, bomb:clips.bomb, mine:clips.bomb,
  fireball:clips.blast, mirror:clips.frost
};
const warnings = new Set(['geyser','meteor','bomb','quake']);

// WebGL and software use the same timeline and camera-facing sprites.
// Only gameplay footprints and terrain decals belong on the ground plane.
export class SpellEffects {
  constructor() {
    this.scars = new Scars();
    this.players = new Map();
    this.events = [];
    this.clock = 0;
    this.serial = 0;
  }
  dispose() {
    this.scars.marks.clear();
    this.events.length = 0;
    this.players.clear();
  }
  push(events) {
    for (const e of events || []) {
      if(e.kind==='burst'&&e.spell==='meteor')this.scars.track(this.clock,e,5);
      let life = lifetimes[e.kind];
      if (e.kind==='burst') {
        if (explosions[e.spell]) life=explosions[e.spell].count/fps;
        if (e.spell==='blackhole') life=.78;
        if (e.spell==='tempest') life=.48;
      }
      if (e.kind==='hit' && impacts[e.spell]) life=e.spell==='dart'?.85:.46;
      if (!life || (e.kind === 'heal' && e.amount < 2)) continue;
      this.events.push({e,life,at:this.clock,seed:++this.serial});
    }
    // A resumed background tab may deliver several snapshots in a single frame.
    if (this.events.length > 100) this.events.splice(0,this.events.length-100);
  }
  update(dt,state) {
    this.clock += min(.15,dt);
    this.begin(state);
    this.players.clear();
    for (const p of state.players) this.players.set(p.id,p);
    this.scars.render(this,state.zones || []);
    for (const z of state.zones || []) this.zone(z);
    for (const s of state.shots || []) this.shot(s);
    for (const p of state.players) if (p.alive) this.status(p);
    let count = 0;
    for (const a of this.events) {
      const t = (this.clock - a.at) / a.life;
      if (t >= 1) continue;
      this.event(a.e,t,a.seed);
      this.events[count++] = a;
    }
    this.events.length = count;
    this.end();
  }

  clip(art,index,x,y,z,size,alpha=1) {
    const cell=art.start+min(art.count-1,max(0,floor(index)));
    const side=size*tile/art.size;
    this.sprite(clipStart+floor(cell/frames),cell%frames,x,y,z,side,side,alpha);
  }
  mote(x,y,z,size,c,a) {
    this.sprite(SHAPE,BLOCK,x,y,z,size,size,a,c);
  }
  // Both ends stay attached to their moving targets. Travelling beads show pull direction.
  tether(x,y,z,bx,by,bz,c,hook) {
    const n = min(36,Math.ceil(hypot(bx-x,by-y,bz-z)*1.6));
    this.line(x,y,z,bx,by,bz,hook ? .044 : .025,hook ? dark : c,.97);
    for (let i=0;i<n;i++) {
      const k = fract((i-this.clock*3)/n), s = hook ? .079 : .056;
      this.sprite(SHAPE,BALL,x+(bx-x)*k,y+(by-y)*k,z+(bz-z)*k,s*2,s*2,.96,i%3 ? c : white);
    }
  }
  bolt(x,y,z,bx,by,bz,c,amp,alpha,seed) {
    let px=x, py=y, pz=z;
    const n = min(18,Math.ceil(hypot(x-bx,y-by,z-bz)*1.45));
    for (let i=1;i<=n;i++) {
      const k = i/n, m = i===n ? 0 : amp;
      const ex=x+k*(bx-x)+(noise(seed+i)-.5)*m;
      const ey=y+k*(by-y)+(noise(seed-i)-.5)*m;
      const ez=z+k*(bz-z)+(noise(seed+i+77)-.5)*m;
      const steps=min(13,Math.ceil(hypot(ex-px,ey-py,ez-pz)*8));
      for(let j=0;j<steps;j++){
        const snap=v=>Math.round(v*8)*.125;
        this.mote(snap(px+(ex-px)*j/steps),snap(py+(ey-py)*j/steps),snap(pz+(ez-pz)*j/steps),.179,white,alpha);
      }
      // The dark edge keeps the discharge legible over the arena's gold inlay.
      this.line(px,py,pz,ex,ey,ez,.184,'#55279d',min(1,alpha*1.9));
      this.line(px,py,pz,ex,ey,ez,.124,c,min(1,alpha*1.72));
      px=ex; py=ey; pz=ez;
    }
  }
  shot(s) {
    const {x,y,z,kind,vx,vz,color:c} = s;
    const r = max(.175,min(1.28,s.r)), speed = hypot(vx,vz) || 1;
    const u=vx/speed,v=vz/speed,t=this.clock+s.id;
    if(!this.software)this.ground(x,.055,z,r*1.17,dark,.24,.05,1);
    if (kind === 'hook') {
      const p = this.players.get(s.owner);
      if (p) this.tether(x,y,z,p.x,p.y+.91,p.z,c,true);
      this.line(x-u*.5,y,z-v*.5,x+u*.44,y,z+v*.44,.085,c);
      for (const side of [-.4,.4]) {
        this.line(x+u*.44,y,z+v*.44,x-u*.24+v*side,y,z-v*.24-u*side,.125,white,1,true);
      }
    } else if (kind === 'boomerang') {
      const a = t*22;
      for (let i=0;i<2;i++) {
        const angle = a+i*2.15;
        this.line(x,y,z,x+cos(angle)*.76,y,z+sin(angle)*.76,.14,c,1,true);
      }
      this.sprite(SHAPE,ARC,x,y,z,1.42,.78,.82,c);
    } else if (kind === 'boulder') {
      this.sprite(BOULDER,floor(t*12),x,y,z,2*r,2*r,1);
      this.sprite(SHAPE,ARC,x,y,z,r*2.25,r*2.25,.84,c);
      this.glow(x-u*r,y,z-v*r,r*1.21,c,.49);
      return;
    } else if (kind === 'rocket' || kind === 'dart' || kind === 'frost') {
      this.line(x-u*r*2,y,z-v*r*2,x+u*r*2,y,z+v*r*2,r*.91,c,1,true);
      this.line(x,y,z,x+u*r*2.3,y,z+v*r*2.3,r*.48,white,1,true);
      this.sprite(SHAPE,kind==='rocket'?BALL:SHARD,x,y,z,r*1.56,r*1.56,1,kind==='rocket'?'#ffb747':c);
    } else {
      if(kind==='bolt'||kind==='swarm'||kind==='scatter'){
        const diameter=r*(kind==='swarm'?4.4:3.47);
        this.sprite(STAR,floor(t*12),x,y,z,diameter,diameter,1);
      }else if(kind==='fireball'){
        this.sprite(FIRE,floor(t*12),x,y+.16,z,r*3.4,r*3.8,1);
      }else this.sprite(SHAPE,BALL,x,y,z,2*r,2*r,.98,c);
      if (kind === 'swarm') {
        for (let i=0;i<5;i++) {
          const a=t*7+i*TAU/5;
          this.line(x,y,z,x+r*2.35*cos(a),y,z+r*2.35*sin(a),r*.62,gold,1,true);
        }
      } else if (kind === 'orb' || kind === 'ricochet') {
        this.sprite(SHAPE,ARC,x,y,z,r*3.2,r*3.2,.96,c);
        this.sprite(SHAPE,BUBBLE,x,y,z,r*2.76,r*2.76,.77,c);
      }
    }
    const length = max(.6,min(2.35,speed*.061));
    for(let i=1;i<=7;i++){
      const d=(i/7)*length,s=(1.03-i*.11)*r;
      this.mote(x-u*d,y,z-v*d,s*1.55,i===1?white:c,1-i*.11);
    }
    this.glow(x,y,z,r*3.1,c,.61);
    this.glow(x,y,z,r*1.28,white,.62);
    for (let i=0;i<5;i++) {
      const k=fract(t*4.8+i/5), spread = k*r*1.32, h = r*(1-k)*.38;
      this.mote(x-u*k*length+v*spread*sin(i*7),y+spread*cos(i*4),z-v*k*length-u*spread*sin(i*7),h*1.6,i%2?white:c,.9);
    }
  }

  zone(z) {
    const {x,z:b,r,kind,color:c,id,left,duration} = z;
    const time=this.clock, phase=time+id, y=.063;
    const fade = min(1,left*3);
    if (kind === 'link') {
      const owner=this.players.get(z.owner), target=this.players.get(z.target);
      if (target && owner) this.tether(target.x,target.y+1,target.z,owner.x,owner.y+1,owner.z,c,false);
      return;
    }
    if (warnings.has(kind)) {
      // The moving wave reaches the outer boundary on the damage frame.
      const k=clamp(1-left/duration), pulse=.8+.2*sin(time*20);
      this.ground(x,y,b,r,'#ff334d',.94,.035,.23);
      this.ground(x,y,b,r*.9,c,pulse,.047,0,20,time);
      this.ground(x,y,b,r*k,c,.96,.045,.36);
      this.glow(x,.1,b,1.9,c,pulse);
      if (kind === 'meteor') {
        fallingRock(this,z);
        this.ground(x,y+.017,b,r*.64,'#641730',.56*k,.05,.79);
        for(let i=0;i<8;i++){
          const a=i*TAU/8, arm=r*(1-.18*k);
          this.line(x+cos(a)*arm,y+.03,b+sin(a)*arm,x+cos(a)*r,y+.03,b+sin(a)*r,.068,gold,pulse);
        }
      } else if (kind === 'bomb') {
        this.sprite(SHAPE,BALL,x,.47,b,.96,.96,1,dark);
        this.line(x,.69,b,x+.15,1.09,b,.072,gold);
        this.glow(x+.15,1.09,b,.85,c,pulse);
        this.sprite(STAR,floor(time*12),x+.15,1.09,b,.42,.42,pulse);
      }
      return;
    }
    if (kind === 'portal') {
      for (let i=0;i<2;i++) {
        const a=i?z.x2:x, d=i?z.z2:b;
        this.ground(a,y,d,r,dark,fade,.05,.79);
        this.ground(a,y,d,r,c,fade,.126,.17,7,time*1.7);
        const w=r*(1.12+.09*sin(time*5));
        this.sprite(SHAPE,RING,a,1.16,d,w,2.3,fade,c);
        this.sprite(SHAPE,ARC,a,1.16,d,w*.84,2,fade,white);
        this.glow(a,.22,d,r*1.45,c,fade*.81);
      }
      for (let i=0;i<9;i++) {
        const k=fract(i/9+time*.33);
        this.sprite(SHAPE,SHARD,x+(z.x2-x)*k,.19,b+(z.z2-b)*k,.12,.24,fade*.81,c);
      }
      return;
    }
    if (kind === 'mine' || kind === 'marker') {
      this.ground(x,y,b,max(.9,r),c,fade,.065,.17,9,phase);
      if (kind === 'mine') {
        this.sprite(SHAPE,BALL,x,.18,b,.76,.44,1,dark);
        this.sprite(SHAPE,BALL,x,.31,b,.36,.26,1,c);
        this.glow(x,.41,b,1.03,c,.68+.31*sin(time*12));
      } else {
        this.sprite(SHAPE,SHARD,x,.66+.11*sin(time*4),b,.58,.98,fade,c);
        this.sprite(SHAPE,ARC,x,.3,b,1.2,.46,fade,white);
      }
      return;
    }

    const frozen = kind === 'ice';
    if (frozen) {
      this.ground(x,y,b,r,c,fade*.93,.17/r,.89,-1,time*1.6);
      // Six radial ice cracks with smaller branching facets.
      for (let i=0;i<6;i++) {
        const a=i*TAU/6+id, u=cos(a), v=sin(a);
        this.line(x,y,b,x+r*.9*u,y,b+r*.9*v,.051,white,.58*fade,true);
        for (const sign of [-1,1]) {
          this.line(x+r*.51*u,y,b+r*.51*v,x+r*(.66*u+.15*v*sign),y,b+r*(.66*v-.15*u*sign),.046,white,.64*fade,true);
        }
        const h=(.34+.16*sin(phase+i))*fade;
        this.sprite(SHAPE,SHARD,x+r*.94*u,h*.5,b+r*.94*v,.32,h*2,.95,cyan);
      }
      this.ground(x,y,b,r*.96,white,.78*fade,.012);
    } else if (kind === 'fire') {
      const scorched=z.spell==='meteor';
      if(scorched)this.ground(x,y,b,r,'#ff9947',fade,.032,.049,0);
      else this.ground(x,y,b,r,c,fade*.91,.091/r,.82,-2);
      const n = min(28,Math.ceil(r*3.75));
      for (let i=0;i<n;i++) {
        const a=i*2.4+id, d=r*sqrt(i/n), h=fade*(.94+.42*noise(i+id))*(scorched?.48+left*.17:1);
        const px=x+d*cos(a), pz=b+d*sin(a);
        this.clip(clips.flame,(time*fps+i)%clips.flame.count,px,h*.44,pz,h,fade);
        const k=fract(i*.618+time*1.21);
        this.mote(px+cos(i)*k*.36,.22+k*.94,pz+sin(i)*k*.36,.117,gold,fade*(1-k));
        if (i%2===0) this.glow(px,.19,pz,1.15,c,.49*fade);
      }
    }
    if (frozen || kind === 'fire') return;
    if(kind==='vortex' && z.spell==='blackhole'){
      this.ground(x,y,b,r,c,1,.02,.96,-4,time*.31);
      this.ground(x,y+.01,b,r,'#ce91ff',.92,.025,.02);
      this.ground(x,y+.02,b,r*.93,'#f3c7ff',.85,.017,0,24,time*.42);
      for(let i=0;i<3;i++){
        const d=1-fract(time*.68+i/3);
        this.ground(x,y+.01,b,r*d,c,d*.61,.058,0,5,-time*2-d*1.8);
      }
      singularity(this,z);
      return;
    }
    this.ground(x,y,b,r,c,fade*.89,clamp(.17/r),.22);
    if (kind === 'vortex') {
      const s=.51;
      this.sprite(SHAPE,BALL,x,.8,b,s*2,s*2,.97*fade,dark);
      this.sprite(SHAPE,RING,x,.85,b,s*3,s*3,.9*fade,c);
      this.glow(x,.82,b,s*3,c,.45*fade);
      for (let i=0;i<4;i++) {
        const k=1-fract(time*.47+i/4);
        this.sprite(SHAPE,ARC,x,.6+(1-k)*.67,b,r*k*1.6,r*k*.35,k*fade*.75,c);
      }
      for (let i=0;i<20;i++) {
        const k = fract(time*.62+i/20), a=phase*4+i*2.4;
        this.sprite(SHAPE,BLOCK,x+cos(a)*(1-k)*r,k*1.1,b+sin(a)*(1-k)*r,.12,.2,.94*fade,i%2?white:c);
      }
    } else if (kind === 'storm') {
      this.ground(x,y,b,r*.96,c,.84*fade,.034,0,8,phase*1.77);
      // Storm pulses every half second. Derive the frame from the zone
      // countdown so joining an ongoing storm does not restart its strikes.
      const pulse=max(0,duration-left)*2, seed=floor(pulse)+id;
      for (let i=0;i<2;i++) {
        const a=seed*19.89+i*Math.PI, px=x+cos(a)*r*.82,pz=b+sin(a)*r*.82;
        this.clip(clips.strike,fract(pulse)*clips.strike.count,px,2.12,pz,4.7,fade);
        this.glow(px,.25,pz,1.58,c,fade);
      }
    } else if (kind === 'heal') {
      // Play the heart once on opening, not on each half-second heal tick.
      const frame=(duration-left)*fps;
      if(frame<clips.heal.count)this.clip(clips.heal,frame,x,1.58,b,3.1,fade);
      for (let i=0;i<6;i++) {
        const a=phase*.6+i*2.4,k=fract(phase*.82+i/6);
        const px=x+cos(a)*r*.75,pz=b+sin(a)*r*.75;
        this.sprite(HEAL,floor(time*8),px,k+.24,pz,.69,.69,(1-k)*fade);
      }
    } else if (kind === 'shield') {
      this.sprite(SHAPE,BUBBLE,x,.15,b,2*r,1.5*r,fade*.69,c);
      this.ground(x,y,b,r*.96,white,.56*fade,.013,0,15,-phase*.24);
    }
  }

  status(p) {
    const {x,y,z} = p,t=this.clock;
    if (p.shield || p.reflect || p.phase) {
      const c = p.reflect?'#6ecaff':p.phase?'#d2afff':'#65ffa1';
      this.sprite(SHAPE,BUBBLE,x,y+.99,z,2.26,2.7,.98,c);
      if (p.reflect) this.sprite(SHAPE,ARC,x,y+.99,z,2.52,2.92,.8+.18*sin(t*9),white);
    }
    if (p.root || p.slow || p.ice) {
      const c=p.root?'#b8ee4a':cyan;
      this.sprite(SHAPE,RING,x,y+.18,z,1.36,.42,.89,c);
      if (p.root || p.slow) {
        for (let i=0;i<6;i++) this.sprite(SHAPE,SHARD,x+.55*cos(i*TAU/6),y+.23,z+.55*sin(i*TAU/6),.28,.84,.89,c);
      }
    }
    if (p.haste) {
      for (let k=0;k<3;k++) {
        const h = .2+k*.31;
        this.line(x,y+h,z,x-p.vx*(.17-.03*k),y+h+.1,z-p.vz*(.17-.03*k),.054,cyan,.65,true);
      }
    }
    if (p.stun) {
      this.clip(clips.stun,(t*fps)%clips.stun.count,x,y+2.21,z,1.54);
    } else if (p.silence) {
      const c='#c999ff';
      this.sprite(SHAPE,ARC,x,y+2.06,z,1.23,.56,.96,c);
      for (let i=0;i<3;i++) {
        const a=t*4+i*TAU/3;
        this.sprite(SHAPE,SHARD,x+.6*cos(a),y+2.06+.07*cos(a*2),z+.6*sin(a),.26,.42,1,c);
      }
    }
  }

  // Short effects are parameterised by age. Their positions remain deterministic
  // across frames even when the network snapshot rate changes.
  event(e,t,seed) {
    const {x,y,z,kind,spell,color:c,x2,y2,z2} = e;
    const fade=1-t, wave=1-fade*fade*fade, lift=sin(t*Math.PI);
    switch (kind) {
      case 'beam': {
        if (spell === 'chain') {
          this.bolt(x,y,z,x2,y2,z2,c,.94,fade,seed+floor(t*4));
        } else if (spell === 'hook') {
          this.tether(x,y,z,x2,y2,z2,c,true);
        } else {
          const r = spell === 'solar' ? 1.94 : spell === 'dash' ? .42 : .22;
          this.line(x,y,z,x2,y2,z2,r*fade,c,.62*fade);
          this.line(x,y,z,x2,y2,z2,r*.46*fade,c,.86);
          this.line(x,y,z,x2,y2,z2,r*.14*fade,white,.99);
          const n=min(26,Math.ceil(hypot(x2-x,z2-z)));
          for(let i=0;i<n;i++) {
            const k=(i+t)/n;
            this.glow(x+(x2-x)*k,y+(y2-y)*k,z+(z2-z)*k,r*1.65+.54,c,.49*fade);
          }
        }
        break;
      }
      case 'blink': {
        const frame=floor(t*clips.warp.count);
        this.clip(clips.warp,clips.warp.count-1-frame,x,y+.37,z,3.2);
        this.clip(clips.warp,frame,x2,y2+.37,z2,3.2);
        this.glow(x,y,z,1.71,c,fade);
        this.glow(x2,y2,z2,1.71,c,fade);
        for (let i=0;i<15;i++) {
          const k=(i+t)/15, h=sin(Math.PI*k)*1.12;
          this.sprite(SHAPE,SHARD,x+(x2-x)*k,y+(y2-y)*k+h,z+(z2-z)*k,.18*fade,.56*fade,.94,i%2?white:c);
        }
        break;
      }
      case 'burst': {
        const r=e.r, a=max(y,.09), art=explosions[spell];
        if (r>=3) this.ground(x,.09,z,r*wave,c,fade,.099*fade+.01,.16);
        else if (!art) this.sprite(SHAPE,RING,x,a,z,r*2*wave,r*2*wave,fade,c);
        this.glow(x,a+.29,z,min(6,r),c,fade*.89);
        if (art) {
          // Eruptions rise from the bottom of their frame. Round blasts
          // originate in the middle, including fireballs detonating in air.
          const size=r*(art===clips.eruption?1.52:art===clips.bomb?1.14:1.37);
          const center=art===clips.eruption?size*.42:max(y,size*.29);
          this.clip(art,t*art.count,x,center,z,size);
        }
        if(spell==='blackhole'||spell==='meteor'){
          nova(this,e,t);
          this.ground(x,.1,z,r*wave,spell==='meteor'?gold:'#ffd6ff',fade,.04,.03,14,t*.26);
          if(spell==='blackhole'){
            this.sprite(SHAPE,BUBBLE,x,a+.4,z,r*2*wave,r*.92*wave,.86*fade,'#daaaff');
            this.glow(x,1.68,z,4.2,white,max(0,1-t*6));
          }
        } else if (spell === 'quake' || spell === 'rootfield') {
          for (let i=0;i<24;i++) {
            const angle=i*2.4, d=r*(.4+noise(seed+i)*.6);
            const size=lift*.28;
            this.sprite(SHAPE,SHARD,x+d*cos(angle),a+.14,z+d*sin(angle),2*size,lift*(1.26+2*noise(i)),.87,i%2?c:white);
          }
        }
        this.sparks(x,a,z,c,t,seed,18,r*.91,min(2.94,r*.59),.139);
        break;
      }
      case 'death': {
        this.sprite(SHAPE,RING,x,y+.5,z,.7+3.2*wave,.7+3.2*wave,fade,c);
        this.line(x,y,z,x,y+7*wave,z,.28*fade,c,fade*.82);
        this.glow(x,y+.93+t*2,z,2.1,c,fade*.72);
        this.sparks(x,y+.53,z,c,t,seed,24,2.31,2.6,.2);
        break;
      }
      case 'hit': {
        const big = e.damage>=14, s=big ? 1.34 : .82;
        const art=impacts[spell];
        if (art===clips.poison) this.clip(art,t*art.count,x,y+1.35,z,2.75);
        else if (art) this.clip(art,t*art.count,x,y+1,z,2.65);
        else this.sprite(FLASH,floor(t*frames),x,y+.82,z,s*1.73,s*1.73,1-t*t);
        this.glow(x,y+.72,z,s*1.7,c,fade*.86);
        this.glow(x,y+.82,z,s*.82,white,fade*.73);
        this.sparks(x,y+.62,z,c,t,seed,big ? 12 : 6,s,.78*s,.092*s);
        break;
      }
      case 'jump':
        this.sprite(SHAPE,ARC,x,y+.16,z,.8+1.24*wave,.32+.44*wave,fade*.79,c);
        this.sparks(x,y+.09,z,c,t,seed,6,1.12,.28,.091);
        break;
      case 'cast':
        this.glow(x,y+.79,z,1.06,c,fade*.74);
        this.sparks(x,y+.56,z,c,t,seed,6,.83,.44,.073);
        break;
      case 'heal':
        this.sprite(HEAL,floor(t*frames),x,y+.76+t*1.21,z,.89,.89,fade);
        this.sprite(SHAPE,ARC,x,y+.12+t*1.21,z,1.56,.54,fade,c);
        this.glow(x,y+.77,z,1.74,c,fade*.56);
        break;
    }
  }
  sparks(x,y,z,c,t,seed,count,r,h,size) {
    const wave=1-(1-t)*(1-t), lift=4*t*(1-t)*h;
    for (let i=0;i<count;i++) {
      const n=noise(seed+i), a=i*2.4+seed;
      const d=(.38+n*.62)*wave*r;
      const s=size*(1-t)*(.66+noise(i-seed));
      const height=lift*(.35+noise(seed+37+i)*.65);
      this.sprite(SHAPE,BLOCK,x+cos(a)*d,y+height,z+sin(a)*d,s*1.6,s*2.61,1-t*t,i%3?c:white);
    }
  }
}
