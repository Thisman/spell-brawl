import test from 'node:test'
import assert from 'node:assert/strict'
import {book} from '../client/common.js'
import {basic,spells,ults,items} from '../client/card-data.js'
import {setLanguage} from '../client/locale.js'
import ru from '../client/locales/cards.ru.js'
import en from '../client/locales/cards.en.js'

test('Existing book entries change language without changing gameplay data',()=>{
  const cards=[basic,...spells,...ults,...items]
  const entries=cards.map(c=>book[c.id])
  for(const [language,strings] of [['ru',ru],['en',en],['ru',ru]]){
    setLanguage(language)
    for(const [i,data] of cards.entries()){
      const {id,category}=data
      const name=strings['card.'+id+'.name'],desc=strings['card.'+id+'.desc']
      const label=strings['category.'+category]
      assert.ok(name&&desc&&label,language+' '+id)
      assert.deepEqual(entries[i],{...data,name,desc,category:label})
    }
  }
})
