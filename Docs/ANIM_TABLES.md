# Animation / item tables (data, not code)

Resolution chain for everything a racer shows: **base hero -> skin override -> held-item override**. Anything a skin or an
item does not list falls back to the base hero. No per-hero / per-skin `if` in code.

| table (Assets/Resources) | what | key | made by |
|---|---|---|---|
| `combos.txt`, `combo6.txt` | fist strings (frames, ms, hit frame, hitbox, kb, names EN/RU, root advance) | `set/fist/*` | `~/goober-diag/loop/tools/combo_import.py`, `combo6_import.py` |
| `weapon_strings.txt` | weapon strings per class and hero / weapon set | `set/class/weaponset` | `tools/weapon_strings.py` |
| `moves.txt` | dash, brake, air kick, comet clips | `set move` | `tools/moves_import.py` |
| `carry.txt` | CARRY body frames drawn with an item in the hand + fist layer, per item type | `set` or `set#SKIN`, `long` / `short` / `hammer` / `ball` | `tools/carry_import.py` |
| `hand_anchors.txt` | hand pixel + item angle per body frame (carry frames included) | frame name | `tools/hand_export.py`, then `carry_import.py` |
| `weapon_skins.json` | item looks: sprite, grip pivot, axis, `hold` (long / short / hammer / ball), `scale`; `heldScale`, `longScale` for all | weapon set id | by hand |

## Item types (grip classes) - KRIS 12-29 18:5x-b / 19:1x
Four item TYPES, common to every hero in HOW they are used. The type picks the hero's carry frame set (`carry.txt`, 3rd column)
and the move set; an item SKIN is only a picture on a type (any hero can hold any skin of the type: `&item=<weapon set id>`).

| type (`hold`) | class | carried | strikes |
|---|---|---|---|
| `long` | stick | on the shoulder | chopping string (4 steps) |
| `hammer` | hammer | heavy: head dragged on the floor behind, dust while it drags. Ren + Goro: DRAWN frames (idle, drag run, slam); the other three: code drag on the empty-hand frames | every strike = GROUND SLAM with a circular splash; string of 3 slams, the last bigger; in the air = drop + slam |
| `short` | fan | low hand at the hip | sweeps (4 steps) |
| `ball` | throwable | Ren: DRAWN frames - dribbled in idle / run, tucked at the hip in jump / fall; the other four: in the hand (stopgap) | throws (BALL table: one timing for all heroes); Ren: drawn overhand throw |

- Default type by class; an item can say `"hold": "long" | "short" | "hammer" | "ball"` in `weapon_skins.json`.
- The racer takes the hero's carry set of that type from `carry.txt`. No `hammer` rows -> the empty-hand frames + the code drag
  (head on the floor behind, never steeper than 225 deg; the on-the-shoulder `long` frames cannot reach the floor), no `ball` rows ->
  the `short` set; a hero without any set keeps the empty-hand frames and the fixed stopgap pose.
- THE ITEM DECIDES THE MOVES (rule 7 of ANIM_RULES.md): weapon string rows carry the same timing, reach, knock and hit count for
  every hero; only the body clip differs. Done for the hammer (`HAMMER` table at the top of `tools/weapon_strings.py`: wind-up,
  hit, recovery, ring radius, knock, pop per slam; `hx` = how far in front of the feet the head lands, `hw` = ring radius).
  Stick / fan / throwable rows still have per-hero flavour - they move to type tables when their type frame sets are drawn.
- Hammer numbers: 4 charges, one per slam that hits; rings 2.2 / 2.2 / 3.0 u around the impact point 0.9 u in front; victims
  standing in the ring are popped up and away from the impact point, a jump clears the wave; the floor mark during the wind-up
  shows where and how wide. Bots slam racers in reach and hop over a telegraphed slam (pro 75 % / normal 45 % / noob 20 %).
  `?hamdrag=0` = the old on-the-shoulder carry.
- Held size: `heldScale` (all items) x `longScale` (long + hammer, 0.75) or the item's own `"scale"`. Reach / hitboxes never change with the look.

## Add an item (no hero frames, no code)
One entry in `weapon_skins.json` under a weapon set: `sprite`, `grip` (pivot of the handle, 0..1), `axis` (deg the art points), optional `hold`, `scale`.
Its strikes = the class strings of `weapon_strings.txt` (or its own rows keyed by the weapon set id).

## Add a skin that changes strikes / frames
1. Draw the frames, name them with their own prefix (e.g. `hoodie_gold_c6_1_NN`, `hoodie_gold_carry_idle_NN`).
2. Strikes: add rows to the string table with the skin's key (`combo6_import.py` SRC/TUNE; weapon strings: key `set/class/<weapon set of the skin>`, the skin's weapon set = `Skins.WEAPON_SET`).
3. Carry frames: add `("hoodie#GOLD", "long", <folder>, "hoodie_gold_carry")` to SRC in `carry_import.py` and re-run - only the states present override, the rest come from `hoodie`.
4. Held item look: a weapon set in `weapon_skins.json`, referenced from `Skins.WEAPON_SET[skin]`.
5. Nothing else: missing pieces fall back to the base hero. Check with the ring: `?trial=G&wpnme=0` (0 stick, 1 fan, 2 hammer, 3 throwable), `?carry=0` = carry sets off, `?clubk=0.9` = try another long-item scale.

Not on the chain yet (still per hero only): `moves.txt` clips and the base idle / run / jump / fall / land sets have no `set#SKIN` rows - skins recolour them (Skins.Recolor).

- Edge cleaning (ANIM_RULES section 10): `tools/edge_clean.py` (copy of `~/goober-diag/design/anim/tools/edge_clean.py`, `--check` = gate). Carry frames are imported from the cleaned copy: `carry_import.py` SRC 5th field = pixel folder (`design/anim/edge_clean_out/D_carry_hoodie`), meta.json from the source folder.

## Drawn hammer frames (ORCH 12-29 21:2x) - Ren `hoodie`, Goro `mechanic`
- Source `~/goober-diag/design/anim/hammer_demo/` (meta.json, IMPORT_HAMMER.md), pixels from `edge_clean_out/C_hammer_demo`. Import: `carry_import.py`
  (SRC rows with grip `hammer`, prefix `<set>_carryham`) then `weapon_strings.py` (`HAMMER_DRAWN`). Frames `<set>_carryham_<idle|run|slam>_NN`,
  fists `<set>_carryhamfist_...`.
- `carry.txt`: `C <set> hammer idle|run` (carry clips). The slam is an attack clip: `weapon_strings.txt` rows `<set>/hammer/*` use clip
  `<set>_carryham_slam_`; its 8 frames are spread over the HAMMER table's wind-up / hit / recovery (same timing as every hero), ext `hold=3` =
  the wound-up frame shown while an air drop falls. Fists of attack frames come from the `O` rows (`CarrySet.Fist`).
- A frame named `*_carryham_*` is EXACT (`WeaponHeld`): grip on the frame's anchor, the frame's angle and `behind` flag, no easing, no code drag,
  no angle path - also inside the slam. `hand_anchors.txt` 9th column = 1: ground_contact (all idle / run frames, slam 5-7) - the angle is solved
  again for the item skin in the hand so the head rests on the floor: `Resources/weapon_hulls.txt` (convex hull per hammer sprite, written by
  `carry_import.py` - re-run it after adding a hammer skin), root nearest to the frame's angle within 40 deg.
- **A clip per step (rule 12, KRIS 12-30 00:24).** The hammer string is 3 DIFFERENT swings: step 1 overhead slam, step 2 side
  roundhouse into the ground, step 3 leap slam (finisher, widest ring). `weapon_strings.py`: `HAMMER` = timing / ring / knock per step,
  `HAMMER_STATES = slam, slam2, slam3` = the state of `hammer_demo/meta.json` each step of a DRAWN hero plays (own frames, own
  `impact_frame`, own `hold`); a state with no frames yet falls back to `slam` and the script prints it. Adding the art = put the
  state into meta.json + frames/ + hand_overlay/, run `carry_import.py` then `weapon_strings.py` - no code change (frames
  `<set>_carryham_<state>_NN` are placed exactly by WeaponHeld like the slam). Heroes without drawn frames: `HAMMER_CLIP` = three
  different body clips + item paths (`hslam` over the head, `hside` low behind the hip, `hleap` far back over the shoulder).
  The script ends with a RULE 12 audit: every string that plays one clip more than once.
- No jump / fall / land hammer frames yet: in the air the empty-hand frames + the code stopgap (hammer hangs behind, not in the fists).
- Review aid `?hamlog=1`: `[Ham] exact= solved= miss= err=` every 2 s (miss must stay 0).

## Drawn ball frames (ORCH 12-29 21:2x) - Ren `hoodie`
- Source `~/goober-diag/design/anim/ball_hoodie/` (meta.json, IMPORT.md, NOTES.md), pixels from `edge_clean_out/A_ball_hoodie`. Import: `carry_import.py`
  (SRC row with grip `ball`, prefix `hoodie_carryball`) then `weapon_strings.py` (`BALL`, `BALL_DRAWN`). Frames `hoodie_carryball_<idle|run|jump|fall|throw>_NN`
  (canvas 276 x 340), palm / arm layer `hoodie_carryballfist_...` only on frames where the hand is on the ball.
- The ball is NOT bolted to the hand: the anchor row of a `*_carryball_*` frame is the CENTRE of the ball in that frame (dribble flight included).
  `hand_anchors.txt` columns for these rows: thrown pair = `0 <behind>` (jump: ball under the body), hide = 1 on throw frames after the release,
  9th = in_hand (0 = free flight: the ball turns), 10th = ball scale (tucked jump / fall 1.2 / 1.23). `WeaponHeld` treats them as exact (no low-pass).
- `carry.txt`: `C hoodie ball idle|run|jump|fall` (no land clip: a landing goes straight to idle / run).
- Throw = attack clip `hoodie_carryball_throw_` (8 frames, release on frame 6) in `weapon_strings.txt` rows `hoodie/thrown/*`; ext `rx` / `ry` = ball centre
  on the release frame (u from the feet): the projectile is SHOWN leaving from there and settles on its flight line in 0.16 s (`WeaponProjectile.vis`,
  picture only - the flight / hit test are the type's and did not change).
- BALL type table (`BALL` in `tools/weapon_strings.py`, rule 7): wind-up / release / recovery per throw - toss 0.10 / 0.06 / 0.13, lob 0.14 / 0.08 / 0.15,
  skimmer 0.12 / 0.07 / 0.13, fastball 0.18 / 0.10 / 0.16 s - the same for all five heroes (their old rows differed per hero); `nog=1` (no guard frame skipped).
- Any skin of the type sits on the same anchors (centre pivot); a non-round skin (Hana's pot) is dribbled like a ball - known, not solved.
- Review aid `?hamlog=1`: `[Ham] ... ball=N` counts frames placed on drawn ball frames.

## Hammer air set + swing (ORCH 12-30 01:1x, task 140)
- `carry.txt` rows `C <set> hammer jump | fall | land | swing` (Ren `hoodie`, Goro `mechanic`; carry_import.py HAMMER_IMPORT). jump / fall / land are ordinary carry clips; frames `*_carryham_*` are placed exactly from their anchors (WeaponHeld), `land_03` is a ground_contact frame.
- land: with the hammer set EVERY landing out of an air pose plays it (the fall pose holds the hammer over the head). Running off cuts it after frames 0-1 (hammer still up / behind -> drag run); frames 2-3 bring it down in front and play only on a standing landing.
- swing (3 frames, 150 ms): `CarrySet.swing`. Played forward when the hero sets off with the hammer in FRONT (idle, land 2+), reversed when he stops out of the drag run. `?hamswing=0` = off. `?hamlog=1` prints air / land / swing counters.
- Not covered (no art): take-off from idle (front -> over the shoulder in one frame), dash / wall slide with the hammer, Hana / Yuki / Kenji.
