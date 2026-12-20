import * as T from './three.js';
import {terrainMaps} from './terrain.js';
import {islandDistance} from './maps.js';

const TAU=Math.PI*2;
const {sin,cos}=Math;
const polar=(r,a)=>[r*cos(a),r*sin(a)];
const rng=seed=>()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);

// Point-sampled color blocks up close, with mip levels for stable distant detail.
function surface({pixels,width,height},repeat=false,sky=false) {
  const tex=new T.DataTexture(new Uint8Array(pixels.buffer),width,height);
  tex.colorSpace=T.SRGBColorSpace;
  tex.magFilter=T.NearestFilter;
  tex.minFilter=sky?T.NearestFilter:T.NearestMipmapLinearFilter;
  tex.generateMipmaps=!sky;
  if(repeat||sky)tex.wrapS=T.RepeatWrapping;
  if(repeat)tex.wrapT=T.RepeatWrapping;
  tex.needsUpdate=true;
  return tex;
}

const color=c=>new T.Color(c);
function triangles(){
  const p=[],c=[];
  const tri=(a,b,d,col)=>{
    if(Math.max(a[1],b[1],d[1])<0)return;
    p.push(...a,...b,...d);
    const v=color(col);
    for(let i=0;i<3;i++)c.push(v.r,v.g,v.b);
  };
  const quad=(a,b,d,e,col)=>{tri(a,b,d,col);tri(a,d,e,col)};
  const geometry=()=>{
    const g=new T.BufferGeometry();
    g.setAttribute('position',new T.Float32BufferAttribute(p,3));
    g.setAttribute('color',new T.Float32BufferAttribute(c,3));
    return g;
  };
  return {tri,quad,geometry};
}

function skyline(map) {
  const rand=rng(774);
  const {tri,quad,geometry}=triangles();
  const pick=a=>a[Math.floor(rand()*a.length)];
  // Stacked faceted prisms, batched into a single static mesh.
  function prism(x,y,z,r,h,s,n,base,top,ang=0,dx=0,dz=0){
    const point=(i,R,b)=>[x+R*cos(ang+TAU*i/n)+dx*b,y+h*b,z+R*sin(ang+TAU*i/n)+dz*b];
    for(let i=0;i<n;i++){
      const a=ang+(i+.5)*TAU/n;
      const tint=color(base).multiplyScalar(.78+.18*rand()+.32*cos(a-2.45));
      const j=h>0?i:i+1,k=h>0?i+1:i;
      if(s===0)tri(point(j,r,0),point(k,r,0),point(i,s,1),tint);
      else {
        quad(point(j,r,0),point(k,r,0),point(k,s,1),point(j,s,1),tint);
        if(top)tri(point(i,s,1),point(i+1,s,1),[x+dx,y+h,z+dz],top);
      }
    }
  }
  function pine(x,y,z,h){
    const a=rand()*TAU,r=h*(.15+.09*rand());
    const shade=pick([0x2d4551,0x374854,0x395948,0x475845]);
    prism(x,y,z,r*.2,h*.45,0,3,0x3c2b5b);
    for(let j=0;j<2;j++)
      prism(x,y+h*(.09+j*.31),z,r*(1-.21*j),h*(.66-j*.06),0,4,
        color(shade).multiplyScalar(.75+j*.47),null,a+j*.56);
  }
  function gem(x,y,z,h,offset) {
    const n=6,a=rand()*TAU,r=h*(.09+.1*rand());
    prism(x,y,z,r,h*.72,r*.86,n,0xa059ff,null,a,offset,.32);
    prism(x+offset,y+h*.72,z+.32,r*.86,h*.28,0,n,0xf5b3ff,null,a,offset*.38,.12);
    prism(x,y,z,r*1.1,h*.24,r,6,0x7539ca,null,a,offset*.32,.1);
  }
  function spire(x,y,z,h){
    const s=h*.147;
    prism(x,y,z,s,h*.58,s*.81,7,0x695a83);
    prism(x,y+h*.54,z,s,h*.11,s,7,0xc39185);
    prism(x,y+h*.65,z,s*1.24,h*.35,0,7,0x514872);
    prism(x,y+h,z,s*.085,h*.07,0,5,0xffd192);
    for(let k=0;k<6;k++){
      const a=k*TAU/6;
      prism(x+cos(a)*s*.83,y+h*.37,z+sin(a)*s*.83,s*.136,h*.13,s*.15,4,0xffdf8e);
    }
  }
  function banner(x,y,z,h,a,c){
    prism(x,y,z,.135,h,.12,6,0x633465);
    prism(x,y+h,z,.32,.6,0,5,0xffda73);
    const b=[cos(a),sin(a)];
    const p=(u,v)=>[x+b[0]*h*u+.3*sin(u*16)*b[1],y+h*v,z+b[1]*h*u-.3*sin(u*16)*b[0]];
    const drape=(v,w,col)=>{
      for(let i=0;i<4;i++){
        const l=.125*i,r=l+.125,t=i%2*.056,d=(1-i%2)*.056;
        const tint=color(col).multiplyScalar(i%2?.84:1.04);
        quad(p(l,v+t),p(r,v+d),p(r,w+d),p(l,w+t),tint);
        quad(p(l,w+t),p(r,w+d),p(r,v+d),p(l,v+t),tint);
      }
    };
    drape(.68,.952,c);drape(.65,.68,0xffd880);drape(.952,.975,0xffd880);
  }
  function cliff(x,y,z,r,h,surface){
    const n=6,a=rand()*TAU;
    prism(x,y,z,r,.14,r,n,0x8c9765,surface,a);
    prism(x,y,z,r,-h*.27,r*.87,n,0x766486,null,a);
    prism(x,y-h*.27,z,r*.87,-h*.73,0,n,0x574867,null,a,-r*.23,r*.12);
    for(let j=0;j<n;j++){
      const [dx,dz]=polar(.84*r,a+j*TAU/n);
      const shade=pick([0x735972,0x7d6680,0x635475,0x594e73]);
      const br=r*(.22+.23*rand()),depth=h*(.25+.49*rand());
      const by=y-r*.14*rand();
      prism(x+dx,by,z+dz,br,-depth,br*.7,5,shade,null,a);
      prism(x+dx,by-depth,z+dz,br*.7,-br*1.8,0,5,0x3c336b,null,a,-dx*.24,-dz*.24);
      prism(x+dx,by,z+dz,br,r*.08,br*.92,5,0x697648,surface,a);
    }
  }
  // Two ridgelines with long valleys between them.
  for(let i=0;i<40;i++){
    const a=(i+.28*rand())*TAU/40;
    const [x,z]=polar(87+9*rand(),a);
    const peak=16+4*cos(3*a-.7)+9*rand();
    const r=10+12*rand();
    const n=6,dx=r*(rand()-.5),ang=rand()*TAU;
    prism(x,-14,z,r,peak*.71,r*.28,n,0x65547e,null,ang,dx);
    prism(x+dx,-14+peak*.71,z,r*.28,peak*.29,0,n,peak>28?0xf9beef:0x745f91,null,ang,dx*.32);
  }
  for(let j=0;j<29;j++){
    const a=TAU*(j+.26*rand())/29;
    const [x,z]=polar(72+rand()*5,a);
    const y=rand()*4+.9;
    const r=6+rand()*7;
    prism(x,y-23,z,r*1.66,23,r,8,0x68608c,0x645695);
    if(j%8===1){
      spire(x,y,z,13+rand()*8);spire(x-4,y,z+1,10);spire(x+5,y,z+3,8);
    }
    for(let i=0;i<5;i++){
      const [dx,dz]=polar(r*.9*rand(),TAU*rand());
      pine(x+dx,y,z+dz,2+4*rand());
    }
  }
  for(let j=0;j<13;j++){
    const a=TAU*(j+.33*rand())/13+.07;
    const [x,z]=polar(51+rand()*9,a);
    const y=1.6+rand()*2.2;
    const r=4.2+rand()*3.8;
    cliff(x,y,z,r,12+rand()*7,0x98a965);
    if(j%3===0){
      gem(x,y,z,8+rand()*4,1.4);gem(x-2,y,z,5,-2.8);gem(x+1.6,y,z+1,4,1.8);
    }else{
      const h=5+rand()*3;
      const rx=sin(a)*2.5,rz=-cos(a)*2.5;
      for(const sign of [-1,1]){
        const px=x+rx*sign,pz=z+rz*sign;
        const height=sign===1?h:h*.7;
        prism(px,y,pz,1.18,height,.85,6,0x776485);
        prism(px,y+height,pz,1.2,.72,1.24,6,0xad8a9e,0xe7c2d4);
        prism(px,y+height-.43,pz,1.06,.34,1.07,6,0xffcf7f);
      }
      banner(x+rx,y+h+.6,z+rz,h*.58,a+Math.PI*.5,j%2?0x4cbbba:0xef6b6b);
    }
    for(let i=0;i<6;i++) {
      const [dx,dz]=polar(r*(.61+rand()*.31),TAU*rand());
      pine(x+dx,y,z+dz,2.4+rand()*5);
    }
    for(let i=0;i<4;i++){
      const [dx,dz]=polar(r*1.66,TAU*rand());
      const br=.38+rand()*.93;
      prism(x+dx,y-rand()*6,z+dz,br,-br*2,0,5,0x705592);
    }
  }
  for(let i=0;i<6;i++){
    const [x,z]=polar(51+rand()*18,(i+rand())*TAU/6);
    const y=10+rand()*5;
    cliff(x,y,z,2.1,5,0xb5b76d);
    pine(x,y,z,3);pine(x+1.25,y,z+1,1.8);
  }
  // Low-lying smoke catches the pink light beneath the islands.
  const mesh=new T.Mesh(geometry(),new T.ShaderMaterial({
    side:T.BackSide,vertexColors:true,
    uniforms:{mist:{value:color(map==='arena'?0xca83aa:map==='isles'?0xaabadd:0xb1b5c5)}},
    vertexShader:`
    varying vec3 vColor;
    varying vec3 cell;
    varying float haze;
    void main() {
      vec4 view=modelViewMatrix*vec4(position,1.);
      float d=length(view.xyz);
      float layer=smoothstep(56.,95.,length(position.xz));
      cell=position;
      haze=clamp(.06+.36*smoothstep(34.,105.,d)+.43*layer,.06,.88);
      vColor=color;
      gl_Position=projectionMatrix*view;
    }`,
    fragmentShader:`
    varying vec3 vColor;
    varying vec3 cell;
    varying float haze;
    uniform vec3 mist;
    void main() {
      // Blocky, world-locked cut stone, moss, needles and amethyst faces.
      vec3 p=fract(floor(cell*vec3(2.,2.2,2.))*vec3(.1031,.11369,.13787));
      p+=dot(p,p.yzx+19.19);
      float grain=fract((p.x+p.y)*p.z);
      float tone=.84+.085*floor(grain*5.);
      vec3 tile=vColor*tone;
      vec3 col=mix(tile,mist,haze+(.78-haze)*exp(-max(0.,cell.y)*.87));
      if(cell.y<0.)col=mix(col,mist*1.18,smoothstep(0.,4.,-cell.y));
      gl_FragColor=vec4(col,1.);
      #include <colorspace_fragment>
    }`
  }));
  // Keep the decorative cliffs on the horizon, even if a wizard charges far
  // outside the playable ring. The lava remains fixed to world coordinates.
  mesh.frustumCulled=false;
  mesh.onBeforeRender=(renderer,scene,camera)=>{
    const {x,z}=camera.position;
    const k=1-25/Math.max(25,Math.hypot(x,z));
    mesh.position.set(x*k,0,z*k);
    mesh.updateMatrixWorld();
  };
  return mesh;
}

function makeSky(uniforms) {
  const mesh=new T.Mesh(new T.SphereGeometry(1,24,16),new T.ShaderMaterial({
    uniforms,side:T.BackSide,depthWrite:false,
    vertexShader:`
    varying vec3 vDir;
    void main() {
      vDir=position;
      gl_Position=(projectionMatrix*vec4(mat3(viewMatrix)*position,1.)).xyww;
    }`,
    fragmentShader:`
    varying vec3 vDir;
    uniform sampler2D sky;
    void main(){
      vec3 d=normalize(vDir);
      vec2 uv=vec2(.5+atan(d.x,-d.z)*.15915494,.115+d.y*1.52);
      vec3 col=texture2D(sky,uv).rgb;
      gl_FragColor=vec4(col,1.);
      #include <colorspace_fragment>
    }`
  }));
  mesh.frustumCulled=false;
  mesh.renderOrder=10;
  return mesh;
}

// Keep the signed distance identical to the gameplay test in maps.js.
const islandsGLSL=`
  float islands(vec2 p){
    vec2 a=abs(p);
    float u=max(a.x,a.y),v=min(a.x,a.y);
    float outer=length(vec2(u-19.5,v))-4.5;
    float bridge=max(max(11.-u,u-16.),v-2.);
    return min(length(p)-12.,min(outer,bridge));
  }
`;

function ground(uniforms,map,abyss=false) {
  const plane=new T.PlaneGeometry(340,340);
  plane.rotateX(-Math.PI/2);
  if(abyss)plane.translate(0,-6,0);
  return new T.Mesh(plane,new T.ShaderMaterial({
    uniforms,
    defines:{ISLES:map==='isles',RUINS:map==='ruins',ABYSS:abyss},
    vertexShader:`
    varying vec2 vGround;
    void main() {
      vGround=position.xz;
      gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);
    }`,
    fragmentShader:`
    varying vec2 vGround;
    uniform sampler2D grass;
    uniform sampler2D fire;
    uniform float t;
    uniform float radius;
    ${islandsGLSL}
    void main() {
      float d=radius>0.?length(vGround)-radius:100.;
      vec2 ddx=dFdx(vGround),ddy=dFdy(vGround);
      vec3 col;
      float farDist=length(vGround-cameraPosition.xz);
      #ifdef ABYSS
        col=texture2D(fire,vGround/43.+vec2(t*.006,0.)).rgb;
        col=mix(col,vec3(.58,.65,.82),smoothstep(20.,80.,farDist));
      #else
        #ifdef ISLES
          d=max(d,islands(vGround));
          if(d>0.)discard;
        #endif
        if(d<=0.){
          col=textureGrad(grass,.5+vGround/48.,ddx/48.,ddy/48.).rgb;
          float sun=.5+.5*sin(dot(vGround,vec2(.29,.176))+t*.11);
          col*=mix(vec3(.91,.93,1.08),vec3(1.11,1.03,.96),sun);
        }else{
          #ifdef RUINS
            col=textureGrad(fire,vGround/43.,ddx/43.,ddy/43.).rgb;
            col=mix(col,vec3(.56,.51,.56),smoothstep(3.,34.,d));
            col=mix(col,vec3(.8,.3,.22),.48*exp(-d*.37));
          #else
            col=textureGrad(fire,.5+vGround/20.,ddx/20.,ddy/20.).rgb;
            float glow=.5+.5*sin(dot(vGround,vec2(.73,.41))-t*1.6);
            col*=mix(vec3(.94,.88,.94),vec3(1.11,1.05,1.),glow);
            float depth=min(length(vGround),farDist+max(0.,29.-length(cameraPosition.xz)));
            col=mix(col,vec3(.42,.095,.23),smoothstep(24.,46.,depth));
            col=mix(col,vec3(.61,.23,.39),smoothstep(42.,79.,depth));
          #endif
        }
        if(abs(d)<2.5) {
          float wave=sin(vGround.x*2.+t*2.)*cos(vGround.y*2.7-t*1.5);
          #ifdef RUINS
            col+=vec3(.9,.06,.02)*exp(-abs(d)*3.);
            col=mix(col,vec3(1.,.43,.28),1.-smoothstep(.085,.15,abs(d)));
          #else
            col+=vec3(1.,.22,.02)*exp(-abs(d)*(3.1+wave));
            col=mix(col,vec3(1.,.92,.48),1.-smoothstep(.065,.14,abs(d)));
            col=mix(col,vec3(1.,.69,.2),.75*(1.-smoothstep(.017,.048,abs(d+.29))));
          #endif
        }
      #endif
      gl_FragColor=vec4(col,1.);
      #include <colorspace_fragment>
    }`
  }));
}

function garden(uniforms,map) {
  const rand=rng(337);
  const {tri,geometry}=triangles();
  for(let i=0;i<245;i++){
    const [x,z]=polar(i<93?20.72+rand()*.84:7.8+rand()*12.7,rand()*TAU);
    if(map==='isles'&&(islandDistance(x,z)>-.48||Math.max(Math.abs(x),Math.abs(z))<16&&Math.min(Math.abs(x),Math.abs(z))<2.6))continue;
    if(map==='ruins'&&i%3)continue;
    for(let n=0;n<5;n++){
      const dx=x+(rand()-.5)*.8,dz=z+.54*rand();
      const h=.1+.19*rand(),s=.055+.035*rand();
      const shade=rand()>.42?0xb5c55e:0x7ca14e;
      const [rx,rz]=polar(s,n*2.36);
      tri([dx-rx,0,dz-rz],[dx+rx,0,dz+rz],[dx+rx*2,h,dz+rz*2],shade);
    }
    if(i%4===0){
      const shade=i%3?0xffdc69:0xff9fbe;
      for(let j=0;j<4;j++){
        const [u,v]=polar(.116,TAU*j/4);
        tri([x,.22,z],[x+u-v*.72,.31,z+v+u*.72],[x+u+v*.72,.31,z+v-u*.72],shade);
      }
    }
  }
  return new T.Mesh(geometry(),new T.ShaderMaterial({
    uniforms,side:T.DoubleSide,vertexColors:true,
    vertexShader:`
    uniform float radius;
    varying vec3 vColor;
    void main(){
      vec3 p=position;
      float h=radius-length(p.xz);
      p.y=p.y*smoothstep(.04,.4,h)-.1*(1.-smoothstep(.0,.08,h));
      vColor=color;
      gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);
    }`,
    fragmentShader:`
    varying vec3 vColor;
    void main(){
      gl_FragColor=vec4(vColor,1.);
      #include <colorspace_fragment>
    }`
  }));
}

// One batch of five-by-five pixel blossoms. Each tip has a fixed world
// position and projects to the same size as the ground tufts around it.
function wildflowers(uniforms,flowers){
  const positions=[],colors=[];
  for(const {x,z,petal} of flowers){
    positions.push(x,.23,z);
    const tint=color(((petal&255)<<16)|(petal&0xff00)|((petal>>16)&255));
    colors.push(tint.r,tint.g,tint.b);
  }
  const geo=new T.BufferGeometry();
  geo.setAttribute('position',new T.Float32BufferAttribute(positions,3));
  geo.setAttribute('color',new T.Float32BufferAttribute(colors,3));
  const size=new T.Vector2();
  const mesh=new T.Points(geo,new T.ShaderMaterial({
    uniforms:{radius:uniforms.radius,scalePixels:{value:212}},vertexColors:true,
    vertexShader:`
    uniform float radius;
    uniform float scalePixels;
    varying vec3 petal;
    void main(){
      vec4 v=modelViewMatrix*vec4(position,1.);
      gl_Position=projectionMatrix*v;
      if(length(position.xz)>radius-.17)gl_Position.z=2.*gl_Position.w;
      gl_PointSize=clamp(scalePixels/max(.01,-v.z),2.,60.);
      petal=color;
    }`,
    fragmentShader:`
    varying vec3 petal;
    void main(){
      vec2 p=floor(gl_PointCoord*5.)-vec2(2.,1.);
      float d=abs(p.x)+abs(p.y);
      if(d<1.5)gl_FragColor=vec4(d<.5?vec3(.95,.33,.06):petal,1.);
      else if((p.x==0.&&p.y>1.)||(abs(p.x)==1.&&p.y==2.))
        gl_FragColor=vec4(p.x==0.?vec3(.14,.28,.08):vec3(.38,.52,.11),1.);
      else discard;
      #include <colorspace_fragment>
    }`
  }));
  mesh.onBeforeRender=renderer=>{
    mesh.material.uniforms.scalePixels.value=renderer.getDrawingBufferSize(size).y*.42;
  };
  return mesh;
}

function sparks(uniforms) {
  const count=280,rand=rng(401),p=[];
  for(let i=0;i<count;i++)p.push(rand()*TAU,rand(),rand());
  const geom=new T.BufferGeometry();
  geom.setAttribute('position',new T.Float32BufferAttribute(p,3));
  const mesh=new T.Points(geom,new T.ShaderMaterial({
    uniforms,transparent:true,blending:T.AdditiveBlending,depthWrite:false,
    vertexShader:`
    uniform float t;
    uniform float radius;
    varying float alpha;
    void main(){
      float a=position.x+t*.015;
      float f=fract(position.y+t*(.2+.22*position.z));
      float r=radius+.08+position.z*position.z*4.;
      float y=f*(1.+position.z*3.);
      vec3 p=vec3(cos(a)*r+.24*sin(t+a),y,sin(a)*r+.22*cos(t+a));
      vec4 v=modelViewMatrix*vec4(p,1.);
      alpha=sin(f*3.1416);
      gl_Position=projectionMatrix*v;
      gl_PointSize=clamp(72./max(1.,-v.z),1.,12.);
    }`,
    fragmentShader:`
    varying float alpha;
    void main() {
      vec2 uv=abs(gl_PointCoord-.5);
      float f=1.-step(.43,max(uv.x,uv.y));
      gl_FragColor=vec4(1.,.77,.35,f*alpha);
    }`
  }));
  mesh.frustumCulled=false;
  return mesh;
}

export class Arena {
  constructor(scene,map='arena') {
    this.scene=scene;
    this.previous={fog:scene.fog,background:scene.background};
    scene.fog=new T.Fog(map==='arena'?0xcc86aa:0xb2b9cd,35,115);
    scene.background=new T.Color(map==='arena'?0xf79fa6:0xd9cace);
    const hemi=new T.HemisphereLight(0xfff5ff,0xa18ac6,1.58);
    const sun=new T.DirectionalLight(map==='arena'?0xffdfb1:0xffe5c4,2.06);
    sun.position.set(-10,17,7);
    const rim=new T.DirectionalLight(0xaeccff,.72);
    rim.position.set(8,6,-14);
    const {grass,fire,sky,flowers}=terrainMaps(map);
    this.uniforms={sky:{value:surface(sky,false,true)},t:{value:0},radius:{value:24},grass:{value:surface(grass)},fire:{value:surface(fire,true)}};
    this.parts=[sun,hemi,rim,ground(this.uniforms,map),garden(this.uniforms,map),wildflowers(this.uniforms,flowers),skyline(map),makeSky(this.uniforms)];
    if(map==='isles')this.parts.push(ground(this.uniforms,map,true));
    else this.parts.push(sparks(this.uniforms));
    scene.add(...this.parts);
  }

  update(time,radius) {
    this.uniforms.t.value=time;
    this.uniforms.radius.value=radius;
  }

  dispose() {
    this.scene.remove(...this.parts);
    for(const m of this.parts){m.geometry?.dispose();m.material?.dispose()}
    this.uniforms.sky.value.dispose();
    this.uniforms.grass.value.dispose();
    this.uniforms.fire.value.dispose();
    Object.assign(this.scene,this.previous);
  }
}
