import test from 'node:test'
import assert from 'node:assert/strict'
import {Scene,PerspectiveCamera,Matrix4} from '../client/three.js'
import {Match} from '../client/match.js'
import {Effects} from '../client/effects.js'
import {LowEffects} from '../client/low-effects.js'
import {BH,METEOR,FIRE,frames,tile,width} from '../client/pixel-fx.js'

const tick=1/30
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
    assert.equal(fx.scars.marks.size,1)
    step(151)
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
}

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
