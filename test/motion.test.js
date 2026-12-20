import test from 'node:test'
import assert from 'node:assert/strict'
import {Steering} from '../client/motion.js'
test('A 60 ms tap between 300 ms network updates survives exactly once',()=>{
 const s=new Steering(0)
 s.record(1,0,20)
 s.record(0,0,80)
 assert.deepEqual(s.packet(300),{x:.2,z:0})
 assert.deepEqual(s.packet(600),{x:0,z:0})
})
test('Steering is normalized and the first packet after release stops immediately',()=>{
 const s=new Steering(0)
 s.record(1,1,0)
 const p=s.packet(300)
 assert.ok(Math.abs(Math.hypot(p.x,p.z)-1)<1e-8)
 s.record(0,0,390)
 assert.deepEqual(s.packet(400),{x:0,z:0})
})
