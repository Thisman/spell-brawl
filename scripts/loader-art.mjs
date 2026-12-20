import {wizardPixels} from '../client/small-wizard.js'

// Reuse the notice sprite before Canvas, the game module or its textures load.
// Flatten the overlapping stamps, then combine horizontal runs of each dye.
export function loaderArt(){
  const rows=Array.from({length:40},()=>Array(40))
  wizardPixels((x,y,n,color)=>rows[y].fill(color,x,x+n))
  const paths=new Map()
  rows.forEach((row,y)=>{
    for(let x=0,end;x<row.length;x=end){
      const color=row[x]
      end=x+1
      while(end<row.length&&row[end]===color)end++
      if(color)paths.set(color,(paths.get(color)||'')+`M${x} ${y}h${end-x}v1H${x}Z`)
    }
  })
  return Array.from(paths,([color,d])=>`<path fill="${color}" d="${d}"/>`).join('')
}
