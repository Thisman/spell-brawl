import * as THREE from './three.js';
import {atlas, width, tile, frames, rows} from './pixel-fx.js';
import {SpellEffects} from './spell-effects.js';

const matrix = new THREE.Matrix4();
const colors = new Map();
function color(value) {
  let c = colors.get(value);
  if (!c) colors.set(value,c = new THREE.Color(value));
  return c;
}

const vertexShader = `
attribute vec4 tint;
varying vec4 vTint;
varying vec2 coord;
#ifndef HALO
attribute vec4 pattern;
#endif
#ifdef PATCH
varying float texels;
varying vec2 worldXZ;
varying vec4 vPattern;
#elif defined(PIXEL)
varying vec3 vColor;
#endif
void main() {
  vec4 p = modelViewMatrix * instanceMatrix[3];
  coord = uv * 2. - 1.;
  vTint = tint;
  #ifdef PATCH
    vec4 world = instanceMatrix * vec4(position,1.);
    p = modelViewMatrix * world;
    vPattern = pattern;
    worldXZ = world.xz;
    texels = clamp(instanceMatrix[0].x * 9., 16., 92.);
  #elif defined(RIBBON)
    // Keep both world anchors. Widen the projected line perpendicular to
    // its screen direction, with perspective and clipping left to the GPU.
    vec4 end = modelViewMatrix * vec4(pattern.xyz,1.);
    vec2 delta = p.xy*end.z - end.xy*p.z;
    vec2 side = vec2(-delta.y,delta.x)/max(.00001,length(delta));
    p = mix(p,end,uv.x);
    p.xy += side * position.y * instanceMatrix[0].x * mix(1.,pattern.w,uv.x);
  #else
    // Expand in view space so both pitch and yaw face the camera.
    p.xy += position.xy * vec2(instanceMatrix[0].x,instanceMatrix[1].y);
    #ifdef PIXEL
      vColor = pattern.rgb;
    #endif
  #endif
  gl_Position = projectionMatrix * p;
}`;

const fragmentShader = `
varying vec4 vTint;
varying vec2 coord;
#ifdef PIXEL
uniform sampler2D sheet;
varying vec3 vColor;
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
    c.rgb *= vColor;
    c.a *= vTint.a;
  #elif defined(HALO)
    float d = max(0.,1.-length((floor(coord*9.)+.5)/9.));
    c.a *= floor(6.*d*d)/6.;
  #endif
  gl_FragColor = c;
  #include <colorspace_fragment>
}`;

class Batch {
  constructor(parent, geometry, limit, order, type) {
    this.limit = limit;
    const attr = name => {
      const buffer = new THREE.InstancedBufferAttribute(new Float32Array(limit*4),4);
      buffer.setUsage(THREE.DynamicDrawUsage);
      geometry.setAttribute(name, buffer);
      return buffer;
    };
    this.tint = attr('tint');
    if (type !== 'HALO') this.pattern = attr('pattern');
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
  add(x,y,z,sx,sy,sz,tint,alpha,p=0,q=0,r=0,s=0) {
    if (this.mesh.count >= this.limit || alpha <= .001) return;
    const c = color(tint), i = this.mesh.count++;
    this.tint.setXYZW(i,c.r,c.g,c.b,alpha);
    this.pattern?.setXYZW(i,p,q,r,s);
    this.mesh.setMatrixAt(i,matrix.makeScale(sx,sy,sz).setPosition(x,y,z));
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

export class Effects extends SpellEffects {
  constructor(scene) {
    super();
    this.patch = new Batch(scene, new THREE.PlaneGeometry(2,2).rotateX(-Math.PI/2),256,4,'PATCH');
    this.bounds = this.patch.mesh.material.uniforms = {safeRadius:{value:24},isles:{value:false}};
    this.sheet = new THREE.DataTexture(atlas(),width,tile*rows);
    this.sheet.colorSpace = THREE.SRGBColorSpace;
    this.sheet.magFilter = this.sheet.minFilter = THREE.NearestFilter;
    this.sheet.needsUpdate = true;
    this.pixel = new Batch(scene, new THREE.PlaneGeometry(2,2),4096,10,'PIXEL');
    this.pixel.mesh.material.uniforms.sheet = {value:this.sheet};
    this.ribbon = new Batch(scene, new THREE.PlaneGeometry(2,2),1024,6,'RIBBON');
    this.halo = new Batch(scene, new THREE.PlaneGeometry(2,2),512,9,'HALO');
    this.batches = [this.patch,this.ribbon,this.halo,this.pixel];
  }
  dispose() {
    super.dispose();
    for (const b of this.batches) b.dispose();
    this.sheet.dispose();
  }
  begin(state) {
    for (const b of this.batches) b.mesh.count = 0;
    this.bounds.safeRadius.value = state.radius ?? 24;
    this.bounds.isles.value = state.map==='isles';
  }
  end() {
    for (const b of this.batches) b.flush();
  }
  sprite(row,frame,x,y,z,w,h,alpha,tint=0xffffff) {
    if(alpha<=.001||w<=0||h<=0||this.pixel.mesh.count>=this.pixel.limit)return;
    const i=this.pixel.mesh.count++,c=color(tint);
    this.pixel.mesh.setMatrixAt(i,matrix.makeScale(w*.5,h*.5,1).setPosition(x,y,z));
    this.pixel.tint.setXYZW(i,frame%frames,row,0,alpha);
    this.pixel.pattern.setXYZW(i,c.r,c.g,c.b,0);
  }
  scar(x,z,r,alpha,heat) {
    this.ground(x,.037,z,r,'#100d19',alpha,.04,.96,-3,heat);
  }
  ground(x,y,z,r,c,a,width=.06,fill=0,dashes=0,phase=0) {
    this.patch.add(x,y,z,r,1,r,c,a,Math.min(.9,width),fill,dashes,phase);
  }
  glow(x,y,z,r,c,a) {
    this.halo.add(x,y,z,r,r,1,c,a);
  }
  line(x,y,z,ex,ey,ez,w,c,a=1,taper=false) {
    this.ribbon.add(x,y,z,w,1,1,c,a,ex,ey,ez,taper?.34:1);
  }
}
