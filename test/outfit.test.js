import test from 'node:test'
import assert from 'node:assert/strict'
import * as T from '../client/three.js'
import {normalizeOutfit,piece,withPiece,slots} from '../client/outfit.js'
import {outfitIcon} from '../client/outfit-art.js'
import {wardrobe,lobby} from '../client/views.js'
import {mage,skins} from '../client/mage.js'
import {dispose} from '../client/model-parts.js'
import {Showcase} from '../client/showcase.js'
import {Battle} from '../client/battle.js'

function installDocument(t){
  const element=()=>({appendChild(){},style:{setProperty(){}},querySelector:()=>({}),
    getContext:()=>({createRadialGradient:()=>({addColorStop(){}}),fillRect(){}})})
  globalThis.document={createElement:element,querySelector:element}
  t.after(()=>delete globalThis.document)
}

test('Each of the 64 looks can be edited one piece at a time with wraparound',()=>{
  for(let code=0;code<64;code++){
    assert.equal(normalizeOutfit(code),code)
    for(let i=0;i<3;i++){
      const index=piece(code,i)
      for(const delta of [-1,1]){
        const edited=withPiece(code,i,index+delta)
        assert.equal(piece(edited,i),(index+delta+4)%4)
        assert.equal(withPiece(edited,i,index),code)
      }
    }
  }
})

test('Each palette has distinct thumbnails and the fitting room shows the saved choices',()=>{
  for(const [skin,palette] of skins.entries()){
    const icons=new Set()
    for(const [slot,part] of slots.entries())for(const index of part.styles.keys()){
      const svg=outfitIcon(slot,index,palette)
      assert.doesNotMatch(svg,/undefined|NaN/)
      assert.match(svg,/shape-rendering="crispEdges"/)
      icons.add(svg)
    }
    assert.equal(icons.size,12)
    const html=wardrobe(skin,45)
    assert.equal((html.match(/data-a="piece"/g)||[]).length,12)
    assert.equal((html.match(/aria-pressed="true"/g)||[]).length,3)
    const players=[{id:'p',skin,outfit:45,name:'Mage',online:true}]
    const roster=lobby({host:'p',code:'ABCDE',players,mode:'ffa'},'p')
    for(const name of ['Корона','Северный','Фонарь']){
      assert.ok(html.includes('aria-live="polite">'+name+'</span>'))
      assert.ok(roster.includes(name))
    }
  }
})

test('Preview replaces a previous outfit without accumulating detached models',t=>{
  installDocument(t)
  const show=new Showcase(2,34)
  const initial=show.hero
  let disposed=0
  initial.g.traverse(o=>o.geometry?.addEventListener('dispose',()=>disposed++))
  show.change(2,55,true)
  assert.ok(disposed>0)
  assert.equal(show.hero.outfit,55)
  assert.equal(initial.g.parent,null)
  show.change(2,34)
  assert.equal(show.heroes.size,1)
  assert.equal(show.hero.outfit,34)
  assert.equal(show.hero.g.parent,show.scene)
  show.change(3,34)
  assert.equal(show.hero.outfit,34)
  assert.equal(show.heroes.size,2)
})

test('Animated outfits are geometrically distinct at both levels of detail',t=>{
  installDocument(t)
  for(const detail of [false,true]){
    const forms=new Set(),scene=new T.Scene()
    for(const id of [0,1,2,3,4,8,12,16,32,48,63]){
      const model=mage(scene,0,detail,id)
      model.cast()
      model.update(.12,.06,3,.2)
      model.g.updateMatrixWorld()
      const counts=[]
      model.g.traverse(o=>{
        assert.ok(o.matrixWorld.elements.every(Number.isFinite))
        if(!o.isMesh)return
        const {position,uv}=o.geometry.attributes
        counts.push(position.count)
        assert.ok(position.array.every(Number.isFinite))
        if(uv)assert.ok(uv.array.every(v=>v>0&&v<1))
      })
      forms.add(counts.join('/'))
      dispose(model.g)
    }
    assert.equal(forms.size,11)
  }
})

test('Rotating the widest staff and feathered hat stays clear of the fitting panel',t=>{
  installDocument(t)
  const show=new Showcase(2,63),point=new T.Vector3(),vp=new T.Matrix4(),transform=new T.Matrix4()
  for(const [w,h] of [[768,600],[1103,928],[1920,1080]]){
    show.resize(w,h)
    show.camera.updateMatrixWorld()
    vp.multiplyMatrices(show.camera.projectionMatrix,show.camera.matrixWorldInverse)
    for(let i=0;i<16;i++){
      show.hero.g.rotation.y=i*Math.PI/8
      show.hero.update(i*.33,0)
      show.scene.updateMatrixWorld()
      let left=1,right=0,top=1,bottom=0
      show.hero.g.traverse(o=>{
        if(!o.isMesh)return
        transform.multiplyMatrices(vp,o.matrixWorld)
        const p=o.geometry.attributes.position
        for(let j=0;j<p.count;j++){
          point.fromBufferAttribute(p,j).applyMatrix4(transform)
          const x=(1+point.x)/2,y=(1-point.y)/2
          left=Math.min(x,left);right=Math.max(x,right)
          top=Math.min(y,top);bottom=Math.max(y,bottom)
        }
      })
      assert.ok(left>.47&&right<1&&top>0&&bottom<.85)
    }
  }
})

test('A prewarmed model can only go to a player with the matching colour and outfit',t=>{
  installDocument(t)
  const scene=new T.Scene(),standby=[mage(scene,0,false,5),mage(scene,1,false,0)]
  const [ready,unused]=standby
  const battle={id:'a',scene,standby,models:new Map(),feedback(){},setupHud(){},updateHud(){}}
  const players=[0,5,5,35].map((outfit,i)=>({
    id:'abcd'[i],name:'Mage',skin:i===3?1:0,outfit,alive:true,x:i,z:0,ax:0,az:1
  }))
  Battle.prototype.ingest.call(battle,{players,time:0,events:[]})
  const models=[...battle.models.values()]
  assert.deepEqual(models.map(m=>m.outfit),[0,5,5,35])
  assert.equal(models[1],ready)
  assert.equal(new Set(models.map(m=>m.g)).size,4)
  assert.equal(unused.g.parent,null)
  dispose(scene)
})
