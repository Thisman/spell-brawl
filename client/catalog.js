import * as data from './card-data.js'
import {t} from './i18n.js'

// The book and HUD keep card references across language changes.
function localized(card) {
  return {
    ...card,
    get name() { return t('card.' + card.id + '.name') },
    get desc() { return t('card.' + card.id + '.desc') },
    get category() { return t('category.' + card.category) }
  }
}

export const basic = localized(data.basic)
export const spells = data.spells.map(localized)
export const ults = data.ults.map(localized)
export const items = data.items.map(localized)
