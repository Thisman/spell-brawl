const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const { runInNewContext } = require('node:vm');

const source = readFileSync(join(__dirname, '../../Plugins/WebGL/WebClipboard.jslib'), 'utf8');
const code = 'ABC123', link = 'https://game.example/?room=ABC123&lang=en';

function bridge(writeText, allowSelection = true) {
  const library = {}, events = new Map(), selections = [], fields = new Set();
  const body = { appendChild: field => fields.add(field) };
  const canvas = {
    addEventListener: (type, f) => events.set(type, f),
    removeEventListener: (type, f) => { if (events.get(type) === f) events.delete(type); },
    getBoundingClientRect: () => ({ left: 30, top: 10, width: 800, height: 400 }),
    parentElement: body,
    focus() { document.activeElement = canvas; }
  };
  const document = {
    body,
    createElement: () => ({
      style: {},
      focus() { document.activeElement = this; },
      select() { this.selected = this.value; },
      remove() { fields.delete(this); }
    }),
    execCommand(command) {
      assert.equal(command, 'copy');
      selections.push(this.activeElement.selected);
      return allowSelection;
    }
  };
  runInNewContext(source, {
    LibraryManager: { library }, mergeInto: Object.assign, Module: { canvas },
    UTF8ToString: s => s, navigator: { clipboard: writeText && { writeText } }, document,
    window: canvas, lengthBytesUTF8: s => Buffer.byteLength(s), _malloc: size => Buffer.alloc(size),
    stringToUTF8: (text, buffer) => buffer.write(text)
  });
  library.SpellBrawl_WatchCopy(code, link, .7, .2, .2, .2, .3, .2, .2, .2);
  const emit = (type, x, props) => events.get('pointer' + type)?.({
    isPrimary: true, isTrusted: true, button: 0, pointerId: 7, clientX: x, clientY: 100, ...props
  });
  return { emit, fields, selections, document, canvas, stop: library.SpellBrawl_StopCopy,
    watch: library.SpellBrawl_WatchRoomPaste, take: library.SpellBrawl_TakeRoomPaste,
    paste(text, target = canvas) {
      let blocked = false;
      events.get('paste')?.({isTrusted: true, target, clipboardData: {getData: () => text},
        preventDefault: () => { blocked = true; }});
      return blocked;
    },
    tap(x) { emit('down', x); emit('up', x); },
    read: library.SpellBrawl_CopyResult, manual: library.SpellBrawl_ManualCopy };
}

test('only paste into the active game delivers a room code once and dismissal drops pending text', () => {
  const b = bridge();
  assert.equal(b.paste(code), false);
  b.watch(1);
  assert.equal(b.paste(code, {}), false);
  assert.equal(b.take(), 0);
  assert.equal(b.paste('  abc234\n'), true);
  assert.equal(b.take().toString(), 'abc234\0');
  assert.equal(b.take(), 0);
  b.paste(code);
  b.watch(0);
  assert.equal(b.take(), 0);
  assert.equal(b.paste(code), false);
});

test('copy starts inside pointerup and reports success only after the browser resolves it', async () => {
  const writes = [];
  const b = bridge(text => { writes.push(text); return Promise.resolve(); });
  for (const [x, text] of [[640, code], [300, link]]) {
    b.tap(x);
    assert.equal(writes.at(-1), text);
    assert.equal(b.read(text), 0);
    await Promise.resolve();
    assert.equal(b.read(text), 1);
    assert.equal(b.read(text), -1);
  }
  assert.deepEqual(writes, [code, link]);
  assert.deepEqual(b.selections, []);
});

test('both edges must be the same primary pointer and target, with no copy after dismissal', () => {
  const writes = [];
  const b = bridge(async text => writes.push(text));
  b.tap(45);
  b.emit('down', 640); b.emit('up', 300);
  b.emit('down', 640); b.emit('cancel', 640); b.emit('up', 640);
  b.emit('down', 640); b.emit('leave', 640); b.emit('up', 640);
  b.emit('down', 640); b.emit('up', 640, { pointerId: 9 });
  b.emit('down', 640, { isPrimary: false }); b.emit('up', 640, { isPrimary: false });
  b.stop();
  b.tap(640);
  assert.deepEqual(writes, []);
  assert.deepEqual(b.selections, []);
});

test('restricted iframe or missing API falls back to a real selection and restores canvas focus', async () => {
  for (const write of [undefined, () => { throw Error('blocked'); }, () => Promise.reject(Error('denied'))]) {
    const b = bridge(write);
    b.tap(640);
    await Promise.resolve();
    assert.deepEqual(b.selections, [code]);
    assert.equal(b.read(code), 1);
    assert.equal(b.fields.size, 0);
    assert.equal(b.document.activeElement, b.canvas);
  }
});

test('a late rejection cannot overwrite a newer copy or activate the fallback after leaving', async () => {
  const b = bridge(text => text === code ? Promise.reject(Error('blocked')) : Promise.resolve());
  b.tap(640); b.tap(300);
  await Promise.resolve();
  assert.equal(b.read(link), 1);
  b.tap(640); b.stop();
  await Promise.resolve();
  assert.deepEqual(b.selections, []);
});

test('fully denied writes leave a selectable read-only field for manual copying', () => {
  const b = bridge(undefined, false);
  b.tap(300);
  assert.equal(b.read(link), -1);
  b.stop();
  b.manual(link, .2, .2, .5, .15);
  assert.equal(b.document.activeElement.readOnly, true);
  assert.equal(b.document.activeElement.selected, link);
  b.stop();
  assert.equal(b.fields.size, 0);
  assert.equal(b.document.activeElement, b.canvas);
});
