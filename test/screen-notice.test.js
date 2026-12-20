import test from 'node:test'
import assert from 'node:assert/strict'
import {screenMode,noticeLabel,drawNotice} from '../client/screen-notice.js'

test('Turning a phone sideways cannot enable the arena',()=>{
  for(const [w,h] of [[320,480],[390,844],[430,932],[599,1024],[600,767],[767,767]]){
    assert.equal(screenMode(w,h),'small')
    assert.equal(screenMode(h,w),'small')
  }
  assert.match(noticeLabel('small'),/Экран слишком маленький/)
})

test('Tablet-sized windows require landscape and can return to play after rotation',()=>{
  for(const [w,h] of [[768,600],[1024,768],[1180,820],[1366,768],[1920,1080]]){
    assert.equal(screenMode(w,h),'play')
    assert.equal(screenMode(h,w),'rotate')
    assert.equal(screenMode(w,h),'play')
  }
  assert.notEqual(screenMode(900,900),'play')
  assert.match(noticeLabel('rotate'),/Поверните планшет/)
})

test('Both notices include the complete accessible message even before art loads',()=>{
  for(const [w,h] of [[390,844],[844,390],[768,1024]]){
    const labels=[],mode=screenMode(w,h)
    const context={
      save(){},restore(){},translate(){},scale(){},fillRect(){},resetTransform(){},
      getTransform:()=>({a:1,d:1,e:0,f:0}),
      fillText(text){labels.push(text)}
    }
    drawNotice(context,w,h,mode,{})
    const printed=[...new Set(labels)].slice(1).join(' ')
    assert.equal(printed,noticeLabel(mode))
  }
})
