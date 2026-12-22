const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { runInNewContext } = require('node:vm');

const source = readFileSync(join(__dirname, '../../Plugins/WebGL/Metrica.jslib'), 'utf8');
const game = 'https://melongeno.itch.io/spell-brawl';
const player = 'https://html-classic.itch.zone/html/42/index.html?room=PRIVATE&seat=SECRET';

function bridge(url = player, parent = 'https://melongeno.itch.io') {
  const library = {}, scripts = [], pending = [], window = {};
  const location = new URL(url);
  location.ancestorOrigins = parent ? [parent] : [];
  runInNewContext(source, {
    LibraryManager: { library }, mergeInto: Object.assign, Module: {}, UTF8ToString: s => s,
    window, location, Date: { now: () => 100 },
    document: { createElement: () => ({}), head: { appendChild: s => scripts.push(s) } },
    setTimeout: (callback, delay) => pending.push({ callback, delay })
  });
  return { window, scripts, pending, start: () => library.SpellBrawl_StartMetrica('1.2.3'),
    send: (goal, data) => library.SpellBrawl_MetricaEvent(goal, JSON.stringify(data)) };
}

test('only the hosted game loads the tag, including direct room invites', () => {
  for (const url of ['http://localhost:4174/?network=relay', 'https://other.example/html/42/',
    'https://html-classic.itch.zone.example/html/42/', 'http://html-classic.itch.zone/html/42/',
    'https://html-classic.itch.zone/other/', 'https://example.chatgpt.site/']) {
    const b = bridge(url);
    assert.equal(b.start(), 0);
    assert.equal(b.scripts.length, 0);
  }
  assert.equal(bridge(player, 'https://other.itch.io').start(), 0);
  assert.equal(bridge(player, '').start(), 1);
});

test('one explicit hit at the canonical address without invitation data', () => {
  const b = bridge();
  assert.equal(b.start(), 1);
  assert.equal(b.start(), 1);
  assert.equal(b.scripts.length, 1);
  assert.equal(b.scripts[0].src, 'https://mc.yandex.ru/metrika/tag.js?id=115218575');
  assert.equal(b.scripts[0].referrerPolicy, 'no-referrer');
  const calls = Array.from(b.window.ym.a, args => Array.from(args));
  assert.deepEqual(calls.map(c => c.slice(0, 2)), [[115218575, 'init'], [115218575, 'hit']]);
  const config = calls[0][2];
  assert.ok(config.defer && config.disableCookies);
  for (const option of ['webvisor','clickmap','trackForms','trackLinks','trackHash','sendTitle'])
    assert.equal(config[option], false);
  assert.equal(calls[1][2], game);
  assert.equal(calls[1][3].params['Игра']['Версия'], '1.2.3');
  assert.doesNotMatch(JSON.stringify(calls), /PRIVATE|SECRET|itch\.zone/);
});

test('seven rapid picks are spaced, other events are immediate and errors are isolated', () => {
  const b = bridge();
  b.start();
  const calls = [];
  b.window.ym = (...args) => calls.push(args);
  for (let step = 1; step <= 7; step++) b.send('sb_pick', { step });
  b.send('sb_round_start', {});
  b.send('', { 'Бой': { 'Место': 2 } });
  assert.deepEqual(calls.map(c => c[1]), ['reachGoal','reachGoal','params']);
  assert.deepEqual(b.pending.map(task => task.delay), [1100,2200,3300,4400,5500,6600]);
  for (const task of b.pending) task.callback();
  assert.deepEqual(calls.filter(c => c[2] === 'sb_pick').map(c => c[3].step), [1,2,3,4,5,6,7]);
  b.window.ym = () => { throw new Error('blocked'); };
  assert.doesNotThrow(() => b.send('sb_win'));
  b.scripts[0].onerror();
  b.window.ym = () => calls.push('unexpected');
  b.send('sb_exit');
  assert.equal(calls.length, 9);
});
