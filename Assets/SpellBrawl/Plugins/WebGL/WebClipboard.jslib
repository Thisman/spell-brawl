mergeInto(LibraryManager.library, {
  // Only watch the game canvas while the room field is focused. Native
  // browser text inputs (including the mobile keyboard) handle their own paste.
  SpellBrawl_WatchRoomPaste: function (enabled) {
    var previous = Module.spellBrawlPaste;
    if (previous) window.removeEventListener('paste', previous.listener, true);
    Module.spellBrawlPaste = null;
    if (!enabled) return;
    var state = Module.spellBrawlPaste = {};
    state.listener = function (event) {
      if (!event.isTrusted || !event.clipboardData || event.defaultPrevented) return;
      if (event.target !== Module.canvas && event.target !== document.body) return;
      var text = event.clipboardData.getData('text/plain').trim();
      if (!text) return;
      event.preventDefault();
      state.text = text.slice(0, 12);
    };
    window.addEventListener('paste', state.listener, true);
  },

  SpellBrawl_TakeRoomPaste: function () {
    var state = Module.spellBrawlPaste;
    if (!state || !state.text) return 0;
    var size = lengthBytesUTF8(state.text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(state.text, buffer, size);
    state.text = null;
    return buffer;
  },

  // Unity handles taps on the next repaint. Start the write in the original
  // browser event while user activation is still available (notably in Safari).
  SpellBrawl_WatchCopy: function (codePtr, linkPtr, cx, cy, cw, ch, lx, ly, lw, lh) {
    var canvas = Module.canvas;
    var code = UTF8ToString(codePtr), link = UTF8ToString(linkPtr);
    var state = Module.spellBrawlCopy = {};
    var pressed, pointer;

    function hit(event) {
      var rect = canvas.getBoundingClientRect();
      var x = (event.clientX - rect.left) / rect.width;
      var y = (event.clientY - rect.top) / rect.height;
      if (x >= cx && x < cx + cw && y >= cy && y < cy + ch) return code;
      if (x >= lx && x < lx + lw && y >= ly && y < ly + lh) return link;
    }

    function down(event) {
      if (!event.isTrusted || !event.isPrimary || event.button !== 0) return;
      pressed = hit(event);
      pointer = event.pointerId;
    }

    function cancel(event) {
      if (pointer === event.pointerId) pressed = null;
    }

    function up(event) {
      if (!event.isTrusted || !event.isPrimary || pointer !== event.pointerId) return;
      var text = pressed;
      pressed = null;
      if (!text || event.button !== 0 || text !== hit(event)) return;
      var request = state.request = { text: text, result: 0 };

      // Embedded players can lack clipboard-write permission. Copy a real
      // selection and keep Unity's window-level copy handler from replacing it.
      function fallback() {
        if (state !== Module.spellBrawlCopy || request !== state.request) return;
        var field = document.createElement('input');
        field.value = text;
        field.readOnly = true;
        field.style.cssText = 'position:fixed;top:0;left:0;opacity:0;pointer-events:none;font-size:16px';
        field.oncopy = function (e) { e.stopPropagation(); };
        try {
          document.body.appendChild(field);
          field.focus();
          field.select();
          request.result = document.execCommand('copy') ? 1 : -1;
        } catch (_) {
          request.result = -1;
        } finally {
          field.remove();
          canvas.focus();
        }
      }

      try {
        if (navigator.clipboard && navigator.clipboard.writeText)
          navigator.clipboard.writeText(text).then(function () { request.result = 1; }, fallback);
        else fallback();
      } catch (_) { fallback(); }
    }

    canvas.addEventListener('pointerdown', down, true);
    canvas.addEventListener('pointerup', up, true);
    canvas.addEventListener('pointercancel', cancel, true);
    canvas.addEventListener('pointerleave', cancel, true);
    state.dispose = function () {
      canvas.removeEventListener('pointerdown', down, true);
      canvas.removeEventListener('pointerup', up, true);
      canvas.removeEventListener('pointercancel', cancel, true);
      canvas.removeEventListener('pointerleave', cancel, true);
    };
  },

  SpellBrawl_CopyResult: function (textPtr) {
    var request = Module.spellBrawlCopy.request;
    if (!request || request.text !== UTF8ToString(textPtr)) return -1;
    if (request.result) Module.spellBrawlCopy.request = null;
    return request.result;
  },

  // A canvas field cannot provide the phone's native long-press Copy menu.
  SpellBrawl_ManualCopy: function (textPtr, x, y, w, h) {
    var canvas = Module.canvas;
    var field = document.createElement('input');
    field.value = UTF8ToString(textPtr);
    field.readOnly = true;
    field.style.cssText = 'position:absolute;box-sizing:border-box;background:#201534;color:#fff6e9;' +
      'border:2px solid #ffd865;outline:none;padding:0 10px;font:clamp(16px,2.4vh,24px) monospace;user-select:text;' +
      '-webkit-user-select:text;left:' + x*100 + '%;top:' + y*100 + '%;width:' + w*100 + '%;height:' + h*100 + '%';
    field.oncopy = function (e) { e.stopPropagation(); };
    field.onclick = function () { field.select(); };
    canvas.parentElement.appendChild(field);
    field.focus();
    field.select();
    Module.spellBrawlCopy = { dispose: function () { field.remove(); canvas.focus(); } };
  },

  SpellBrawl_StopCopy: function () {
    Module.spellBrawlCopy.dispose();
    Module.spellBrawlCopy = null;
  }
});
