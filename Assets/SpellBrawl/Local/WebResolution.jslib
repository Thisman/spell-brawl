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
  },

  SpellBrawl_SetResolution: function (height) {
    // Keep Unity's CSS-to-input mapping. The framebuffer follows the current
    // aspect ratio even when itch.io switches the player to fullscreen.
    var canvas = Module.canvas;
    canvas.spellBrawlHeight = height;
    function resize() {
      if (!canvas.clientHeight || !canvas.clientWidth) return;
      var ratio = canvas.spellBrawlHeight / canvas.clientHeight || window.devicePixelRatio || 1;
      var w = Math.round(canvas.clientWidth * ratio);
      var h = Math.round(canvas.clientHeight * ratio);
      if (canvas.width !== w) canvas.width = w;
      if (canvas.height !== h) canvas.height = h;
    }
    if (!canvas.spellBrawlResize) {
      canvas.spellBrawlResize = resize;
      window.addEventListener('resize', resize);
      // The address bar and safe insets may settle after the orientation event.
      if (window.ResizeObserver) new ResizeObserver(resize).observe(canvas);
    }
    resize();
  }
});
