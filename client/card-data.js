// Canonical draft data, shared with the browser. Ranges and cooldowns use metres / seconds.
const palette = {
  'mobility': '#45e1cf', 'control': '#bd94ff', 'damage': '#ff9361',
  'arena': '#62ccff', 'defense': '#74e28d', 'ultimate': '#ffd051', 'item': '#f6c873'
}
function entry([id, icon, cd = 0, category = 'item', color = palette[category]]) {
  return {id, icon, cd, category, color}
}

export const basic = entry(['bolt', 'sparkle', .82, 'damage', '#ffe875'])

export const spells = [
  ['dash', 'chevrons-right', 5, 'mobility'],
  ['blink', 'orbit', 8, 'mobility', '#72caff'],
  ['rewind', 'undo-2', 17, 'mobility', '#c785ff'],
  ['leap', 'rabbit', 10, 'mobility'],
  ['rush', 'wind', 9, 'mobility'],
  ['veil', 'ghost', 15, 'defense', '#c9aeff'],
  ['recoil', 'rocket', 7, 'mobility', '#ff9a54'],

  ['hook', 'anchor', 9, 'control', '#ffc569'],
  ['swap', 'arrow-right-left', 13, 'control'],
  ['tether', 'link', 12, 'control'],
  ['repulse', 'move-diagonal-2', 8, 'control', '#ffe06e'],
  ['vortex', 'tornado', 12, 'control', '#6ba2ff'],
  ['rootfield', 'waypoints', 10, 'control', '#a6e959'],
  ['mute', 'volume-x', 13, 'control'],

  ['fireball', 'flame', 5, 'damage', '#ff6236'],
  ['scatter', 'fan', 6, 'damage'],
  ['ray', 'crosshair', 6, 'damage', '#49fff1'],
  ['chain', 'zap', 9, 'damage', '#a198ff'],
  ['boomerang', 'rotate-ccw', 6, 'damage', '#4bffee'],
  ['rock', 'mountain', 9, 'damage', '#ffb566'],
  ['frost', 'snowflake', 6, 'control', '#83eeff'],
  ['dart', 'syringe', 8, 'damage', '#a1ef44'],
  ['ricochet', 'shuffle', 8, 'damage', '#ff92de'],

  ['ice', 'waves', 11, 'arena', '#91ecff'],
  ['geyser', 'flame-kindling', 9, 'arena', '#ff743d'],
  ['mine', 'bomb', 8, 'arena', '#ff599b'],
  ['bomb', 'timer-reset', 10, 'arena', '#ff8e52'],
  ['trail', 'footprints', 13, 'arena', '#ff683e'],
  ['portal', 'door-open', 14, 'arena', '#db89ff'],

  ['aegis', 'shield', 14, 'defense'],
  ['heal', 'heart-pulse', 18, 'defense'],
  ['mirror', 'shield-check', 12, 'defense', '#6ecaff'],
].map(entry)

export const ults = [
  ['blackhole', 'orbit', 46, 'ultimate', '#ba6bff'],
  ['meteor', 'flame', 42, 'ultimate', '#ff6635'],
  ['swarm', 'sparkles', 38, 'ultimate'],
  ['tempest', 'cloud-lightning', 40, 'ultimate', '#89aaff'],
  ['quake', 'activity', 36, 'ultimate', '#ffb756'],
  ['sanctuary', 'castle', 52, 'ultimate', '#66ffd4'],
  ['juggernaut', 'swords', 45, 'ultimate', '#ff715b'],
  ['solar', 'sun', 35, 'ultimate'],
  ['shuffle', 'repeat', 36, 'ultimate', '#ed7dff'],
  ['blizzard', 'snowflake', 43, 'ultimate', '#6bcfff'],
].map(entry)

export const items = [
  ['heart', 'heart'],
  ['boots', 'footprints'],
  ['feather', 'feather'],
  ['watch', 'timer'],
  ['glove', 'hand-metal'],
  ['horn', 'megaphone'],
  ['anchor', 'anchor'],
  ['glass', 'flame'],
  ['fang', 'droplet'],
  ['moss', 'sprout'],
  ['potion', 'flask-round'],
  ['cloak', 'umbrella'],
  ['plate', 'shield-half'],
  ['lens', 'eye'],
  ['spark', 'sparkles'],
  ['plume', 'wind'],
].map(entry)
