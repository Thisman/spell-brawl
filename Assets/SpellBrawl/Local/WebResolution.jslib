mergeInto(LibraryManager.library, {
  SpellBrawl_GetViewport: function (width, height) {
    HEAP32[width >> 2] = Module.canvas.clientWidth;
    HEAP32[height >> 2] = Module.canvas.clientHeight;
  },

  SpellBrawl_SetResolution: function (height) {
    // Keep Unity's CSS-to-input mapping. The framebuffer follows the current
    // aspect ratio even when itch.io switches the player to fullscreen.
    var canvas = Module.canvas;
    if (canvas.spellBrawlResize)
      window.removeEventListener('resize', canvas.spellBrawlResize);
    function resize() {
      if (!canvas.clientHeight || !canvas.clientWidth) return;
      var ratio = height ? height / canvas.clientHeight : (window.devicePixelRatio || 1);
      var w = Math.round(canvas.clientWidth * ratio);
      var h = Math.round(canvas.clientHeight * ratio);
      if (canvas.width !== w) canvas.width = w;
      if (canvas.height !== h) canvas.height = h;
    }
    canvas.spellBrawlResize = resize;
    window.addEventListener('resize', resize);
    resize();
  }
});
