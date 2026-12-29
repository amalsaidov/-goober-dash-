# Animation / item tables (data, not code)

Resolution chain for everything a racer shows: **base hero -> skin override -> held-item override**. Anything a skin or an
item does not list falls back to the base hero. No per-hero / per-skin `if` in code.

| table (Assets/Resources) | what | key | made by |
|---|---|---|---|
| `combos.txt`, `combo6.txt` | fist strings (frames, ms, hit frame, hitbox, kb, names EN/RU, root advance) | `set/fist/*` | `~/goober-diag/loop/tools/combo_import.py`, `combo6_import.py` |
| `weapon_strings.txt` | weapon strings per class and hero / weapon set | `set/class/weaponset` | `tools/weapon_strings.py` |
| `moves.txt` | dash, brake, air kick, comet clips | `set move` | `tools/moves_import.py` |
| `carry.txt` | CARRY body frames drawn with an item in the hand + fist layer, per grip class | `set` or `set#SKIN`, `long` / `short` | `tools/carry_import.py` |
| `hand_anchors.txt` | hand pixel + item angle per body frame (carry frames included) | frame name | `tools/hand_export.py`, then `carry_import.py` |
| `weapon_skins.json` | item looks: sprite, grip pivot, axis, `hold` (long / short), `scale`; `heldScale`, `longScale` for all | weapon set id | by hand |

## Grip classes
- `long` (stick, hammer: on the shoulder) and `short` (fan, throwable: low hand at the hip). Default by class; an item can say
  `"hold": "long"` / `"short"` in `weapon_skins.json`. The racer takes the hero's carry set of that grip from `carry.txt`;
  a hero without the set keeps the empty-hand frames and the fixed stopgap pose.
- Held size: `heldScale` (all items) x `longScale` (long grip, 0.75) or the item's own `"scale"`. Reach / hitboxes never change with the look.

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
