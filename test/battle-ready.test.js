import test from 'node:test'
import assert from 'node:assert/strict'
import {Battle,prepareArena} from '../client/battle.js'

function installHud(t){
  globalThis.innerWidth=1280
  globalThis.innerHeight=720
  globalThis.window={addEventListener(){}}
  globalThis.document={
    addEventListener(){},
    querySelector:()=>({classList:{toggle(){},remove(){}}})
  }
  t.after(()=>{
    for(const key of ['window','document','innerWidth','innerHeight'])delete globalThis[key]
  })
}

test('preparation shares one shader compilation and transfers the scene to one match',async t=>{
  const timer=t.mock.method(globalThis,'setInterval')
  let release,compiled,camera,calls=0
  const textures=[]
  const renderer={
    initTexture(texture){textures.push(texture)},
    compileAsync(scene,cam){
      calls++
      compiled=scene
      camera=cam
      return new Promise(resolve=>{release=resolve})
    }
  }
  const ready=Promise.all([prepareArena(renderer),prepareArena(renderer)])
  assert.equal(calls,1)
  release()
  await ready
  await prepareArena(renderer)
  assert.equal(calls,1)
  assert.equal(timer.mock.callCount(),0)
  installHud(t)
  const battle=new Battle('a',()=>{})
  try{
    assert.equal(battle.scene,compiled)
    assert.equal(battle.camera,camera)
    assert.equal(camera.aspect,1280/720)
    const {sky,grass,fire}=battle.arena.uniforms
    assert.deepEqual(textures,[sky.value,grass.value,fire.value,battle.fx.sheet])
    assert.equal(battle.reticle.parent,compiled)
  }finally{battle.dispose()}
  const next=new Battle('b',()=>{})
  try{assert.notEqual(next.scene,compiled)}finally{next.dispose()}
})

test('software preparation needs no WebGL, HUD or player data',async t=>{
  await prepareArena({software:true,compileAsync:assert.fail,initTexture:assert.fail})
  installHud(t)
  const battle=new Battle('a',()=>{},true)
  try{
    assert.equal(typeof battle.scene.userData.drawGround,'function')
    assert.equal(battle.scene.userData.fx,battle.fx)
  }finally{battle.dispose()}
  assert.equal(battle.scene.userData.fx,undefined)
  assert.equal(battle.scene.userData.drawGround,undefined)
})

test('failed compilation releases every uploaded texture and allows retry',async t=>{
  let disposed=0
  await assert.rejects(prepareArena({
    initTexture(texture){texture.addEventListener('dispose',()=>disposed++)},
    async compileAsync(){throw Error('compile failed')}
  }),/compile failed/)
  assert.equal(disposed,4)
  await prepareArena({})
  installHud(t)
  new Battle('a',()=>{}).dispose()
})
