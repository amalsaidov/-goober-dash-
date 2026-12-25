mergeInto(LibraryManager.library, {
  // KRIS 21:36 map rating: the deploy VER of the page (index.html `var VER="…"`), sent with every rating.
  SR_Ver: function () {
    var s = '';
    try {
      if (typeof window.VER !== 'undefined') s = String(window.VER);
      if (!s) { var m = document.documentElement.innerHTML.match(/var VER="([^"]*)"/); if (m) s = m[1]; }
    } catch (e) {}
    var n = lengthBytesUTF8(s) + 1, b = _malloc(n);
    stringToUTF8(s, b, n);
    return b;
  }
});
