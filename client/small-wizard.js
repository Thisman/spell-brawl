// O outline, F face, B boots, P/V/L/H velvet, R/C/A scarf, G/Y/S gold trim.
const colors={
  O:'#1b102d', F:'#2a193e', B:'#533053', D:'#39215b',
  P:'#512780', V:'#793db2', L:'#a45ce0', H:'#d992ff',
  R:'#872849', C:'#d94a36', A:'#ff8536',
  G:'#bb672d', Y:'#ffbe39', S:'#fff291'
}

export function drawWizard(ctx,x,y,p){
  // Snap neighbouring runs to the same device pixel even at fractional zoom.
  const transform=ctx.getTransform()
  const X=i=>Math.round(transform.e+(x+i*p)*transform.a)
  const Y=j=>Math.round(transform.f+(y+j*p)*transform.d)
  ctx.save()
  ctx.resetTransform()
  wizardPixels((u,v,n,color)=>{
    ctx.fillStyle=color
    ctx.fillRect(X(u),Y(v),X(u+n)-X(u),Y(v+1)-Y(v))
  })
  ctx.restore()
}

export function wizardPixels(run){
  function stamp(left,top,rows){
    rows.forEach((row,j)=>{
      for(const match of row.matchAll(/([A-Z])\1*/g))
        run(left+match.index,top+j,match[0].length,colors[match[1]])
    })
  }
  // Boots and outstretched sleeves.
  const arm=[
    '..OOO.OO',
    '.OYYSOYSO',
    'OOAYYAYSO',
    'OAYYYYYGOOOO',
    '.OGAAAGOYLLLOOO',
    '..OOOOGYLVVVVVO',
    '......OYPVVVVVPO',
    '.......OOPPPPPPO',
    '.........OOODDDO',
    '............OOOO'
  ]
  const boot=['.OOOOOOOOO','OOBBBBBBBO','OBBBFFFDFO','OOOOOOOOOO']
  stamp(0,22,arm)
  stamp(40-16,22,arm.map(r=>r.padEnd(16,'.').split('').reverse().join('')))
  stamp(9,36,boot)
  stamp(21,36,boot.map(r=>r.split('').reverse().join('')))
  stamp(9,28,[
    '....OOOOOOOOOOOOOO....',
    '....OLVVVVPPVVPVPO....',
    '...OHLVVVVDGVVVPPOO...',
    '...OLLVVVVGYVVVPPPO...',
    '..OHLVVVPPGYVVVVPPOO..',
    '..OLVVVVPPGYVVVVPPDO..',
    '.OLVVVVVPPGYVVVVPPPDO.',
    'OHLVVVVPPPGYVVVVVPPPDO',
    'OGYYYYYYYYSSYYYYYYYGGO',
    '.OOOOOOOOOOOOOOOOOOOO.'
  ])
  stamp(9,17,[
    'OOOOOOOOOOOOOOOOOOOOOO',
    'OPDOOOOOOOOOOOOOOOODPO',
    'OVPOOOOOOOOOOOOOOOOPVO',
    'OLPOOFFFFOOOOFFFFOOPVO',
    'OLPOFSSYFFFFFFYSSFOPLO',
    'OVPOFSYYFFFFFFYYSFOPVO',
    '.OPOFYYGFFFFFFGYYFOPO.',
    '.OOOFFGFFFFFFFFGFFOOO.',
    '..OPOFFFFFFFFFFFFOPO..',
    '...OOOOOOOOOOOOOOOO...'
  ])
  // Loose end of the scarf.
  stamp(24,27,[
    '.OOOOOO......',
    'ORCCAAAO.....',
    'ORCCCAAOO....',
    '.ORCCCAAAOOO.',
    '..OOCRCCCAAO.',
    '....OORCCCO..',
    '......OOCCO..',
    '........OOO..'
  ])
  stamp(9,25,[
    '..OOOO........OOOOOO..',
    '.OAAACOOOOOOOOCAAAACO.',
    '.OCAAAAAAAAAAACCAYACO.',
    '..OCCCAAAAAACCRCAACRO.',
    '...ORRCCCCCCRRORCCRO..',
    '....OOORRRROOO.OOOO...',
    '.......OOOO...........'
  ])
  // Curled felt hat and broad brim.
  stamp(4,0,[
    '...............OOOOOOOO.........',
    '............OOOHHHHLLLVOO.......',
    '..........OOHHLLLVVVVVPVLO......',
    '.........OHLLLVVVVVPPPDVLOO.....',
    '........OHLLVVVVVVPPPOOPVLO.....',
    '.......OHLLVVVVVVVPPPO.OPVO.....',
    '......OHLLVVVVVVVVVVPO..OOO.....',
    '......OLLVVVVVVVVVVVVPO.........',
    '.....OHLLVVVVVVVVVVVVPPO........',
    '.....OLLVVVVVVVVVVVVPVPO........',
    '....OHLVVVVVVVVVVPPPPPPPO.......',
    '....OLLVVVVVVPPPPPDDDDDDO.......',
    '...ODDDDDDDDDDDDDDBBBBBBDO......',
    '...OBBBBBBBBBBBBBBBBBBDDDO......',
    '..OLDDBBBBBBBBBBDDDDDDPPVVOO....'
  ])
  stamp(2,14,[
    '.....OO.....................OO......',
    '...OOOHLVVVVVVVVVVVVVVVVVVVVVLLOO...',
    '.OOLLHHLLLVVVVVVVVVVVVVVVVVVVVVVLOO.',
    'OYSHHLLLLLLVVVVVVVVVVVVVVVVVVVPPPYYO',
    'OGGSSYYYYYYYYYYYYYYYYYYYYYYYYYYYYGGO',
    '.OOOGGGGGGGGGGGGGGGGGGGGGGGGGGGGOOO.',
    '....OOOOOOOOOOOOOOOOOOOOOOOOOOOO....'
  ])
  stamp(10,6,[
    '....O....',
    '...OSO...',
    '...OSO...',
    'OOOSYYOOO',
    'OSSSYYYYO',
    '.OGYYYGO.',
    '..OYYYO..',
    '.OSYOYYO.',
    '.OYOOOYO.',
    '.OO...OO.'
  ])
}
