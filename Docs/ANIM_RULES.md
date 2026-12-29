# SAKURA DASH — animation acceptance rules (owner's words, binding)

Source: Kris, Telegram, 2026-12-29. Read this BEFORE generating, accepting or wiring any hero animation.
A clip that breaks a rule is rejected and re-shot; it is never shown to the owner as "ready" and never wired.

## 1. Held items
1. The body is drawn WITH the item. Never glue an item onto empty-hand frames (rejected 29.12: "палка живёт сама по себе", "омерзительно").
2. Each grip class has its own full body set: idle, run, jump, fall, land (+ strikes). Classes: none / long (stick, hammer) / short (fan, throwable).
3. The hand holding an item is a CLOSED FIST wrapped around the handle, in every frame. Open palm, pinch or "tray" hand = reject (29.12: "кулак не сжатый").
4. The item is held the way a person would really carry it while moving: natural, confident, one clear pose per state. Arm stretched out stiffly, item carried like a sign/tray, item dangling behind = reject.
5. The item keeps a steady angle inside a state; no spinning, no frame-to-frame jitter. It never covers the face.
6. Running with an item is still a proper athletic run: same energy, lean and stride as the hero's empty-hand run. A hunched, shuffling or limp run = reject (29.12: "бежит как конченый").

## 2. Strikes
1. A string is SIX hits, each a different, readable martial-arts technique; beautiful like a fighting game.
2. Each hero has ONE character/style of their own (not a mix of many styles in one hero). Super skins may get a fancier set.
3. Never mirror or flip a frame. Original characters only — no copies of existing franchises.

## 3. Process
1. Before showing anything: look at it zoomed in, in motion, and compare with the hero's empty-hand set. If you would have to list a weakness as "weak" — re-shoot first, show after.
2. Every animation change is re-recorded with the HERO SHOWCASE scenario and published to the Atlas («Показ героев»).
3. Everything is table-driven: base hero → skin overrides → held-item overrides. No per-hero `if` in code.
4. Verbatim owner messages go to ~/goober-diag/loop/LOG.md; this file is updated whenever he rejects something, with the date and his words.

## 4. Rejected so far (do not repeat)
- 29.12 glued-on stick/fan on empty-hand frames.
- 29.12 Ren short-grip (fan) RUN from design/anim/carry2_hoodie: awkward hold, open hand, ugly run. Do not wire carry2 run/jump/fall; re-shoot.
- 29.12 5/8/10-hit previews cut from old frames: hits not beautiful enough.
