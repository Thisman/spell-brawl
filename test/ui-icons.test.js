import test from 'node:test'
import assert from 'node:assert/strict'
import {icon} from '../client/icons.js'

const names=[
  'user-round','dices','play','plus','log-in','log-out','chevron-left','chevron-right','arrow-right',
  'book-open','gamepad-2','volume-2','volume-x','maximize','minimize','menu','x','check','swords',
  'users','crown','wifi-off','bot','link-2','copy','gem','timer','sparkles','trophy','skull',
  'rotate-cw','flame','settings'
]

test('Menu, lobby and HUD controls use distinct 16×16 pixel silhouettes',()=>{
  const silhouettes=new Set()
  for(const name of names){
    const svg=icon(name,18)
    assert.match(svg,/width="18" height="18" viewBox="0 0 16 16"/)
    assert.match(svg,/shape-rendering="crispEdges"/)
    assert.match(svg,/fill="currentColor"/)
    assert.match(svg,/stroke="none"/)
    const silhouette=svg.match(/<path d="([^"]+)"/)[1]
    assert.ok(!silhouettes.has(silhouette),name)
    silhouettes.add(silhouette)
    assert.notEqual(svg,icon('star',18),name)
    for(const [,x,y,w] of svg.matchAll(/M(-?\d+) (-?\d+)h(\d+)v1/g)){
      assert.ok(Number(x)>=0&&Number(x)+Number(w)<=16&&Number(y)>=0&&Number(y)<16,name)
    }
  }
  assert.equal(icon('unknown'),icon('star'))
  assert.match(icon('star'),/width="22" height="22"/)
})
