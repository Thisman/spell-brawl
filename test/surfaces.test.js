import test from 'node:test'
import assert from 'node:assert/strict'
import * as T from '../client/three.js'
import {mage,skins} from '../client/mage.js'
import {atlas} from '../client/surfaces.js'
import {Showcase} from '../client/showcase.js'
import {Raster} from '../client/raster.js'

function canvas(t){
  const ctx={
    createRadialGradient:()=>({addColorStop(){}}), fillRect(){},
    createImageData:(w,h)=>({data:new Uint8ClampedArray(w*h*4)}), putImageData(){}
  }
  const screen={getContext:()=>ctx}
  globalThis.document={createElement:()=>screen,body:{classList:{add(){}}}}
  t.after(()=>{delete globalThis.document})
  return screen
}

test('Both levels of mage detail retain their geometry and share the same pixel atlas',t=>{
  canvas(t)
  assert.equal(atlas.magFilter,T.NearestFilter)
  assert.equal(atlas.minFilter,T.NearestFilter)
  for(const detail of [true,false])for(const skin of skins.keys()){
    const m=mage(new T.Scene(),skin,detail)
    let vertices=0,painted=0
    m.g.traverse(o=>{
      if(!o.isMesh)return
      const {position,uv}=o.geometry.attributes
      vertices+=position.count
      if(!uv)return
      assert.equal(o.material.map,atlas)
      assert.equal(uv.count,position.count)
      assert.ok(uv.array.every(v=>v>0&&v<1))
      painted++
    })
    // Counts before the material pass, including the untextured luminous eyes.
    assert.equal(vertices,detail?12954:10854)
    assert.equal(painted,9)
  }
})

test('Software projection samples each nearest texel on an oblique plane',t=>{
  const renderer=new Raster(canvas(t))
  renderer.playing=false
  renderer.setSize(144,144)
  const camera=new T.PerspectiveCamera(60,1,.1,10)
  const scene=new T.Scene()
  const map=new T.DataTexture(new Uint8Array([
    255,0,0,255, 0,255,0,255, 0,0,255,255, 255,255,255,255
  ]),2,2)
  const plane=new T.Mesh(new T.PlaneGeometry(2,2),new T.MeshBasicMaterial({map}))
  plane.position.z=-2.8
  plane.rotation.y=.82
  scene.add(plane)
  renderer.render(scene,camera)
  for(const [x,y,color] of [[-.12,-.3,0xff0000ff],[.12,-.3,0xff00ff00],[-.12,.3,0xffff0000],[.12,.3,0xffffffff]]){
    const p=plane.localToWorld(new T.Vector3(x,y,0)).project(camera)
    const col=Math.round((1+p.x)*72),row=Math.round((1-p.y)*72)
    assert.equal(renderer.pixels[row*144+col],color)
  }
})

test('The CPU stage cache keeps depth and refreshes after a view change',t=>{
  const renderer=new Raster(canvas(t))
  renderer.playing=false
  const scene=new Showcase(0)
  renderer.setSize(320,180)
  scene.resize(320,180)
  scene.render(renderer,1,.016)
  const base=renderer.backdrop
  assert.ok(base.depth.some(v=>v>0))
  scene.change(2)
  scene.render(renderer,2,.016)
  assert.equal(renderer.backdrop,base)
  scene.resize(360,180)
  scene.render(renderer,3,.016)
  assert.notEqual(renderer.backdrop,base)
})
