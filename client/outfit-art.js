// Each 14×14 miniature has one pixel of space around it for the ink outline.
// h,s,r,d are cloth, b,a,c are the sash and i,m,n are the cut crystal.
const hats=[
`
....hss.......
..hssrrr......
.srd.rrrd.....
.g...srrrd....
yfy..hrgrd....
.g..hsrfrd....
....sryfyrd...
...hsrrgrrd...
...ppygggpt...
...ttgimgtt...
..ssrtggtrdd..
.hssrrrrrrrdd.
yggssrrrrrdggo
..ooygggggoo..`,
`
..............
......yy......
.....yfgo.....
.y....gg....y.
yfy.hsggrrd.yg
.gyssyggordyg.
.ygssyggoorgg.
..yyyygggggg..
..gootmmtoog..
..yimgimggmg..
..gngoimgong..
..gyggoogggo..
...ooyyyyoo...
..............`,
`
..............
.....llxx.....
...llffxxxz...
..llxffxxxxz..
.llxxxxxuuuxz.
.luuxxxxuuuxz.
xfuuxxlxxxxxzz
xxxxxffuxxxuuz
zxxxxuuxxzzuvz
ozzzxxxxzzzoot
.uffooooouuvv.
..vuvuuuvuvv..
....vvvvvv....
..............`,
`
bb............
aybb..hssss...
aaybhsrrrrrrd.
.cbybdddrrddd.
.aaybsrrsrrrd.
..acybrrsrrd..
...ayarsrrrd..
....oyrrrrrd..
...hybbbbbac..
...aagyimaac..
...oggymgggo..
.hssdttttddrd.
ysrrrssrrrrrdo
.oyygggggggoo.`
]

const cloaks=[
`
....bbbbba....
..bbaccccaac..
.bacckkkkccac.
.baaaccaaabac.
.abbbaaabbbaa.
..caaabbbaaac.
...cccaacccc..
....baaacba...
...baacc.bac..
..baaaac.baac.
.baaaca..gyac.
.ygggc....cag.
aaaca......cc.
a..c..........`,
`
....bbbaaa....
...yggggggo...
...hsrrrrrd...
..ysrrryrrdo..
..ysrrryrrdo..
..ysrrygyrrgo.
.ysrrygimgddo.
.ysyygimggggo.
.grrrogggdddo.
.grrrrogrrddo.
ygrrsrrgrrddgo
gyggrrrrrrgggo
.aaaggggggaac.
..ooyyyyygoo..`,
`
....bbbaaa....
...saagygaac..
...rrgimgddd..
...drrogrdd...
..ybbadkbaao..
..gbaadkbaao..
..gbaad.raaog.
.ybaaad.raaag.
.gbaar...raago
ybaar....draao
gbagr.....rggo
ygsr......drgo
gsr........drg
rd..........dr`,
`
....fff.ff....
..fffuufffu...
.fffuufffufuu.
.fuuuffuuuuuv.
..uvvuuuvvuv..
..srvvuvvvrd..
..hsddmdddrd..
..srdiimddrd..
..sdddmdddrd..
.rsudddddudrv.
.rrrusssurrdv.
.fuuuuuuuuuuu.
ffuuffuuffuuvv
.vvv..vv..vvv.`
]

const staffs=[
`
..........ii..
.........ifim.
........iimmn.
.....y.iimmnn.
....yg.mmmnn.y
....yg.nnnn.go
....oyg....go.
....gyoggggo..
...pgopoooo...
..gpt.........
.pggo.........
.pt...........
ygt...........
go............`,
`
........yggo..
......yygo....
.....yfg......
....yfg....i..
....ygg...imm.
....gmo....n..
....oggg....oy
.....yggggggo.
....gdooooo...
...sdg........
..gsd.........
.sgdo.........
ygd...........
go............`,
`
.........yg...
........yggo..
.......hsrrd..
......srrdddo.
.....yyggggggo
......tmimnnt.
......tifimmt.
......tyyfint.
.....gygggggo.
....pgoooooo..
...gpt........
..pggt........
.ypt..........
go............`,
`
........y.....
....y...f...g.
....yg.yyy.go.
.....oygggyo..
.....ygimngo..
...yygimfmnggo
.....ogmmngo..
.....oyggggo..
....gy.ogo.go.
...pgo..g...o.
..gpt...o.....
.pggt.........
ypt...........
go............`
]

// Compile the silhouettes once. Only the dyes change when the player switches skins.
function paths(art){
  const rows=art.trim().split('\n')
  const pixel=(x,y)=>{
    const c=rows[y-1]?.[x-1]
    return c==='.' ? null : c
  }
  const runs={}
  for(let y=0;y<16;y++){
    let row=''
    for(let x=0;x<16;x++){
      const outline=pixel(x-1,y)||pixel(x+1,y)||pixel(x,y-1)||pixel(x,y+1)
      row+=pixel(x,y)||(outline?'k':'.')
    }
    for(const {index,0:run} of row.matchAll(/([a-z])\1*/g)){
      const color=run[0]
      runs[color]=(runs[color]||'')+`M${index} ${y}h${run.length}v1h-${run.length}z`
    }
  }
  return Object.entries(runs)
}

const sprites=[hats,cloaks,staffs].map(slot=>slot.map(paths))
function mix(a,b,t){
  const rgb=[1,3,5].map(i=>{
    const from=parseInt(a.slice(i,i+2),16),to=parseInt(b.slice(i,i+2),16)
    return Math.round(from+(to-from)*t).toString(16).padStart(2,'0')
  })
  return '#'+rgb.join('')
}
export function outfitIcon(slot,index,palette){
  const [r,d,a,m]=palette,x=mix('#ed4142',r,.2)
  const colors={
    k:'#170d2a',f:'#fffbdf',y:'#ffea93',g:'#ffc34d',o:'#bb622d',p:'#d58b51',t:'#783841',
    u:'#ffedbc',v:'#bf967c',x,l:mix(x,'#ffb889',.55),z:mix(x,'#730f39',.5),
    h:mix(r,'#fff5ff',.6),s:mix(r,'#f3d9ff',.3),r,d,
    b:mix(a,'#fff2bb',.5),a,c:mix(a,'#512341',.48),
    i:mix(m,'#ffffff',.68),m,n:mix(m,d,.55)
  }
  const body=sprites[slot][index].map(([key,path])=>
    `<path fill="${colors[key]}" d="${path}"/>`
  ).join('')
  return `<svg aria-hidden="true" viewBox="0 0 16 16" shape-rendering="crispEdges">${body}</svg>`
}
