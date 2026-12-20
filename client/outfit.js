import {t} from './i18n.js'

// Four shapes per piece, packed into one integer for room and match snapshots.
export const slots=/* @__PURE__ */ ['hat','cloak','staff'].map(key=>({
  get name(){return t('outfit.'+key)},
  get styles(){return t('outfit.'+key+'.styles')}
}))
// Vary all three pieces by seat without consuming gameplay randomness.
export const botOutfit=index=>index*23%64
export function normalizeOutfit(value){
  return Number.isInteger(value)&&value>=0&&value<64?value:0
}
export function piece(outfit,slot){
  return normalizeOutfit(outfit)>>(2*slot)&3
}
export function withPiece(outfit,slot,style){
  const shift=2*slot
  return (normalizeOutfit(outfit)&~(3<<shift))|((style&3)<<shift)
}
