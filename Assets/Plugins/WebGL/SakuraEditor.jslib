mergeInto(LibraryManager.library, {
  // Task 58: CSS pixel ratio of the Unity canvas, so the map editor can lay out its UI in points (44-pt targets).
  SE_Dpr: function () {
    try { return (Module.devicePixelRatio || window.devicePixelRatio || 1); } catch (e) { return 1; }
  }
});
