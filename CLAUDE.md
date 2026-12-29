# SAKURA DASH — project context for AI agents

> Read this first. It is the shared brain for anyone (human or AI) working on this game.
> Keep it up to date: when you change a rule, a path, or a design decision, edit this file in the same change.

> **Animation work:** read `Docs/ANIM_RULES.md` before any animation work (hero frames, carry sets, held items, strings). Source of truth: `~/goober-diag/design/anim/ANIM_RULES.md` — keep the repo copy in sync. Tables: `Docs/ANIM_TABLES.md`. Standing test: HERO SHOWCASE `?trial=T&showcase=all&hero=N` (`Assets/Scripts/Showcase.cs`, recorder `~/goober-diag/loop/tools/showcase_rec.js`) — re-record after every animation change.

> **Music / third-party assets:** the free asset library lives outside the repo in `~/goober-diag/assets_lib/` (README.md, LICENSES.csv, CREDITS.md). Music ships as `Assets/StreamingAssets/music/NN_*.mp3` (loaded on demand by `Assets/Scripts/MusicBox.cs`; `?music=NN` auditions a track in a race, `?musiclog=1` logs). Whatever ships must be listed in `Docs/ASSET_LICENSES.md` and in `Assets/Resources/credits.txt` (Settings > Other > Credits).

> **Map categories:** which map is listed under which size lives in `Assets/Resources/map_catalog.txt` (id, category race / mini / final / training, sizes, default, launch / archive, seconds, why) read by `Assets/Scripts/MapCatalog.cs`. ALL MAPS screen (`TestMenu.cs`, tabs RACE 32 / 16 / 8 / 4 · MINI-GAMES + FINALS · TRAINING, `?screen=test&mtab=0..5`), the lobby MODE widget (`LobbyC3e.cs` LobbyCat, `?lcat=0..6`) and CHOOSE MODE all read it. A size tile = ONE race with that many racers (`RaceManager.FieldOverride`; link `?trial=X&field=16`). Assign sizes from geometry + an idle bot run, never copy a map into every tab.

> **Show rotation (KRIS 12-30 01:44):** `DefaultLevels.BeginSet` builds one show = round 1 (M / C / R in turn, rookies A) → round 2 → round 3 → FINAL. Rules: no map twice, no "twins" in one show (`DefaultLevels.TWINS`, from `~/goober-diag/maps_audit/REPORT_RU.md`), round 2 never a round-1 map, the final = one of six arena finals in turn (`RaceManager.SHOW_FINALS`, not the race map A). Today: M > B > A, C > O > E, R > B > E, rookie A > M > B. A new race map must be added to the candidate lists there, with its twins.

> **From GO the player can hit and pick up (KRIS 12-30 01:49):** `RacerAttack.Allowed` has no start grace; only bots wait 3 s (`BotAllowed`). Head stomp (`RacerBody.Stomp`): the lower racer is never slowed / stunned (`?stomp=old`, `?stomp=walk`). Lasers (`LaserBeam.cs`): ONE beam, no preview lines (`?laserguide=1` = old). Lobby loop: `LobbyVideo.cs` + `Plugins/WebGL/SakuraVideo.jslib` (watchdog, restart from gestures; `?vidtest=1&vidlog=1`).

> **Online rooms (friends):** `Assets/Scripts/NetRoom.cs` (Unity Relay over WSS, own protocol, `PROTO` version byte — bump it whenever a message layout changes), `NetRace.cs` (slot plan, state, ATK / HIT), `NetPuppet.cs` (remote racers). Rule: every racer has ONE owner screen (a human = his own, a bot = the host); the owner runs the real attack and decides hits, other screens REPLAY the move (`RacerAttack.NetBegin`, `Ghost`), a hit on a remote racer is SENT to its owner (`NetRace.SendHit` → `RacerAttack.NetApply`). Hit tests use `RacerBody.HB` (puppets have physics off). Maps of a room: `NetRoom.MAPS` (G ring / T polygon = players only, no bots). Repeatable two-browser check: `node ~/goober-diag/loop/tools/room_test.js BASE OUT [fist|stick|fan|hammer|ball] [MAP]` — run it after any change to attacks, items or the net code. Aids: `?nethost=1&netstart=2&nmp=G&netend=40&netrematch=1`, `?netlog=1`, `?netatk=0`.

## ⚠️ KNOWN BUGS / BACKLOG (from 2026-12-17 multi-agent audit; NOT yet fixed — verify before re-reporting)
These are real, found by audit agents, deferred because they're risky to fix unverified (headless tests use mouse, not touch; gameplay-feel changes need on-device checks). Priority order:
1. **Map editor unusable on touch** — `LevelEditorController` canvas place/select/move/resize/pan is gated on `Mouse.current` (~:439,:374,:384); Touchscreen only does pinch (:403). The #1 feature can't be used on a phone. Add a Touchscreen primary-touch path mirroring the mouse branch.
2. **Editor Test / Community "Play" has no touch controls** — `StartTest`/`SpawnTestPlayer` (LevelEditorController ~:651,:688) don't spawn `TouchControlsOverlay` (it's only built in SampleScene by SceneSetup), so the test goober can't move on phone. Instantiate TouchControlsOverlay in Test mode.
3. **Respawn ignores checkpoints** — `KillZone`→`RacePlayer.Respawn()` uses `RacePlayer.spawnPoint` (always START); `Checkpoint` only updates `PlayerController.spawnPoint`. Falls throw you to the start line. Unify on one checkpoint-aware spawn; reset `Checkpoint.used` in `ResetForRound`.
4. **Moving platforms don't carry riders** — `MovingPlatform` moves a plain BoxCollider2D (no Rigidbody2D); riders slide off / can be tunneled. Make it kinematic Rigidbody2D (MovePosition in FixedUpdate) and carry the rider.
5. **Round timeout eliminates the leader too** — `RaceManager.EndRound` cuts ALL non-finishers on timeout; rank by progress and keep the furthest instead.
6. **BouncePad normal test likely inverted** (`BouncePad.cs:24` uses `normal.y < -0.5` vs Enemy's `> 0.5`) — verify on device before flipping.
7. Editor Load modal caps at 7 maps (no scroll); destructive delete/new/load/import have no confirm or unsaved-changes guard; Save silently clobbers same-name maps. (LevelEditorController / LevelIO)
8. Perf: build ships uncompressed (~61 MB, WebGLBuild.cs:33 `compressionFormat=Disabled`) → slow mobile first-load; per-frame OverlapCircle+Raycasts for 8 racers in Update (move to FixedUpdate). `webGLMemorySize:32` is low.
9. `TouchControlsOverlay` canvas uses `matchWidthOrHeight=0.5` while GameCanvas uses 1.0 → D-pad scale drifts; pause button (96×60, top-right) sits in the notch zone.
- ✅ Already FIXED in the 2026-12-17 sprint (iterations 1-3): text-truncation culling titles; onboarding overlay blocking menu after editor/maps; toast z-order (RECORDS); GameSettings index clamp (black-screen); SpeedPad white box on bots; Community Maps list overlap; LevelIO null blocks; bot double-jump edge; CharSelect menu-bleed.

## What this is
**SAKURA DASH** — a 2D multiplayer **race platformer** (Winterpixel / "Stumble-Guys-meets-platformer" style).
Players dash/jump through a side-scrolling course; last-one-standing / first-to-finish energy, with bots.
- **#1 feature (the whole reason this exists):** a built-in, in-game **MAP EDITOR** + community maps. Protect and grow it.
- Name history: was **"Goober Dash"** (temporary placeholder). Renamed to **SAKURA DASH** on 2026-12-16 (Kris chose it).
  Internal identifiers were intentionally left as-is (not user-visible): LAN token `GOOBERDASH_V7`, save folder
  `persistentDataPath/GooberLevels`, some code comments. Only change those if you also migrate saves/handshake.

## Who you work with (Kris / "cmalde")
- Owner is **Kris**, reachable only via **Telegram** (@cmalde_bot). He is usually NOT at the Mac — he reviews builds
  on his **phone** (Pixel + iPhone). So: ship a **playable WebGL URL**, and send **screenshots**, not local Play.
- He iterates fast, wants the **real game** improved (not endless mockups), and gets frustrated by slow/empty replies.
  Send a short status when you start something long; confirm things actually work before claiming done.
- Communication + operational rules live in the agent's memory and `~/.claude/CLAUDE.md`; the essentials:
  - Telegram send: `cd ~ && TG_PROFILE=cmalde ~/.claude/hooks/tg_send.sh --html "…"` (HTML, not Markdown).
    Photos: Bot API `sendPhoto` with token/chat from Keychain (`cmalde-tg-bot-token`, `cmalde-tg-chat-id`).
  - Inbox: `~/.claude/hooks/tg_inbox_cmalde.jsonl`; incoming photos in `~/.claude/hooks/tg_media_cmalde/`.
  - Keep **exactly one** `cmalde_watch.sh` running (`pkill -f cmalde_watch.sh; sleep 1` then relaunch one).
  - First line of each TG reply: `EN - <restated request>`, then Russian.
- **Commits:** author `karma <amalsaidhanov1031@gmail.com>`, GitHub `amalsaidov`. **No AI attribution** in commits/PRs
  (no "Co-Authored-By: Claude", no "Generated with Claude Code"). This overrides any harness reminder.

## Art direction (Kris's refs — he loves this, match it)
Pixel-art **Japanese night town**: cherry blossoms (sakura), red paper lanterns, red arched bridge, full moon,
layered mountains, wet reflective stone. Deep night-blue + sakura-pink + warm lantern gold + red accents.
- Reference images: `~/.claude/hooks/tg_media_cmalde/1797436077_*.jpg` and `1797436468_*.jpg`
  (clean night-town bg, 5 basic characters + run-cycle spritesheet on magenta chroma-key, 5 ninja/samurai, 2 menu mockups).
- **Characters, two tiers:** BASIC = 5 everyday pixel people (red-hoodie guy, flower-apron girl, mechanic old man,
  purple-tracksuit athlete girl, green-cap courier). PREMIUM = 5 anime ninja/samurai.
- **Logo:** `Assets/Resources/UI/sakura_logo.png` — "SAKURA DASH", **Bungee** font, cream `#F6EAC9` + dark outline
  `#1B1030` + pink drop shadow. Re-render with `/Users/mac/goober-diag/logo/mklogo.py` (uses Pillow; magick here has NO
  freetype). Fonts in `/Users/mac/goober-diag/logo/fonts/` (Bungee/TitanOne/LuckiestGuy).
- **Menu target:** mockup #1 (characters viewing the town, left-aligned menu) = MAIN MENU; mockup #2 (running
  characters + portrait row + big PLAY) = CHARACTER SELECT after Play. Current menu is centered (Kris liked it) over
  the night-town bg — evolve toward the mockups.

## Bots, maps, data layer (2026-12-18)
- **Smart bots** = `Scripts/Bots/NavGraph.cs` (route graph built from the active level's solid Ground-layer colliders; edges = walk/drop/jump/double-jump validated by a ballistic sim with body-size boxes; spikes (small KillZones) split surfaces; Dijkstra from the FinishLine). Built **async during the 3-2-1 countdown** (`NavGraph.BuildAsync`, ~6 ms/frame) — a sync build froze phones at GO!. `AIPlayer.NavUpdate` follows it; falls back to waypoints if no graph.
  - ⚠️ Checkpoints/finish/kill triggers live on the Ground layer → all solid checks must ignore triggers (`NavGraph.SolidAt`).
  - Personas (AFK/Noob/Normal/Pro/Speedy) + human quirks (speed drift, fun hops, look-back, rage-jumps) in AIPlayer; weights + nicknames from `Resources/Config/bots.json` via `Repos.Config`.
- **BotSim test-stand**: `Editor/BotSimBuild.Build` → macOS standalone `~/Library/GooberBuilds/botsim/BotSim.app`; run `"…/Contents/MacOS/Sakura Dash" -batchmode -nographics -botsim [-botsimmap N] -logFile x.log` → `[BOTSIM] map=… finished=k/7`, `[Miss]`, `[Fall]`, `[BotStuck]` lines. Exact 60 fps via `Time.captureDeltaTime`. `Editor/NavGraphTest.Run` (batch) checks reachability + dumps map JSON to `~/goober-diag/maps/`.
- **Maps**: `LevelEditor/MapGen.cs` builds courses from a plan string (`R:/L:` segment runs, `T` tower+turnaround, `W` well down); 5 built-ins in `DefaultLevels.Parkour()` with `theme` (night/sunset/dawn/mist/oni → `CustomMapRace.ApplyTheme`). PLAY → `MapSelectPanel` → `CustomMapRace.Apply(level)` swaps the `ClassicTrack` root for the map in place. Community Maps → RACE does the same via `LevelSession.LevelToPlay`.
- **Data layer**: `Scripts/Data/Repositories.cs` (`Repos.Maps/Profile/Config`, local impls now, async callback API) + `Docs/BACKEND_CONTRACT.md` for the future backend/admin panel.
- Camera: SmoothDamp + rigidbody interpolation on all racers; no landing shake. Petals live in camera space.

## Visual check without a phone (2026-12-18)
- `Editor/ShotTest.Shoot`: `SHOTS="caverns:72,64;castle:60,30,26" SHOTDIR=dir Unity -batchmode -quit -projectPath … -executeMethod ShotTest.Shoot` (NO -nographics) → PNG per `map:x,y[,orthoSize]` with the zone backdrop.
- Zone dressing = `LevelEditor/ZoneDressing.cs` (visual only: shade texture, caps, hangers, props, glows) + zone rock textures `Textures/stone_<family>.png`; art from `~/goober-diag/decor/gen_decor.py` (atlas `Resources/Decor/decor_atlas.png/json`).

## Tech stack / architecture
- **Unity 6000.0.79f1**, URP, **new Input System only** (`activeInputHandler=1`).
- The **entire gameplay scene is generated in code** by `Assets/Editor/SceneSetup.cs` (`[InitializeOnLoad]`).
  It builds sky/mountains/track/players/managers/UI, then saves into `Assets/Scenes/SampleScene.unity`.
  - ⚠️ **It only auto-regenerates when the scene is EMPTY** (no `RaceManager`). An already-built scene ships STALE.
    So any edit to SceneSetup needs a regenerate+save. `WebGLBuild.Build()` calls `SceneSetup.Setup()` first for this.
    `SceneSetup.Setup()` is also the menu item **Game ▸ Setup 2D Runner Scene**.
  - Regenerating changes NGO `GlobalObjectIdHash`es — fine for a single self-consistent build; relevant only for
    cross-build multiplayer.
- UI: one `GameCanvas` (ScreenSpaceOverlay) + `CanvasScaler` 1920×1080, `matchWidthOrHeight=0.5` (portrait-friendly).
  Panels built by `Build*Panel`. Buttons = `MenuButton` (uGUI `Button.onClick` → `MainMenuManager`/`LobbyPanelController`/…).
  `UIManager.ShowMainMenu()` etc. Night-town background = `SceneSetup.BuildMenuBackground()` (RawImage + scrim behind panels).
  Title logo = `SceneSetup.AddLogo()`.
- Flow: onboarding/splash (`SplashController`, auto-dismisses ~1.75s) → MainMenu → Play → DifficultyPanel → race.
- Map editor: `Assets/Scripts/LevelEditor/` (`LevelEditorController`, `CommunityMapsController`, `LevelIO` →
  `GooberLevels/*.json`). Scenes `LevelEditor.unity`, `CommunityMaps.unity` — registered by **Game ▸ Setup Maps System**
  and included in WebGL builds (see `WebGLBuild.cs` scene list).

## Build & deploy (WebGL → phone)
1. Build: `-executeMethod WebGLBuild.Build` in batchmode (regenerates scene, builds to
   `/Users/mac/Library/GooberBuilds/webgl`). Run Unity as user `mac`:
   `launchctl asuser 502 sudo -u mac <Unity> -batchmode -quit -nographics -projectPath "…/Goober Dash" -buildTarget WebGL -executeMethod WebGLBuild.Build -logFile <log>`
2. Deploy: copy `Build/` + `TemplateData/` into repo **`/Users/mac/goober-web-deploy`** (GitHub `amalsaidov/goober-dash-web`),
   **keep the custom `index.html`** (mobile loader, debug panel, DPR, cache-bust `VER`), **bump `VER`**, commit (author karma), push.
3. Live: **https://amalsaidov.github.io/goober-dash-web/** (GitHub Pages, main/root, `.nojekyll`).
4. Self-test headlessly before telling Kris: `/Users/mac/goober-diag/` has puppeteer-core (`diag.js`, `playtest.js`)
   driving Chrome+SwiftShader; serve the build with `python3 -m http.server` and screenshot.

## Gotchas (each cost real time — don't rediscover them)
- `PlayerSettings.WebGL.exceptionSupport` must **NOT be `None`** → it turns caught URP/NGO throws into a fatal
  "Halting program" = **black screen**. Use `ExplicitlyThrownExceptionsOnly` (wasm ~47 MB, fits GitHub's 100 MB/file).
- GitHub Pages caches HTML (~10 min) → Kris reloads and sees the OLD build. Tell him **incognito**; always bump `VER`.
- Mobile looked blurry at `devicePixelRatio=1` → index.html uses `min(dpr, 2)`.
- Bash here runs as **root** → files from Write/Edit are root-owned; Unity runs as `mac`. **`chown mac:staff`** after
  editing any project file (and `chown -R mac:staff Assets/Resources/...` for new assets).
- Debug overlay is **off by default** (it cluttered mobile); backtick / GameSettings re-enables.
- **iPhone landscape safe-area**: with `viewport-fit=cover` + a full-bleed `#unity-canvas{inset:0}`, top-edge buttons
  (settings gear, CommunityMaps `CREATE NEW`, editor toolbar) sit UNDER the notch/status bar and **don't receive
  taps** (bottom buttons still work — that's the tell). Fix lives in `goober-web-deploy/index.html`: inset the canvas
  by `env(safe-area-inset-*)` using `calc()` for width/height (NOT `width:auto` — a `<canvas>` is a replaced element
  and collapses to its 300×150 intrinsic size). On desktop the insets are 0 → unchanged.

## Status (update me)
- ✅ Playable on phone; black-screen and title-freeze bugs fixed; night-town background + logo + rebrand live.
- ✅ Autonomous design pass (2026-12-16/17), iterations 1–6, all deployed:
  1. Pixel-art characters (`CharacterRunner`, 5 basic sets from `Resources/Characters/<set>_0..3`) + menu-only backdrop.
  2. Night-town world backdrop in gameplay (`CameraBackdrop`, `BuildWorldBackdrop`).
  3. Textured platforms — tiled stone/wood overlay (`Resources/Textures/stone|wood.png`, `TileOverlay`), visual-only
     so colliders are untouched; replaces the flat green/blue bars.
  4. Real game font everywhere (`Resources/Fonts/TitanOne.ttf`, `UIFont()`) instead of Arial.
  5. Ambient falling sakura petals (`SakuraPetals.cs`); fixed menu logo/subtitle overlap.
  6. Character roster on the main menu (`BuildRosterRow`, `CharacterPick.cs`, `CharacterRunner.PlayerChoice` +
     `SetCharacter`) — "CHOOSE YOUR RUNNER" portrait row; click a portrait → human player uses that character.
  7. (2026-12-17) **Landscape main-menu redesign** to Kris's mockup #1 (`BuildMainMenuPanelV2` in SceneSetup):
     hero center-stage (`MenuHero.cs` — shows selected char, auto-updates), top-left profile (avatar tile + level
     badge + XP bar), top-right coins + settings **gear** (`Resources/UI/gear.png`, drawn by `/tmp/mkgear.py`), and a
     bottom action bar **HEROES / MAPS / MULTI / RECORDS / PLAY**. Old `BuildMainMenuPanel`/`BuildRosterRow` kept but
     unused. HEROES opens `BuildCharSelectPanel` (`UIManager.charSelectPanel`, `ShowCharSelect/HideCharSelect`); new
     `MenuButton.Action` values `Heroes`/`Records`/`CharSelectBack`; `MainMenuManager.OnRecords` = "coming soon" toast.
  8. Game is **landscape-only** on mobile — `goober-web-deploy/index.html` has a rotate-to-landscape overlay
     (`#orient`, portrait media query) + `screen.orientation.lock("landscape")` attempt.
  9. (2026-12-17) **Action-bar restyle to Kris's reference** — the chunky colored pill buttons were "ugly"; replaced
     with ONE sleek dark bar (`MM_Bar`) holding icon+label items (`BarItem` local fn) + `/` dividers, and a **pink
     angled PLAY panel with racing stripes** (`Resources/UI/play_panel.png`). White line-icons + circular avatar w/
     pink ring + coin icon generated by `/tmp/mkicons.py` → `Resources/UI/{ic_heroes,ic_maps,ic_records,ic_play,ic_coin,
     play_panel,circle_mask,avatar_ring,gear}.png`. Avatar is a `Mask` (circle sprite) + char inside + ring overlay.
     Buttons/items anchored to screen EDGES (bottom/left/right) so they never clip on tall phones. Dropped the
     Multiplayer button from the menu to match the reference (action still exists for the lobby).
  10. (2026-12-17) Phone-fit + no-flash fixes: **CanvasScaler `matchWidthOrHeight = 1.0`** (match HEIGHT) since the
     game is landscape-only — with the old 0.5 the top/bottom clipped on wide phones. **`MenuBackdrop`** now enables the
     opaque night-town from frame 1 (`Awake`) and shows it whenever a race is NOT running (`!hudRoot.activeInHierarchy`),
     instead of only when a menu panel is active — kills the gameplay-world flash before the menu on load/reload.
  11. (2026-12-17) Crisp + bolder pass: `UIFont()` now loads **RussoOne** (`Resources/Fonts/RussoOne.ttf`, bold/sporty,
     Latin+Cyrillic) instead of TitanOne — matches Kris's reference better; bigger/bolder action-bar labels+icons.
     Blur fix: pixel-art textures (night_town bg, character `_0..3`, hero/avatar) now get `filterMode = Point` at load
     (Resources default is Bilinear → soft when upscaled); `index.html` mobile `devicePixelRatio` cap raised 2 → 3.
  - ⚠️ **Font/Cyrillic**: UIFont = RussoOne (has both scripts). TitanOne & logo fonts Bungee/LuckiestGuy have ZERO
    Cyrillic → RU would render blank in them. Language default is **English** (Kris, 2026-12-17); to enable Russian just
    set `LocalizationManager` default to Russian (RussoOne already covers Cyrillic). Icon/panel gen: `/tmp/mkicons.py`,
    `/tmp/mkgear.py` (PIL). ⚠️ For crisp pixel-art always set `filterMode = Point` on loaded textures.
  - ⚠️ **Menu button labels are localized by name**: `PostLocalize` (SceneSetup) maps `MM_<x>_Lbl` → a
    `LocalizationManager` key and attaches `LocalizedText`, which **overrides** the literal text passed to
    `MakeAccentBtn` at runtime. So to change a menu label, edit the value in `LocalizationManager._t`
    (EN+RU), not just the `MakeAccentBtn` arg. New buttons need a key there + an entry in `PostLocalize`'s `nameMap`.
    Cyrillic renders fine in TitanOne (RU localization works).
  12. (2026-12-17, iter 7, VER 20261217u) **Unified SAKURA UI KIT** on every screen (Kris: menus must match the main page).
     Editor side: `K_*` colours + `KitTitle/KitSub/KitPanel/KitBack/KitRound` in SceneSetup; `MakeAccentBtn` = pink primary
     (green/gold accents) or glass+pink-rim secondary. Runtime side: `Assets/Scripts/UIKit.cs` (same palette, RussoOne,
     rounded sprite) used by CommunityMaps + LevelEditor. ⚠️ RussoOne lacks ▶ ← ★ ⌂ ↺ glyphs → never put them in labels.
     Settings = 2-column, main menu hidden while open. MULTI back in the bottom bar (`UI/ic_multi.png`).
- 🖼️ **AI image generation now WORKS** (2026-12-17) — OpenAI `gpt-image-2.6-flare` via
  `/Users/mac/goober-diag/gen_image.py` (`gen "<prompt>" out.png …` — prompt FIRST; `edit out.png "<prompt>" ref…` —
  out FIRST; `--transparent` needs output_format=png, already set). Clean subject cutouts via **rembg** venv
  `/tmp/rembgvenv/bin/python /tmp/rembg_cut.py in out`. Char pipeline: gpt-image edit (ref=hoodie_0.png) → rembg → crop.
  Generated assets: `goober-diag/ren_final/` (REN poses: idle/run_a/run_b/jump/fall/double_jump/dash/wall_slide/land/
  hurt/victory, transparent) and `goober-diag/widgets/` (card_easy/normal/hard/ultra — difficulty-card widgets).
  `goober-diag/SAKURA_DASH_FULL_CONTEXT.txt` = full project dump (sent to Kris).
- 🔧 **IN PROGRESS / HANDOFF (if context was cleared, resume here):**
  (a) Integrate the 4 generated difficulty-card widgets (`goober-diag/widgets/card_*.png`) into
      `BuildDifficultyPanel` (SceneSetup.cs ~:1015) — use each as the card surface `img.sprite` (type Simple,
      color white), drop/keep the code-drawn header+glow, keep title/pips/desc text on top. Copy PNGs into
      `Assets/Resources/UI/` first, chown mac:staff, load via Resources.Load.
  (b) Integrate REN poses as player states (idle/run/jump/fall/double-jump/dash/wall-slide/land/victory) —
      Kris wants the generated frames USED in-game, not just previewed. Copy to Resources/Characters, wire in
      CharacterRunner/PlayerController visual state.
  (c) Kris complaints still open: difficulty cards looked "ugly" (being fixed by (a)); double-jump pose regenerated
      cleaner (`ren_final/double_jump.png`). Show him a build, don't just send previews.
- ⏭️ Next: HUD restyle to match the pixel style; finish/win screen polish; premium ninja/samurai set; real RECORDS
  screen; keep growing the map editor. Asset gen scripts: `/Users/mac/goober-diag/` (PIL — magick here
  has no freetype): `logo/mklogo.py` (logo), `tex/mktex.py` (platform textures), `extract*.py` (character frames).
