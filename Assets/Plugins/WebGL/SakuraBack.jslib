mergeInto(LibraryManager.library, {
  // U62: the phone's / browser's Back closes the top panel instead of leaving the game.
  // One extra history entry is pushed while something can be closed; popping it calls MenuBack.OnBrowserBack.
  SB_Arm: function () {
    try {
      if (!window.__sbHooked) {
        window.__sbHooked = true;
        window.addEventListener('popstate', function () {
          if (!window.__sbArmed) return;
          window.__sbArmed = false;
          try { if (window.__unity && window.__unity.SendMessage) window.__unity.SendMessage('MenuBack', 'OnBrowserBack', ''); else SendMessage('MenuBack', 'OnBrowserBack', ''); } catch (e) {}
        });
      }
      if (window.__sbArmed) return;
      window.__sbArmed = true;
      history.pushState({ sd: 1 }, '', location.href);
    } catch (e) {}
  },
  // U60: touch-capable device (iPad in desktop mode reports a Mac UA, so isMobilePlatform alone misses it)
  SB_TouchPoints: function () {
    try { return (navigator.maxTouchPoints || 0) + (('ontouchstart' in window) ? 1 : 0); } catch (e) { return 0; }
  }
});
