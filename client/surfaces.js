import * as T from './three.js'

// One small light/dye atlas for every skin. Vertex colours supply the pigment.
// Each swatch is mapped once before the parts are batched. One texel is ~7cm.
const size=128, pixels=new Uint8Array(size*size*4).fill(255)
const patches={}
const tones={
  'a':[66,62,90], 'b':[98,94,119], 'c':[122,120,143],
  '.':[154,154,154], 'd':[185,184,179], 'e':[214,215,204], 'f':[255,255,255]
}
export const gain=255/tones['.'][0]
export const neutral=.5/size
function patch(name,u,v,w,h,ink){
  patches[name]=[u,v,w,h]
  for(let y=0;y<h;y++)for(let x=0;x<w;x++){
    // The top line of a painted pattern is at the top of the mesh.
    const shade=typeof ink==='function'?ink(x,y):ink[y%ink.length][x%ink[0].length]
    pixels.set(tones[shade],4*(u+x+(v+h-y-1)*size))
  }
}
patch('plain',0,0,1,1,['.'])
// Rows of angular folds follow the bend of the crown and curl at the tip.
patch('hat',1,1,44,22,[
 'ccccbb...d...c....bc..',
 '..cccbb.dde..cc..bba..',
 'dd..cc..dd..cccbbbaacc',
 '.dd...dd...cc..bbacc..',
 'd..........dddd...c..d',
 '..ccc..c..dd..d...c...',
 'c..bcc.ccc..c....ccc.c',
 '....bbc...ccc.ddd..ccc',
 '.dd...c....ddddeed....',
 'dded....c.ddde....c..d',
 'd.dd..cc.....c....cccc',
 '....cc...cc.bb...ccc..',
 '..ccc..cccbb....c.....',
 'ccc...ccb...dd..cc..cc',
 '....cc.....ded...cc...',
 'd.....dd...dd...ccbb..',
 '.dd.dde...cc..bbbcc...',
 'b.....cc.cc..bb...ccbb',
 'c..bbbbccbbbccc....bbc',
 'cccbbaaabccccabbbbcccc',
 'bbbbbaabbbbbaaaaabbabb',
 'abbaaaabaaaabaaabbbbaa'
])
patch('brim',1,25,84,6,[
 'bbaccbbbbccbbb',
 'bccccbbccc..cc',
 '..cc....dd.c..',
 '.ddd...ddd....',
 'd.eed...c..ddd',
 '..dd...cc.dd..'
])
patch('braid',1,33,84,1,['fcebfcebfcebfcebeceb'])
patch('leather',1,35,48,4,['ddeddeeedddc','...dcc...ddc','cc..cc.bb..c','babcbbaabbcb'])
patch('coat',1,41,40,12,[
 'bbaaabbbcc','..bbccccbb','..cc...ccc','d..cded..c',
 '..c.dd.ccb','cbabbbccbb','abbc..bccb','..c..dc..b',
 '.dcc.dec..','edd.ddde.c','ddb.cdd.c.','.cb.b.c.cc'
])
patch('scarf',1,55,40,5,[
 'dedd..c.ddeee..dc..d',
 'dd..cc..dde...cc.dde',
 'cc.bb..d....cc.dd.d.',
 'cbb...dd..cbb..cc.cb',
 'bcccc...bbbccbbbbbba'
])
patch('tails',48,1,10,16,[
 'c.cdd.c.dc','c.dde.c.dd','..dec.dd.c','..ee..c..c',
 'cdde.c..cd','cdde.dc.c.','ddec.c..c.','ddc..c..cb',
 'dec..bcc.b','ee.c.bb.c.','ddccb.c.c.','..cbb.cc.b',
 'd..bb.cc.b','.d.cb..b.c','c.cbb..bbc','cb.b.cbb.c'
])
patch('wood',60,1,7,24,[
 'cc.edd.','bc.dd.c','b..de.c','b..dedc','c.dd.dc','c.ddc.c',
 'c.decbc','c.decb.','b.de.cc','b.dd.c.','b..ddc.','cc.dd..'
])
patch('facet',69,1,13,9,[
 'cddeee..ddd..','cddeef..dde..','d..eff..ded..','c..ee...dc..b',
 'c..d...ddc.cb','bc.....dec.bc','bcc.c..dc..bc','cbc.b.cc..b..','ccbbbbcccbbcc'
])
patch('hide',84,1,14,9,[
 '...ddccb....cd','..de...cc..dd.','..dd..cc..d...','dcc..c..ccc..c',
 '.c..bb...cc.cc','...bbc..cccbb.','cc..cc..d.bbc.','bcc....cc..cbb','cbbaabccbbaaaa'
])
// Basalt blocks, hairline joints and chipped edges on the old sun dial.
patch('paving',1,63,40,40,(x,y)=>{
  const t=y>>2,s=x+((t%2)*3), tile=s>>3
  const shade=(tile*3+t*7+tile*t)%9
  if(y%4===0)return s%8===7?'b':shade===4?'d':'c'
  if(s%8===0)return y%4===1?'d':'c'
  if((shade===1||shade===5)&&s%8>=5&&y%4<3)return 'c'
  if(shade===4&&s%8<3&&y%4===3)return 'e'
  return '..dcc.dd.'[shade]
})
patch('rock',45,63,24,14,[
 'c..dd.eed..d','...ddd.edddd','cc..dddd...d','ccc...dd.b..',
 'ccbb..cc.bb.','.cbb..ccc.bb','d.bbb...c..c','d.cbb.dd...c',
 '...cc..dd..c','..dd..dd...c','c.dd.ccc.bbc','b.cc.ccc.bb.',
 'bcc..cbccbb.','ab..cbb..bbc'
])
patch('moss',45,80,24,8,[
 'd..ddddeeedd','e.ddeeed..cd','edd.de.d..cd','..c.d..d.c.d',
 'cc.cd.c.bb.d','cb.cd.ccbb..','cb.cc.ccab.c','bb.bbbbbabbc'
])
export const atlas=new T.DataTexture(pixels,size,size)
atlas.magFilter=atlas.minFilter=T.NearestFilter
atlas.generateMipmaps=false
atlas.needsUpdate=true

// Inset the UVs slightly so rounding at an edge cannot pick a neighbouring patch.
export function paint(o,pattern,coords,count){
  const [x,y,w,h]=patches[pattern]
  const g=o.geometry, uv=g.attributes.uv
  const dst=g.attributes.swatch?.array||new Float32Array(g.attributes.position.count*2)
  for(let i=0;i<(count||dst.length/2);i++){
    const u=coords?coords[2*i]:Math.min(1,Math.max(0,uv.getX(i)))
    const v=coords?coords[2*i+1]:uv.getY(i)
    dst[i*2]=(x+.05+u*(w-.10))/size
    dst[i*2+1]=(y+.05+v*(h-.10))/size
  }
  g.setAttribute('swatch',new T.BufferAttribute(dst,2))
  return o
}
