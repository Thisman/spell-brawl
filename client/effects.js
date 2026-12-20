import * as THREE from './three.js';
import {atlas, width, tile, frames, rows, FIRE, STAR, FLASH, HEAL, singularity, fallingRock, nova, Scars} from './pixel-fx.js';

// Every effect shares these few instanced draws, including the spell telegraphs.
// Instances carry a tint, opacity and (for ground decals) ring pattern parameters.
const TAU = Math.PI * 2;
const {sin, cos, sqrt, min, max, hypot, floor} = Math;
const clamp = t => max(0, min(1, t));
const fract = t => t - floor(t);
const noise = i => fract(sin(i * 189.175) * 18329.34);
const colors = new Map();
const up = new THREE.Vector3(0, 1, 0), direction = new THREE.Vector3();
const rotation = new THREE.Quaternion(), matrix = new THREE.Matrix4();
const position = new THREE.Vector3(), scale = new THREE.Vector3();
const white = '#fffce1', dark = '#251442', gold = '#ffd158', cyan = '#94faff';

const vertexShader = `
attribute vec4 tint;
varying vec4 vTint;
varying vec2 coord;
#ifdef PATCH
varying float texels;
varying vec2 worldXZ;
attribute vec4 pattern;
varying vec4 vPattern;
#endif
#ifdef SHELL
varying float facing;
#endif
void main() {
  vec4 p = modelViewMatrix * instanceMatrix * vec4(position,1.);
  coord = uv * 2. - 1.;
  vTint = tint;
  #ifdef PATCH
    vPattern = pattern;
    worldXZ = (instanceMatrix * vec4(position,1.)).xz;
    texels = clamp(instanceMatrix[0].x * 9., 16., 92.);
  #elif defined(PIXEL)
    p = modelViewMatrix * instanceMatrix[3];
    p.xy += position.xy * vec2(instanceMatrix[0].x,instanceMatrix[1].y);
  #elif defined(HALO)
    p = modelViewMatrix * instanceMatrix[3];
    float radius = instanceMatrix[0].x;
    // A ground flash lies flush against the floor so it isn't cut in half.
    if (instanceMatrix[3].y < radius * .55) {
      p += modelViewMatrix * vec4(position.x * radius, 0., position.y * radius, 0.);
    } else {
      p.xy += position.xy * radius;
    }
  #elif defined(SHELL)
    vec3 n = normalize(mat3(modelViewMatrix * instanceMatrix) * normal);
    facing = abs(dot(n, normalize(p.xyz)));
  #else
    vec3 n = normalize(mat3(instanceMatrix) * normal);
    float face = dot(n, vec3(-0.4,0.8,0.4));
    vTint.rgb *= .79 + .38 * face;
    vTint.rgb += .23 * smoothstep(.72, .94, face);
  #endif
  gl_Position = projectionMatrix * p;
}`;

const fragmentShader = `
varying vec4 vTint;
varying vec2 coord;
#ifdef PIXEL
uniform sampler2D sheet;
#endif
#ifdef PATCH
varying float texels;
varying vec2 worldXZ;
varying vec4 vPattern;
uniform float safeRadius;
uniform bool isles;
float grain(vec2 p){
  vec3 hash = fract(p.xyx * vec3(.1031,.1030,.0973));
  hash += dot(hash,hash.yzx+33.33);
  return fract((hash.x+hash.y)*hash.z);
}
#endif
#ifdef SHELL
varying float facing;
#endif
void main() {
  vec4 c = vTint;
  #ifdef PATCH
    // Quantise in world space, not screen space, so rotating the camera
    // doesn't move cracks or change the size of the spell's footprint.
    vec2 cell = floor(coord * texels);
    vec2 pixel = (cell+.5) / texels;
    float d = length(pixel);
    float edge = 1.-step(1.,d);
    float rim = step(1.-max(vPattern.x,.95/texels),d);
    if(vPattern.z > 0.) {
      float a = atan(pixel.y,pixel.x);
      float wave = cos((a - vPattern.w) * vPattern.z);
      rim *= step(-.47,wave);
    }
    c.a *= edge * mix(vPattern.y * (.76 + .24*d*d), 1., rim);
    if(vPattern.z < -3.5) {
      // Accretion streams on the ground, independent of the upright lens.
      float angle = atan(pixel.y,pixel.x);
      float arc = fract((angle * .159155 + d * .76 + vPattern.w) * 4.);
      float trail = step(arc,.32) * (1.-d);
      c.rgb = mix(vec3(.026,.007,.063), c.rgb, .23+trail*.62);
      c.rgb += vec3(.26,.13,.4) * step(arc,.05);
      c.a *= .43 + .56 * (1.-d) + trail*.2;
    } else if(vPattern.z < -2.5) {
      // A chipped, coal-black impact stain broken by hot branching fissures.
      // Only soot on solid playable ground. Never hide the moving rim,
      // or paint a floating bridge across the void between islands.
      if(length(worldXZ)>safeRadius-.13)discard;
      if(isles){
        vec2 p=abs(worldXZ);
        vec2 q=vec2(max(p.x,p.y),min(p.x,p.y));
        if(min(length(p)-12.,min(length(q-vec2(19.5,0.))-4.5,max(max(11.-q.x,q.x-16.),q.y-2.)))>-.13)discard;
      }
      float heat = vPattern.w;
      float ash = grain(floor(cell/4.));
      float speck = grain(cell);
      float r = d + .12 * ash + .055 * speck;
      float crack = abs(sin(atan(pixel.y,pixel.x)*6.+sin(d*16.)*.41+.43*ash));
      float hot = 1.-step(.14 + .14*speck,crack);
      hot *= step(.09,r) * step(r,.9) * step(.26,ash+speck*.22);
      hot = max(hot,step(.975,speck));
      c.rgb = vec3(.005,.003,.008) + .022 * ash + .02 * step(.91,r);
      c.rgb = mix(c.rgb,vec3(1.,.092+.18*speck,.014),hot*heat);
      c.a = vTint.a * (1.-step(1.,r)) * (.96-.38*step(.91,r));
      rim = 0.;
    } else if(vPattern.z < 0.) {
      float facet = grain(floor(cell/vec2(4.,3.)));
      float fleck = grain(cell);
      float catching = sin(vPattern.w + pixel.x*8.+pixel.y*11.+facet*1.35);
      if (vPattern.z > -1.5) {
        c.rgb *= .59 + .54 * facet;
        c.rgb += .29*step(.85,catching)+.12*step(.94,fleck);
      } else {
        c.rgb = mix(vec3(.15,.014,.028),c.rgb,.29+.47*facet+.25*step(.89,fleck));
        c.rgb = mix(c.rgb,vec3(1.,.34,.04),rim);
      }
    }
    c.rgb += .16 * rim;
  #elif defined(PIXEL)
    // Row and frame are stored instead of a colour, with a half-texel inset.
    vec2 p = (vTint.xy+vec2(.5)+coord*.4921875)/vec2(${frames}.,${rows}.);
    c = texture2D(sheet,p);
    c.a *= vTint.a;
  #elif defined(HALO)
    float d = max(0.,1.-length((floor(coord*9.)+.5)/9.));
    c.a *= floor(6.*d*d)/6.;
  #elif defined(SHELL)
    float edge = floor(8.*pow(max(0.,1.-facing),2.))/8.;
    c.a *= .055 + .91 * edge;
    c.rgb += .75 * edge;
  #endif
  gl_FragColor = c;
  #include <colorspace_fragment>
}`;

class Batch {
  constructor(parent, geometry, limit, order, type = 'SOLID') {
    this.limit = limit;
    const attr = name => {
      const buffer = new THREE.InstancedBufferAttribute(new Float32Array(limit*4),4);
      buffer.setUsage(THREE.DynamicDrawUsage);
      geometry.setAttribute(name, buffer);
      return buffer;
    };
    this.tint = attr('tint');
    if (type === 'PATCH') this.pattern = attr('pattern');
    const material = new THREE.ShaderMaterial({
      vertexShader, fragmentShader, defines:{[type]:1},
      transparent:true, depthWrite:false, toneMapped:false,
      side:type === 'PATCH' ? THREE.DoubleSide : THREE.FrontSide,
      blending:type === 'HALO' ? THREE.AdditiveBlending : THREE.NormalBlending
    });
    material.forceSinglePass = true;
    const mesh = this.mesh = new THREE.InstancedMesh(geometry,material,limit);
    mesh.name = 'fx/' + type;
    mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    mesh.count = 0;
    mesh.renderOrder = order;
    mesh.frustumCulled = false;
    parent.add(mesh);
  }
  add(x,y,z, sx,sy,sz, color,alpha, q, width,fill,dashes,phase) {
    if (this.mesh.count >= this.limit || alpha <= .001) return;
    let c = colors.get(color);
    if (!c) colors.set(color,c = new THREE.Color(color));
    const i = this.mesh.count++;
    this.tint.setXYZW(i,c.r,c.g,c.b,alpha);
    if (this.pattern) this.pattern.setXYZW(i,width,fill,dashes,phase);
    if (q) matrix.compose(position.set(x,y,z),q,scale.set(sx,sy,sz));
    else matrix.makeScale(sx,sy,sz).setPosition(x,y,z);
    this.mesh.setMatrixAt(i,matrix);
  }
  flush() {
    this.mesh.visible = this.mesh.count > 0;
    if (!this.mesh.visible) return;
    for (const attr of [this.mesh.instanceMatrix, this.tint, this.pattern]) {
      if (!attr) continue;
      attr.clearUpdateRanges();
      attr.addUpdateRange(0,this.mesh.count*attr.itemSize);
      attr.needsUpdate = true;
    }
  }
  dispose() {
    this.mesh.removeFromParent();
    this.mesh.dispose();
    this.mesh.geometry.dispose();
    this.mesh.material.dispose();
  }
}

const lifetimes = {cast:.23, jump:.32, hit:.32, death:1.04, blink:.39, beam:.26, burst:.59, heal:.57};
const warnings = new Set(['geyser','meteor','bomb','quake']);

export class Effects {
  constructor(scene) {
    this.patch = new Batch(scene, new THREE.PlaneGeometry(2,2).rotateX(-Math.PI/2),256,4,'PATCH');
    this.bounds = this.patch.mesh.material.uniforms = {safeRadius:{value:24},isles:{value:false}};
    this.scars = new Scars();
    this.sheet = new THREE.DataTexture(atlas(),width,tile*rows);
    this.sheet.colorSpace = THREE.SRGBColorSpace;
    this.sheet.magFilter = this.sheet.minFilter = THREE.NearestFilter;
    this.sheet.needsUpdate = true;
    this.pixel = new Batch(scene, new THREE.PlaneGeometry(2,2),1024,10,'PIXEL');
    this.pixel.mesh.material.uniforms.sheet = {value:this.sheet};
    this.shell = new Batch(scene, new THREE.IcosahedronGeometry(1,2),48,5,'SHELL');
    this.rod = new Batch(scene, new THREE.CylinderGeometry(1,1,1,6),1024,6);
    this.orb = new Batch(scene, new THREE.IcosahedronGeometry(1,0),512,7);
    this.bit = new Batch(scene, new THREE.BoxGeometry(1.64,1.64,1.64),3072,8);
    this.halo = new Batch(scene, new THREE.PlaneGeometry(2,2),512,9,'HALO');
    this.batches = [this.patch,this.shell,this.rod,this.orb,this.bit,this.halo,this.pixel];
    this.players = new Map();
    this.events = [];
    this.clock = 0;
    this.serial = 0;
  }
  dispose() {
    for (const b of this.batches) b.dispose();
    this.sheet.dispose();
    this.scars.marks.clear();
    this.events.length = 0;
    this.players.clear();
  }
  push(events, state) {
    for (const e of events || []) {
      if(e.kind==='burst'&&e.spell==='meteor')this.scars.track(this.clock,e,5);
      const life = e.kind==='burst' && (e.spell==='meteor'||e.spell==='blackhole') ? .78 : lifetimes[e.kind];
      if (!life || (e.kind === 'heal' && e.amount < 2)) continue;
      this.events.push({e,life,at:this.clock,seed:++this.serial});
    }
    // A resumed background tab may deliver several snapshots in a single frame.
    if (this.events.length > 100) this.events.splice(0,this.events.length-100);
  }
  update(dt,state) {
    this.clock += min(.15,dt);
    for (const b of this.batches) b.mesh.count = 0;
    this.players.clear();
    for (const p of state.players) this.players.set(p.id,p);
    this.bounds.safeRadius.value = state.radius ?? 24;
    this.bounds.isles.value = state.map==='isles';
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
    for (const b of this.batches) b.flush();
  }

  sprite(row,frame,x,y,z,w,h,alpha) {
    if(alpha<=.001||this.pixel.mesh.count>=this.pixel.limit)return;
    const i=this.pixel.mesh.count++;
    this.pixel.mesh.setMatrixAt(i,matrix.makeScale(w*.5,h*.5,1).setPosition(x,y,z));
    this.pixel.tint.setXYZW(i,frame%frames,row,0,alpha);
  }
  mote(x,y,z,s,c,a) {
    this.bit.add(x,y,z,s*.6,s*.6,s*.6,c,a);
  }
  scar(x,z,r,alpha,heat) {
    this.ring(x,.037,z,r,'#100d19',alpha,.04,.96,-3,heat);
  }
  ring(x,y,z,r,c,a,width=.06,fill=0,dashes=0,phase=0) {
    this.patch.add(x,y,z,r,1,r,c,a,null,min(.9,width),fill,dashes,phase);
  }
  glow(x,y,z,r,c,a) {
    this.halo.add(x,y,z,r,r,r,c,a);
  }
  line(x,y,z,ex,ey,ez,w,c,a=1,taper=false) {
    direction.set(ex-x,ey-y,ez-z);
    const len = direction.length();
    if (len < .001) return;
    rotation.setFromUnitVectors(up,direction.multiplyScalar(1/len));
    const batch = taper ? this.bit : this.rod;
    batch.add((x+ex)/2,(y+ey)/2,(z+ez)/2,w,taper ? len*.5 : len,w,c,a,rotation);
  }
  // Both ends stay attached to their moving targets. Travelling beads show pull direction.
  tether(x,y,z,bx,by,bz,c,hook) {
    const n = min(36,Math.ceil(hypot(bx-x,by-y,bz-z)*1.6));
    this.line(x,y,z,bx,by,bz,hook ? .044 : .025,hook ? dark : c,.97);
    for (let i=0;i<n;i++) {
      const k = fract((i-this.clock*3)/n), s = hook ? .079 : .056;
      this.orb.add(x+(bx-x)*k,y+(by-y)*k,z+(bz-z)*k,s,s,s,i%3 ? c : white,.96);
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
      this.line(px,py,pz,ex,ey,ez,.126,c,alpha*.76);
      px=ex; py=ey; pz=ez;
    }
  }
  shot(s) {
    const {x,y,z,kind,vx,vz,color:c} = s;
    const r = max(.175,min(1.28,s.r)), speed = hypot(vx,vz) || 1;
    const u=vx/speed,v=vz/speed,t=this.clock+s.id;
    this.ring(x,.055,z,r*1.17,dark,.24,.05,1);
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
      this.ring(x,y,z,.67,c,.82,.078,0,3,-a);
    } else if (kind === 'boulder') {
      rotation.setFromAxisAngle(direction.set(v,0,-u),t*15);
      this.orb.add(x,y,z,r,r,r,'#97545c',1,rotation);
      this.ring(x,y,z,r*1.18,c,1,.12,0,5,t*4);
      this.glow(x-u*r,y,z-v*r,r*1.21,c,.49);
      return;
    } else if (kind === 'rocket' || kind === 'dart' || kind === 'frost') {
      this.line(x-u*r*2,y,z-v*r*2,x+u*r*2,y,z+v*r*2,r*.91,c,1,true);
      this.line(x,y,z,x+u*r*2.3,y,z+v*r*2.3,r*.48,white,1,true);
      if (kind === 'rocket') this.orb.add(x-u*r,y,z-v*r,r*.78,r*.78,r*.78,'#ffb747',1);
    } else {
      if(kind==='bolt'||kind==='swarm'||kind==='scatter'){
        const diameter=r*(kind==='swarm'?4.4:3.47);
        this.sprite(STAR,floor(t*12),x,y,z,diameter,diameter,1);
      }else if(kind==='fireball'){
        this.sprite(FIRE,floor(t*12),x,y+.16,z,r*3.4,r*3.8,1);
      }else this.orb.add(x,y,z,r,r,r,c,.98);
      if (kind === 'swarm') {
        for (let i=0;i<5;i++) {
          const a=t*7+i*TAU/5;
          this.line(x,y,z,x+r*2.35*cos(a),y,z+r*2.35*sin(a),r*.62,gold,1,true);
        }
      } else if (kind === 'orb' || kind === 'ricochet') {
        this.ring(x,y,z,r*1.6,c,.96,.095,0,6,t*3);
        this.shell.add(x,y,z,r*1.38,r*1.38,r*1.38,c,.77);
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
      this.bit.add(x-u*k*length+v*spread*sin(i*7),y+spread*cos(i*4),z-v*k*length-u*spread*sin(i*7),h,h,h,i%2?white:c,.9);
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
      this.ring(x,y,b,r,'#ff334d',.94,.035,.23);
      this.ring(x,y,b,r*.9,c,pulse,.047,0,20,time);
      this.ring(x,y,b,r*k,c,.96,.045,.36);
      this.glow(x,.1,b,1.9,c,pulse);
      if (kind === 'meteor') {
        fallingRock(this,z);
        this.ring(x,y+.017,b,r*.64,'#641730',.56*k,.05,.79);
        for(let i=0;i<8;i++){
          const a=i*TAU/8, arm=r*(1-.18*k);
          this.line(x+cos(a)*arm,y+.03,b+sin(a)*arm,x+cos(a)*r,y+.03,b+sin(a)*r,.068,gold,pulse);
        }
      } else if (kind === 'bomb') {
        this.orb.add(x,.47,b,.48,.48,.48,dark,1);
        this.line(x,.69,b,x+.15,1.09,b,.072,gold);
        this.glow(x+.15,1.09,b,.85,c,pulse);
        this.bit.add(x+.15,1.09,b,.12,.17,.12,white,1);
      }
      return;
    }
    if (kind === 'portal') {
      for (let i=0;i<2;i++) {
        const a=i?z.x2:x, d=i?z.z2:b;
        this.ring(a,y,d,r,dark,fade,.05,.79);
        this.ring(a,y,d,r,c,fade,.126,.17,7,time*1.7);
        this.ring(a,.22,d,r*.84,white,fade,.04,0,4,-time*2);
        this.ring(a,.32,d,r*.64,c,fade,.079,0,3,-time*2);
        this.glow(a,.22,d,r*1.45,c,fade*.81);
      }
      for (let i=0;i<9;i++) {
        const k=fract(i/9+time*.33);
        this.bit.add(x+(z.x2-x)*k,.19,b+(z.z2-b)*k,.06,.12,.06,c,fade*.81);
      }
      return;
    }
    if (kind === 'mine' || kind === 'marker') {
      this.ring(x,y,b,max(.9,r),c,fade,.065,.17,9,phase);
      if (kind === 'mine') {
        this.orb.add(x,.18,b,.38,.22,.38,dark,1);
        this.orb.add(x,.31,b,.18,.13,.18,c,1);
        this.glow(x,.41,b,1.03,c,.68+.31*sin(time*12));
      } else {
        this.bit.add(x,.66+.11*sin(time*4),b,.26,.45,.26,c,fade);
        this.ring(x,.3,b,.6,white,fade,.07,0,5,-phase*2);
      }
      return;
    }

    const frozen = kind === 'ice';
    if (frozen) {
      this.ring(x,y,b,r,c,fade*.93,.17/r,.89,-1,time*1.6);
      // Six radial ice cracks with smaller branching facets.
      for (let i=0;i<6;i++) {
        const a=i*TAU/6+id, u=cos(a), v=sin(a);
        this.line(x,y,b,x+r*.9*u,y,b+r*.9*v,.051,white,.58*fade,true);
        for (const sign of [-1,1]) {
          this.line(x+r*.51*u,y,b+r*.51*v,x+r*(.66*u+.15*v*sign),y,b+r*(.66*v-.15*u*sign),.046,white,.64*fade,true);
        }
        const h=(.34+.16*sin(phase+i))*fade;
        this.bit.add(x+r*.94*u,h*.5,b+r*.94*v,.16,h,.16,cyan,.95);
      }
      this.ring(x,y,b,r*.96,white,.78*fade,.012);
    } else if (kind === 'fire') {
      const scorched=z.spell==='meteor';
      if(scorched)this.ring(x,y,b,r,'#ff9947',fade,.032,.049,0);
      else this.ring(x,y,b,r,c,fade*.91,.091/r,.82,-2);
      const n = min(28,Math.ceil(r*3.75));
      for (let i=0;i<n;i++) {
        const a=i*2.4+id, d=r*sqrt(i/n), h=fade*(.94+.42*noise(i+id))*(scorched?.48+left*.17:1);
        const px=x+d*cos(a), pz=b+d*sin(a);
        this.sprite(FIRE,floor(time*11)+i,px,h*.47,pz,h*.83,h,fade);
        const k=fract(i*.618+time*1.21);
        this.mote(px+cos(i)*k*.36,.22+k*.94,pz+sin(i)*k*.36,.117,gold,fade*(1-k));
        if (i%2===0) this.glow(px,.19,pz,1.15,c,.49*fade);
      }
    }
    if (frozen || kind === 'fire') return;
    if(kind==='vortex' && z.spell==='blackhole'){
      this.ring(x,y,b,r,c,1,.02,.96,-4,time*.31);
      this.ring(x,y+.01,b,r,'#ce91ff',.92,.025,.02);
      this.ring(x,y+.02,b,r*.93,'#f3c7ff',.85,.017,0,24,time*.42);
      for(let i=0;i<3;i++){
        const d=1-fract(time*.68+i/3);
        this.ring(x,y+.09,b,r*d,c,d*.61,.058,0,5,-time*2-d*1.8);
      }
      singularity(this,z);
      return;
    }
    this.ring(x,y,b,r,c,fade*.89,clamp(.17/r),.22);
    if (kind === 'vortex') {
      const s=.51;
      this.orb.add(x,.8,b,s,s,s,dark,.97*fade);
      this.ring(x,.85,b,s*1.51,c,.9*fade,.17);
      this.glow(x,.82,b,s*3,c,.45*fade);
      for (let i=0;i<4;i++) {
        const k=1-fract(time*.47+i/4);
        this.ring(x,y+(1-k)*.67,b,r*k,c,k*fade,.038,0,3,-phase*3-k*3);
      }
      for (let i=0;i<20;i++) {
        const k = fract(time*.62+i/20), a=phase*4+i*2.4;
        this.bit.add(x+cos(a)*(1-k)*r,k*1.1,b+sin(a)*(1-k)*r,.074,.122,.074,i%2?white:c,.94*fade);
      }
    } else if (kind === 'storm') {
      this.ring(x,.36,b,r*.96,c,.84*fade,.034,0,8,phase*1.77);
      const seed=floor(time*7)+id;
      for (let i=0;i<2;i++) {
        const a=seed*19.89+i*Math.PI, px=x+cos(a)*r*.82,pz=b+sin(a)*r*.82;
        this.bolt(px-.41,3.8,pz,px,.09,pz,c,1,fade,seed+i);
        this.glow(px,.25,pz,1.58,c,fade);
      }
    } else if (kind === 'heal') {
      for (let i=0;i<6;i++) {
        const a=phase*.6+i*2.4,k=fract(phase*.82+i/6);
        const px=x+cos(a)*r*.75,pz=b+sin(a)*r*.75;
        this.sprite(HEAL,floor(time*8),px,k+.24,pz,.69,.69,(1-k)*fade);
      }
    } else if (kind === 'shield') {
      this.shell.add(x,0,b,r,r*.75,r,c,fade*.69);
      this.ring(x,.34,b,r*.98,c,.88*fade,.029,0,15,phase*.24);
      this.ring(x,.69,b,r*.96,white,.56*fade,.013,0,15,-phase*.24);
    }
  }

  status(p) {
    const {x,y,z} = p,t=this.clock;
    if (p.shield || p.reflect || p.phase) {
      const c = p.reflect?'#6ecaff':p.phase?'#d2afff':'#65ffa1';
      this.shell.add(x,y+.92,z,1.13,1.35,1.13,c,.98);
      this.ring(x,y+.49,z,1.07,c,.8,.046,0,6,t*2);
      if (p.reflect) this.ring(x,y+1.23,z,1.12,white,.94,.04,0,4,-t*3);
    }
    if (p.root || p.slow || p.ice) {
      const c=p.root?'#b8ee4a':cyan;
      this.ring(x,y+.12,z,.68,c,.89,.142);
      if (p.root || p.slow) {
        for (let i=0;i<6;i++) this.bit.add(x+.55*cos(i*TAU/6),y+.23,z+.55*sin(i*TAU/6),.14,.42,.14,c,.89);
      }
    }
    if (p.haste) {
      for (let k=0;k<3;k++) {
        const h = .2+k*.31;
        this.line(x,y+h,z,x-p.vx*(.17-.03*k),y+h+.1,z-p.vz*(.17-.03*k),.054,cyan,.65,true);
      }
    }
    if (p.stun || p.silence) {
      const c=p.stun?gold:'#c999ff';
      this.ring(x,y+2.06,z,.61,c,.96,.062,0,3,t*4);
      for (let i=0;i<3;i++) {
        const a=t*4+i*TAU/3;
        this.bit.add(x+.6*cos(a),y+2.06+.07*cos(a*2),z+.6*sin(a),.127,.211,.127,c,1);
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
        const r=.97*wave;
        this.ring(x,y+.13,z,r,c,fade,.149,.14,0);
        this.ring(x2,y2+.13,z2,r,c,fade,.149,.14,0);
        this.glow(x,y,z,1.71,c,fade);
        this.glow(x2,y2,z2,1.71,c,fade);
        for (let i=0;i<15;i++) {
          const k=(i+t)/15, h=sin(Math.PI*k)*1.12;
          this.bit.add(x+(x2-x)*k,y+(y2-y)*k+h,z+(z2-z)*k,.09*fade,.28*fade,.09*fade,i%2?white:c,.94);
        }
        break;
      }
      case 'burst': {
        const r=e.r, a=max(y,.09);
        this.ring(x,a,z,r*wave,c,fade,.099*fade+.01,.23);
        this.ring(x,a+.13,z,r*(.53+.47*t),white,fade*.88,.028,0,12,t*.65);
        this.glow(x,a+.29,z,min(6,r),c,fade*.89);
        if(spell==='blackhole'||spell==='meteor'){
          nova(this,e,t);
          this.ring(x,a+.11,z,r*wave,spell==='meteor'?gold:'#ffd6ff',fade,.04,.03,14,t*.26);
          if(spell==='blackhole'){
            this.shell.add(x,a+.4,z,r*wave,r*.46*wave,r*wave,'#daaaff',.86*fade);
            this.glow(x,1.68,z,4.2,white,max(0,1-t*6));
          }
        } else if (spell === 'geyser' || spell === 'bomb' || spell === 'fireball') {
          const height=spell === 'geyser'?4.4:r*.69;
          for(let i=0;i<12;i++){
            const angle=i*2.4, d=wave*sqrt(i/12)*r*.77;
            const size=max(.12,r*.14)*fade, h=height*(.45+.7*noise(seed+i))*lift;
            this.sprite(FIRE,floor(t*10)+i,x+d*cos(angle),a+h*.69,z+d*sin(angle),size*2.65,h*1.64,fade);
          }
        } else if (spell === 'quake' || spell === 'blizzard' || spell === 'rootfield') {
          for (let i=0;i<24;i++) {
            const angle=i*2.4, d=r*(.4+noise(seed+i)*.6);
            const size=lift*.28;
            this.bit.add(x+d*cos(angle),a+.14,z+d*sin(angle),size,lift*(.63+noise(i)),size,i%2?c:white,.87);
          }
        }
        this.sparks(x,a,z,c,t,seed,18,r*.91,min(2.94,r*.59),.139);
        break;
      }
      case 'death': {
        this.ring(x,y+.1,z,.35+1.6*wave,c,fade,.084,.2);
        this.line(x,y,z,x,y+7*wave,z,.28*fade,c,fade*.82);
        this.glow(x,y+.93+t*2,z,2.1,c,fade*.72);
        this.sparks(x,y+.53,z,c,t,seed,24,2.31,2.6,.2);
        break;
      }
      case 'hit': {
        const big = e.damage>=14, s=big ? 1.34 : .82;
        this.sprite(FLASH,floor(t*frames),x,y+.82,z,s*1.73,s*1.73,1-t*t);
        this.glow(x,y+.72,z,s*1.7,c,fade*.86);
        this.glow(x,y+.82,z,s*.82,white,fade*.73);
        this.sparks(x,y+.62,z,c,t,seed,big ? 12 : 6,s,.78*s,.092*s);
        break;
      }
      case 'jump':
        this.ring(x,y+.08,z,.4+.62*wave,c,fade*.79,.083,0,7,t);
        this.sparks(x,y+.09,z,c,t,seed,6,1.12,.28,.091);
        break;
      case 'cast':
        this.glow(x,y+.79,z,1.06,c,fade*.74);
        this.sparks(x,y+.56,z,c,t,seed,6,.83,.44,.073);
        break;
      case 'heal':
        this.sprite(HEAL,floor(t*frames),x,y+.76+t*1.21,z,.89,.89,fade);
        this.ring(x,y+.12+t*1.21,z,.78,c,fade,.074,0,6,t);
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
      this.bit.add(x+cos(a)*d,y+height,z+sin(a)*d,s,s*1.63,s,i%3?c:white,1-t*t);
    }
  }
}
