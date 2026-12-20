import {language,translator} from './locale.js'
import uiRu from './locales/ui.ru.js'
import uiEn from './locales/ui.en.js'
import cardsRu from './locales/cards.ru.js'
import cardsEn from './locales/cards.en.js'
import viewsRu from './locales/views.ru.js'
import viewsEn from './locales/views.en.js'
import networkRu from './locales/network.ru.js'
import networkEn from './locales/network.en.js'

export {language}
export const t=/* @__PURE__ */ translator(
  [uiRu,cardsRu,viewsRu,networkRu],
  [uiEn,cardsEn,viewsEn,networkEn]
)
export const decimal=value=>language==='ru'?String(value).replace('.',','):String(value)
export const seconds=value=>t('unit.seconds',{value:decimal(value)})
