mergeInto(LibraryManager.library, {
  SpellBrawl_StartMetrica: function (versionPtr) {
    try {
      // itch.io assigns a different content path after every upload.
      // Do not count local builds, other hosts or embeds by other creators.
      var page = 'https://melongeno.itch.io/spell-brawl';
      var content = ['https://html-classic.itch.zone', 'https://html.itch.zone',
                     'https://html-classic.itch.ovh', 'https://html.itch.ovh'];
      if (content.indexOf(location.origin) < 0 || !/^\/html\/[0-9]+\//.test(location.pathname)) return 0;
      var parents = location.ancestorOrigins;
      if (parents && parents.length && parents[0] !== 'https://melongeno.itch.io') return 0;
      if (Module.spellBrawlMetrica) return 1;

      var counter = 115218575;
      var version = UTF8ToString(versionPtr);
      var tag = document.createElement('script');
      tag.async = true;
      tag.referrerPolicy = 'no-referrer';
      tag.src = 'https://mc.yandex.ru/metrika/tag.js?id=' + counter;
      var ym = window.ym = window.ym || function () {
        var queue = ym.a = ym.a || [];
        if (queue.length < 128) queue.push(arguments);
      };
      ym.l = Date.now();
      // An invitation can contain a room code. Only report the public game
      // page, never the current frame URL, the query string or a referrer.
      ym(counter, 'init', {
        defer: true, url: page, referrer: '', sendTitle: false,
        webvisor: false, clickmap: false, trackForms: false, trackLinks: false,
        trackHash: false, accurateTrackBounce: false, disableCookies: true
      });
      ym(counter, 'hit', page, {
        title: 'Spell Brawl', referer: '', params: { 'Игра': { 'Версия': version } }
      });

      // Rapid consecutive picks otherwise collapse into a single goal.
      var nextPick = 0;
      function send(goal, data) {
        if (goal === 'sb_pick') {
          var now = Date.now();
          var delay = Math.max(0, nextPick - now);
          nextPick = now + delay + 1100;
          if (delay) {
            setTimeout(function () { emit(goal, data); }, delay);
            return;
          }
        }
        emit(goal, data);
      }
      function emit(goal, data) {
        if (!Module.spellBrawlMetrica) return;
        try {
          if (goal) window.ym(counter, 'reachGoal', goal, data);
          else window.ym(counter, 'params', data);
        } catch (_) { /* A blocked counter must not interrupt a match. */ }
      }
      tag.onerror = function () { Module.spellBrawlMetrica = null; };
      Module.spellBrawlMetrica = send;
      document.head.appendChild(tag);
      return 1;
    } catch (_) {
      Module.spellBrawlMetrica = null;
      return 0;
    }
  },

  SpellBrawl_MetricaEvent: function (goalPtr, jsonPtr) {
    if (!Module.spellBrawlMetrica) return;
    var json = UTF8ToString(jsonPtr);
    Module.spellBrawlMetrica(UTF8ToString(goalPtr), json ? JSON.parse(json) : undefined);
  }
});
