mergeInto(LibraryManager.library, {
  // U34: save the podium frame as a PNG. Phones with the Web Share API (files) get the share sheet
  // (→ "Save image" / send to a friend); everything else downloads the file.
  SB_SavePng: function (ptr, len, namePtr) {
    try {
      var name = UTF8ToString(namePtr);
      var bytes = new Uint8Array(HEAPU8.buffer, ptr, len).slice();
      var blob = new Blob([bytes], { type: 'image/png' });
      var download = function () {
        var url = URL.createObjectURL(blob);
        var a = document.createElement('a');
        a.href = url; a.download = name; a.style.display = 'none';
        document.body.appendChild(a); a.click();
        setTimeout(function () { try { document.body.removeChild(a); URL.revokeObjectURL(url); } catch (e) {} }, 1500);
      };
      var mobile = /Android|iPhone|iPad|iPod/i.test(navigator.userAgent) || (navigator.maxTouchPoints || 0) > 1;
      if (mobile && typeof File !== 'undefined' && navigator.canShare) {
        var file = new File([blob], name, { type: 'image/png' });
        if (navigator.canShare({ files: [file] })) {
          navigator.share({ files: [file], title: 'SAKURA DASH' }).catch(function (e) {
            if (!e || e.name !== 'AbortError') download();
          });
          return 1;
        }
      }
      download();
      return 1;
    } catch (e) { return 0; }
  }
});
