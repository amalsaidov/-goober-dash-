mergeInto(LibraryManager.library, {
  // KRIS 00:31 friends rooms: UTC offset in minutes (east = positive) for the nearest Relay region
  NR_TzMinutes: function () { try { return -new Date().getTimezoneOffset(); } catch (e) { return 420; } },
  // copy the room link: Clipboard API (needs the tap's user activation), else a hidden textarea + execCommand
  NR_Copy: function (ptr) {
    var s = UTF8ToString(ptr);
    var legacy = function () {
      try {
        var t = document.createElement('textarea'); t.value = s; t.setAttribute('readonly', '');
        t.style.position = 'fixed'; t.style.opacity = '0'; document.body.appendChild(t); t.select();
        var ok = document.execCommand('copy'); document.body.removeChild(t); return ok;
      } catch (e) { return false; }
    };
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) { navigator.clipboard.writeText(s).catch(legacy); return 1; }
    } catch (e) {}
    return legacy() ? 1 : 0;
  }
});
