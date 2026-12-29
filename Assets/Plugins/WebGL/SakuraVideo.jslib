// KRIS 12-30 01:49 (1) «меню перестало быть анимационным»: the lobby loop (LobbyVideo.cs, a muted <video> made by Unity's
// VideoPlayer) can be left paused by the browser — autoplay refused until a real gesture (iOS Low Power Mode, in-app
// browsers, data saver) or paused when the tab / app goes to the background — and Unity's own retry runs from its frame
// loop, which is NOT a user gesture. This hook keeps a list of the <video> elements Unity creates, marks them
// muted + playsinline, and calls play() on the paused ones straight from real DOM gestures and when the page is shown again.
mergeInto(LibraryManager.library, {
  SD_VideoHookJs: function () {
    if (window.__sdVid) return;
    var st = window.__sdVid = { list: [], want: 1, kicks: 0 };
    var ce = document.createElement;
    document.createElement = function (tag) {
      var el = ce.apply(document, arguments);
      try {
        if (typeof tag === 'string' && tag.toLowerCase() === 'video') {
          el.muted = true; el.defaultMuted = true; el.playsInline = true;
          el.setAttribute('muted', ''); el.setAttribute('playsinline', ''); el.setAttribute('webkit-playsinline', '');
          st.list.push(el);
        }
      } catch (e) {}
      return el;
    };
    st.kick = function () {
      if (!st.want) return;
      for (var i = 0; i < st.list.length; i++) {
        var v = st.list[i];
        try {
          if (v.paused && v.src) { st.kicks++; var p = v.play(); if (p && p.catch) p.catch(function () {}); }
        } catch (e) {}
      }
    };
    ['touchend', 'pointerup', 'click', 'keydown'].forEach(function (n) { document.addEventListener(n, st.kick, true); });
    document.addEventListener('visibilitychange', function () { if (document.visibilityState === 'visible') setTimeout(st.kick, 250); });
    window.addEventListener('pageshow', function () { setTimeout(st.kick, 250); });
    window.addEventListener('focus', function () { setTimeout(st.kick, 250); });
    // ?vidtest=1: the page pauses the loop every 12 s, like a browser would (the game has to bring it back by itself)
    if (location.search.indexOf('vidtest=1') >= 0) setInterval(function () { for (var i = 0; i < st.list.length; i++) { try { st.list[i].pause(); } catch (e) {} } console.log('[vidtest] paused by the page'); }, 12000);
  },
  // 1 = the lobby wants its loop running (0 while Unity itself paused it: hidden lobby, covered by a panel, reduce motion)
  SD_VideoWantJs: function (on) {
    var st = window.__sdVid; if (!st) return;
    st.want = on ? 1 : 0;
  },
  // play() right now (outside a gesture: works whenever plain muted autoplay is allowed)
  SD_VideoKickJs: function () {
    var st = window.__sdVid; if (st && st.kick) st.kick();
  },
  // bit 0 = a tracked video exists, bit 1 = one of them is paused, bit 2 = one of them is playing
  SD_VideoStateJs: function () {
    var st = window.__sdVid, r = 0; if (!st) return 0;
    for (var i = 0; i < st.list.length; i++) { var v = st.list[i]; if (!v.src) continue; r |= 1; if (v.paused) r |= 2; else r |= 4; }
    return r;
  }
});
