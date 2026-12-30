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

## 5. Item behaviour rules (owner, 2026-12-29 evening, after the first full showcase video)
1. HAMMER = big heavy thing that hits THE GROUND; the hit is a circular splash around the impact point (both sides). Its animations are built around the ground slam.
2. BALL (throwable) = a basketball. Carried logically: dribbled on the floor in idle / run; thrown like a shot or pass. A ball just stuck in the hand = reject ("нелогичен, просто некрасив").
3. FAN: the stopgap hold in the showcase is rejected too ("конченно в руках держится") — needs a drawn short-grip set with a closed fist.
4. Every hero has their OWN animations with every item ("У всех же разные анимации. Помни обязательно"). Never copy one hero's item set onto another.

## 6. Item architecture (owner, 2026-12-29 ~19:00)
1. FOUR item TYPES, common to all heroes in HOW they are used: STICK (on the shoulder, chopping strikes), HAMMER (heavy: carried low / dragged along the floor, heavy swing, ground slam with a circular splash, "бам-бам-бам"), FAN (closed fist at the hip, sweeps), BALL (basketball: dribble, throw).
2. Every hero performs each type in their OWN way (own frames per hero × type); weight of the hammer must be visible for everyone, differently.
3. An item SKIN is only a picture on a type: any hero can hold any skin of that type (Ren may carry Hana's pot). Skins must never need new hero frames — frames are drawn with a neutral prop, the game overlays the skin by anchor + angle.
4. Order of work: Ren, all four types first → owner looks at the showcase → then the other four heroes.

## 7. CORRECTION to 5.4 and 6.2 (owner, 2026-12-29 ~19:10) — the ITEM decides the moves
1. FISTS = the hero's own character/style (already so). 
2. WITH AN ITEM the move set comes from the ITEM TYPE: the same choreography, timing, reach and hit count for every hero ("зависимость уже исходит от предмета"). A big man with a flower strikes daintily — that contrast is wanted.
3. Frames are still drawn per hero body (bodies differ), but from ONE choreography spec + ONE prompt template per item type, so the five versions match move for move.
4. Monetisation direction: items and item skins are the goods; skins are free for any hero; later, special items may bring their own choreography.
5. Status: proposed by the owner as "let's think", I agreed and recommended it; treat as the working rule unless he changes it.

## 8. Item types are COMBAT ROLES, not pictures (owner, 2026-12-29 ~20:20)
1. STRAIGHT (stick, sword, club, any long thing): narrow hit straight ahead, small area.
2. WIDE (fan, or anything flat/light — "не важно, чтобы прям веер был"): wider splash, pushes targets away further.
3. CIRCLE (hammer): hits around the hero, in a circle.
4. THROW (ball): flies far — to the end, independent of the old short range ("слишком коротко сейчас летит").
Any sprite may be a skin of a role. Names in UI follow the skin; behaviour follows the role.
- 29.12 hammer RUN from design/anim/hammer_demo (carried at the hip with both hands): rejected — "конченная", the hammer must be DRAGGED along the ground, weight must be visible. Re-shoot; do not wire the hip-carry run.

## 9. The item is BOLTED to the hand — "skeleton" rule (owner, 2026-12-29 ~20:30)
Owner: in the swing the hammer "is not tied to the hand, it flies separately … you need a skeleton, for all characters".
1. Every frame in which an item is visible carries a hand bone: grip anchor (px) + item angle (+ optional second-hand anchor). The item is drawn ONLY from that bone. No estimated anchors on empty-hand frames, no easing between frames.
2. Item STRIKES must be drawn with the prop, like carry states. Old empty-hand strike frames with a glued item are not allowed in the game once a role set exists; until then a hero without a set shows the stopgap, never a floating item.
3. Automatic gate before anything is shown or wired (script, numbers, not eyes): for each frame the tracked grip point must lie inside the fist overlay (<= 3 px), angle change between consecutive frames within a state must be explainable by the motion (flag jumps > 35° at 50 ms unless marked as a swing frame), the item must not be detached from both fists in two-hand states. Frames failing the gate are re-picked or re-shot.
4. In game: debug overlay ?hands=1 draws the anchor dot + item axis; the showcase is recorded once with it for every new set.

## 10. Clean silhouette edge (owner, 2026-12-29 ~20:50: "вокруг какая-то белая непонятная …, контур некрасивый, поломался")
1. No light / white fringe around a sprite: after keying, the outer 1–2 px ring must be the dark outline colour (variant C), uniform thickness, no semi-transparent light pixels, no speckle.
2. Gate: check every frame on a DARK and on a LIGHT background; count boundary pixels lighter than the outline threshold — more than a handful = re-process, do not show.
3. Applies to old in-game frames too (Ren's base run has a light blurry edge) — clean them when touched.

## 11. Method decision (owner, 2026-12-29 23:08: «Используй старые методы»)
After a side-by-side Blender trial (design/anim/blender_trial/, compare.mp4) the owner chose to STAY with the existing method: AI-video frames + the gates in this file (hand anchor ≤3 px, edge_clean --check, strict look before showing). Do not switch heroes to 3D-rendered sprites and do not re-propose it unless he raises it. The trial folder is kept for reference only.

## 12. Every string = different swings (owner, 2026-12-30 00:24: «Три удара тоже серия. Разные размахи! А у тебя одна анимация на все три»)
A string of N hits needs N visibly different animations (direction / arc / body), for items as well as fists. Never repeat one clip N times and call it a string. Hammer: 1 overhead slam, 2 side roundhouse into the ground, 3 leap slam (finisher). Stick, fan and ball strings must be checked against this too.

## 13. One hero = one look in every frame (owner, 2026-12-30 01:19: «с веером он пересвеченный… причёску стёр… они разные… где-то контур фиолетовый, где-то нету… проверяйте детали»)
1. Each hero has ONE reference (his base idle). Every frame of every set (base, strikes, carry, items) must match it in: palette / brightness (no "overexposed" set), hair shape and volume, outline colour and thickness, proportions.
2. Never finish (clean / outline / recolour) a hero in parts. Any finish change is applied to ALL of his frames in the game in one pass.
3. Gate before showing or wiring: colour + luminance distance to the reference per body region, hair silhouette check, outline colour check — plus a contact sheet "the whole hero on one picture" looked at by eye. A frame whose hair or face is wrong is re-shot, not patched.

## 14. Target look: modern high-quality 2D (owner, 2026-12-30 01:20: «2D с высоким качеством… не Террария и не Майнкрафт… более современная динамичная графика… чтобы глаза не уставали»)
Not a chunky pixel-art look. Smooth anti-aliased sprite edges (no hard stair-step alpha, no light rim), crisp native-resolution UI text, nothing shimmering in motion, calm glow/contrast. This supersedes the "hard edge" wording of section 10 (the no-light-fringe part of section 10 still holds).

## 15. REN FIRST (owner, 2026-12-30 02:14: «Ты мне одного главное сделай, вот этого основного мальчика… остальных пока можешь не трогать… чтобы мы хотя бы одного персонажа имели адекватно в плане графики, дизайна, экшен»)
All art money and art time go to Ren until he is complete: one drawing in every state, clean edge, non-repeating fist string, every item with its own carry / run / air frames and different swings, dash / air hit / hurt / win / lose, one showcase video. No new shoots for Hana, Goro, Yuki, Kenji until the owner says so (already-made free clean-ups may be imported).

## 16. No baked outline / glow in source art (owner, 2026-12-30 02:18: «чтобы генерация была без отсвечений и лишних контуров… контуровка для ассетов в сыром виде не подходит, мы ещё можем сами задать»)
Source frames of heroes, items, map objects and menu art carry NO coloured rim, halo or glow — only the drawing with a clean edge. Any outline / highlight is added by the game at runtime (one switch, one colour for everything), never by a build script into the PNG.

## 17. HERO PASSPORT — sizes and scales (owner, 2026-12-30 02:43: «записывай в Атласе и в правилах размеры героев, масштабы, что к чему… базовые метаданные… чтобы не было больше глупых ошибок»)
Check every new frame set against this table BEFORE showing or wiring. Numbers are measured; source in brackets.
- World scale: all hero frames are drawn at ONE density — 220 px of frame = 1.9 world units (CharacterRunner worldHeight). No per-hero or per-state scale. [Atlas herosize, code]
- Ren standing body: 246–249 px tall in the frame = 2.13–2.16 u in the world; run 1.81–1.84 u (lower by pose, not by scale). [consistency audit; Atlas herosize]
- Head (inscribed circle, top 30 %): idle 54–55 px. Any state must stay within ±3 % (old run was ×1.10–1.13 = "different character"). [look_gate]
- On a phone the hero is MINIFIED: 246 px of art is drawn ≈115 px tall at DPR 2 (0.47 screen px per texel), ≈0.70 at true 3×. Head ≈17 px on screen → fine face detail does not read; judge every design at 115 px, not zoomed. [gfx/MEASUREMENTS.md]
- Mixed density on screen today: heroes 0.47 px/texel, tiles 0.85, props 3.39 — keep new art at hero density. [gfx]
- Canvases / pivots (Ren): run 270×240 (was 270×220), pivot bottom-centre; moves (dash / air / comet) 380×247, pivot 20 px above the bottom edge; hammer set 282×337 (Goro 268×356). Canvas change = re-import the whole set + note in IMPORT.md.
- Edge: contour #09020b + 1 px anti-aliased ring; no coloured rim, glow or key spill (rules 10, 16).
- Palette reference = the hero's base idle; region drift after normalisation ≤ ~3 L (hoodie 1.0, jeans 1.5 achieved).
- Screen vs map: the camera shows about 25 × 14 u; big maps are about 200 × 65 u. [maps_audit]
- Shooting recipe that keeps the look: start frame = idle on flat green (0,210,40), 1344×768, no end image for loops, cut the cycle from the middle. [reshoot_ren_base/IMPORT.md]
When a number changes (new style, new canvas), update this section and the Atlas card in the same step.
