import ru from './locales/network.ru.js'

// Keep names in room snapshots stable across clients and language changes.
export const botNames = Array.from({length:9}, (_,i) => ru['bot.'+i])
