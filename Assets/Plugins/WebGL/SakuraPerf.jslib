mergeInto(LibraryManager.library, {
  // OPT4: browser-side numbers for the perf HUD: "heapMB|dpr|tex|canvasW|canvasH"
  SD_PerfJs: function () {
    var heap = 0;
    try { heap = (typeof wasmMemory !== 'undefined' && wasmMemory) ? wasmMemory.buffer.byteLength : HEAPU8.length; } catch (e) {}
    var dpr = (Module && Module.devicePixelRatio) || window.devicePixelRatio || 1;
    var c = Module && Module.canvas;
    var s = (heap / 1048576).toFixed(0) + '|' + (+dpr).toFixed(2) + '|' + (window.__tex || '?') + '|' + (c ? c.width : 0) + '|' + (c ? c.height : 0);
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n); stringToUTF8(s, p, n); return p;
  },
  // t27 (cycle 48): every browser language, comma-separated ("en-US,ru,th") — the RU default looks at all of them
  // KRIS 12-30 01:04 (blurry menu): the page lowers devicePixelRatio only inside a race and restores it in the menus
  SD_RaceJs: function (on) {
    try { if (window.__sdSetRace) window.__sdSetRace(on ? 1 : 0); } catch (e) {}
  },
  SD_LangsJs: function () {
    var s = '';
    try { s = ((navigator.languages && navigator.languages.length) ? navigator.languages.join(',') : (navigator.language || '')); } catch (e) {}
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n); stringToUTF8(s, p, n); return p;
  }
});
