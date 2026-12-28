mergeInto(LibraryManager.library, {
  SpellBrawl_GetViewport: function (width, height) {
    HEAP32[width >> 2] = Module.canvas.clientWidth;
    HEAP32[height >> 2] = Module.canvas.clientHeight;
  },

  SpellBrawl_IsMobile: function () {
    // A touch-capable laptop can still have a mouse as its primary pointer.
    var canvas = Module.canvas;
    if (!canvas.spellBrawlTouch)
      canvas.spellBrawlTouch = window.matchMedia('(pointer: coarse) and (hover: none)');
    return navigator.maxTouchPoints > 0 && canvas.spellBrawlTouch.matches ? 1 : 0;
  }
});
