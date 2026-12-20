import test from 'node:test'
import assert from 'node:assert/strict'
import {Scene,PerspectiveCamera,Matrix4} from '../client/three.js'
import {Match} from '../client/match.js'
import {Effects} from '../client/effects.js'
import {LowEffects} from '../client/low-effects.js'
import {BH,METEOR,FIRE,SHAPE,SHARD,clipStart,frames,tile,width} from '../client/pixel-fx.js'
import {clips} from '../client/spell-clips.js'

const tick=1/30
// Read the actual frame submitted to each backend, including clips that
// start mid-row and continue across several rows of the shared sheet.
function clipFrames(fx,clip){
  const result=[]
  const count=fx.software?fx.count:fx.pixel.mesh.count
  for(let i=0;i<count;i++){
    const offset=fx.software?fx.stamps[i].base/4:0
    const row=fx.software?Math.floor(offset/width/tile):fx.pixel.tint.getY(i)
    const column=fx.software?(offset%width)/tile:fx.pixel.tint.getX(i)
    const frame=(row-clipStart)*frames+column-clip.start
    if(frame>=0&&frame<clip.count)result.push(frame)
  }
  return result
}
function cast(Fx,spell){
  const scene=new Scene()
  const fx=new Fx(scene)
  const match=new Match(['a','b'].map(id=>({id,name:id,picks:['blink','chain','heal',spell]})))
  match.input('a',{ax:0,az:-1,cast:4,d:17})
  function step(n){
    for(let i=0;i<n;i++){
      match.step(tick)
      const s=match.snapshot()
      fx.push(s.events,s)
      fx.update(tick,s)
    }
  }
  function sprites(row){
    if(fx.software)return fx.stamps.slice(0,fx.count).filter(s=>Math.floor(s.base/(width*tile*4))===row)
    const result=[]
    const batch=fx.pixel
    for(let i=0;i<batch.mesh.count;i++){
      const frame=batch.tint.getX(i)
      assert.ok(frame>=0&&frame<frames)
      if(batch.tint.getY(i)!==row)continue
      const m=new Matrix4()
      batch.mesh.getMatrixAt(i,m)
      result.push({w:m.elements[0]*2,y:m.elements[13]})
    }
    return result
  }
  return {fx,scene,step,sprites}
}

for(const Fx of [Effects,LowEffects]){
  test(Fx.name+' contracts the singularity at the end of its pull and explodes on the authoritative tick',()=>{
    const {fx,scene,step,sprites}=cast(Fx,'blackhole')
    step(30)
    assert.equal(sprites(BH).length,1)
    const size=sprites(BH)[0].w
    step(89)
    assert.ok(sprites(BH)[0].w<size)
    step(1)
    assert.ok(fx.events.some(({e})=>e.spell==='blackhole'&&e.kind==='burst'&&e.r===10))
    step(30)
    assert.equal(sprites(BH).length,0)
    assert.equal(fx.events.length,0)
    fx.dispose()
    assert.equal(scene.children.length,0)
    assert.equal(scene.userData.fx,undefined)
  })
  test(Fx.name+' draws a descending meteor, 5s of fire and a short-lived cooling mark',()=>{
    const {fx,step,sprites}=cast(Fx,'meteor')
    step(1)
    const initial=sprites(METEOR)[0].y
    step(49)
    assert.ok(sprites(METEOR)[0].y<initial)
    assert.equal(fx.scars.marks.size,0)
    step(1)
    assert.equal(sprites(METEOR).length,0)
    assert.ok(sprites(FIRE).length>0)
    assert.deepEqual(clipFrames(fx,clips.eruption),[0])
    assert.equal(fx.scars.marks.size,1)
    step(90)
    assert.equal(clipFrames(fx,clips.eruption).length,0)
    assert.ok(clipFrames(fx,clips.flame).length>0)
    step(61)
    assert.equal(clipFrames(fx,clips.flame).length,0)
    assert.equal(sprites(FIRE).length,0)
    assert.equal(fx.scars.marks.size,1)
    step(75)
    assert.equal(fx.scars.marks.size,0)
    fx.dispose()
  })
  test(Fx.name+' rebuilds a late-join scorch mark from active fire alone',()=>{
    const fx=new Fx(new Scene())
    fx.update(tick,{players:[],zones:[{x:0,z:0,id:1,owner:'a',kind:'fire',spell:'meteor',r:7,left:.5,duration:5,color:'#ff6635'}]})
    assert.equal(fx.scars.marks.size,1)
    assert.ok(fx.scars.marks.get('a').end<.6)
    fx.dispose()
  })
  test(Fx.name+' plays warp backwards at departure, forwards at arrival and stops both',()=>{
    const fx=new Fx(new Scene())
    fx.push([{kind:'blink',spell:'blink',x:0,y:1,z:0,x2:5,y2:1,z2:1,color:'#72caff'}])
    const state={players:[]}
    for(let i=0;i<clips.warp.count;i++){
      fx.update((i===0?.5:1)*.55/clips.warp.count,state)
      assert.deepEqual(clipFrames(fx,clips.warp),[clips.warp.count-1-i,i])
    }
    fx.update(.05,state)
    assert.equal(clipFrames(fx,clips.warp).length,0)
    fx.dispose()
  })
  test(Fx.name+' resumes storm pulses and skips an expired healing animation on join',()=>{
    const fx=new Fx(new Scene())
    const zone={id:1,x:0,z:0,r:6,duration:7,left:3.75,color:'#89aaff'}
    const zones=[{...zone,kind:'storm'},{...zone,kind:'heal',id:2}]
    fx.update(tick,{players:[],zones})
    assert.deepEqual(clipFrames(fx,clips.strike),[3,3])
    assert.deepEqual(clipFrames(fx,clips.heal),[])
    zones[0].left=3.5
    zones[1].left=6.3
    fx.update(tick,{players:[],zones})
    assert.deepEqual(clipFrames(fx,clips.strike),[0,0])
    assert.deepEqual(clipFrames(fx,clips.heal),[10])
    fx.dispose()
  })
}

test('Spell batches are planes, including shields, particles and beams',()=>{
  const scene=new Scene(),fx=new Effects(scene)
  assert.ok(scene.children.every(mesh=>mesh.geometry.type==='PlaneGeometry'))
  fx.update(tick,{players:[{alive:true,shield:8,x:0,y:0,z:0}]})
  assert.ok(fx.pixel.mesh.count>0)
  assert.equal(fx.patch.mesh.count,0)
  fx.dispose()
})

test('A tinted billboard stays upright at different camera yaw and pitch',()=>{
  const fx=new LowEffects(new Scene())
  fx.sprite(SHAPE,SHARD,0,0,0,1.3,2.1,1,'#00ff00')
  const camera=new PerspectiveCamera(55,1,.1,100)
  const from=(x,y,z)=>{
    camera.position.set(x,y,z)
    camera.lookAt(0,0,0)
    camera.updateMatrixWorld()
    const pixels=new Uint32Array(128*128)
    fx.drawSprites({width:128,height:128,pixels,depth:new Float32Array(pixels.length),
      vp:new Matrix4().multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse)},camera)
    return pixels
  }
  const front=from(0,0,5)
  assert.ok(front.some(pixel=>(pixel&0xffffff)===0x00ff00))
  assert.deepEqual(from(3,4,0),front)
  assert.deepEqual(from(0,0,-5),front)
  fx.dispose()
})

test('A ribbon crossing the near plane clips to the screen and respects occlusion',()=>{
  const fx=new LowEffects(new Scene())
  const camera=new PerspectiveCamera(60,1,.1,100)
  const raster={
    width:128,height:128,pixels:new Uint32Array(128*128),depth:new Float32Array(128*128),
    vp:camera.projectionMatrix
  }
  // The beam begins behind the camera and exits the visible area on the left.
  fx.line(-1,0,1,1,0,-4,.09,'#ffb747')
  fx.drawSprites(raster,camera)
  assert.ok(raster.pixels[64*128])
  assert.ok(raster.pixels[64*128+90])
  assert.equal(raster.pixels[64*128+100],0)
  assert.equal(raster.pixels[74*128+90],0)
  raster.pixels.fill(0)
  raster.depth.fill(1/2)
  fx.drawSprites(raster,camera)
  assert.ok(raster.pixels[64*128])
  assert.equal(raster.pixels[64*128+90],0)
  fx.dispose()
})

test('Software sprites obey occlusion and project the opaque dark event horizon',()=>{
  const {fx,step}=cast(LowEffects,'blackhole')
  step(40)
  const camera=new PerspectiveCamera(55,1,.1,100)
  camera.position.set(0,1.8,11)
  camera.updateMatrixWorld()
  const raster={
    width:128,height:128,pixels:new Uint32Array(128*128),depth:new Float32Array(128*128),
    vp:new Matrix4().multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse)
  }
  raster.depth.fill(1)
  fx.drawSprites(raster,camera)
  assert.ok(!raster.pixels.some(Boolean))
  raster.depth.fill(0)
  fx.drawSprites(raster,camera)
  assert.equal(raster.pixels[64*128+64],0xff190408)
  assert.ok(raster.pixels.some(p=>(p&255)>200))
  fx.dispose()
})
