# Third-party assets in the build — licences

The free asset library lives OUTSIDE the repository: `~/goober-diag/assets_lib/` (README.md, LICENSES.csv = the full register, CREDITS.md = credits text). Only what ships is listed here; when an asset is added to or removed from the build, copy / delete its LICENSES.csv row in this file and update `Assets/Resources/credits.txt` (the in-game Settings > Other > Credits screen; CC-BY needs author + licence + changes).

## Music (KRIS 12-29 19:5x) — `Assets/StreamingAssets/music/*.mp3`

Game files are the library's `music/ogg/NN_*.ogg` converted to mono MP3 96 kbit/s (`ffmpeg -ac 1 -ar 44100 -c:a libmp3lame -b:a 96k`), loaded on demand by `Assets/Scripts/MusicBox.cs`. In use: 01 menus, 04 races, 08 finals, 10 podium; the rest are reachable with `?music=NN` (audition).

| File | Title | Author | Source | Licence | Credit line |
|---|---|---|---|---|---|
| `01_menu_hot_springs_town.mp3` | Hot Springs Town | Kistol | https://opengameart.org/content/hot-springs-town | CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) | none (optional: Kistol) |
| `02_menu_shinrin_yoku.mp3` | Shinrin-Yoku | Varon Kein | https://opengameart.org/content/shinrin-yoku | CC-BY 4.0 (https://creativecommons.org/licenses/by/4.0/) | "Shinrin-Yoku" by Varon Kein, CC-BY 4.0 (opengameart.org) |
| `03_menu_ishikari_lore.mp3` | Ishikari Lore | Kevin MacLeod | https://incompetech.com/music/royalty-free/music.html (licence: https://incompetech.com/music/royalty-free/licenses/) | CC-BY 4.0 (https://creativecommons.org/licenses/by/4.0/) | "Ishikari Lore" Kevin MacLeod (incompetech.com) Licensed under Creative Commons: By Attribution 4.0 http://creativecommons.org/licenses/by/4.0/ |
| `04_race_8bit_ninja.mp3` | 8-Bit Ninja | FoxSynergy | https://opengameart.org/content/8-bit-ninja | CC-BY 3.0 (https://creativecommons.org/licenses/by/3.0/) | "8-Bit Ninja" by FoxSynergy, CC-BY 3.0 (author asks: credit as FoxSynergy and let him know about the project) |
| `05_race_retro_samurai.mp3` | Retro Samurai (8-Bit) | FoxSynergy | https://opengameart.org/content/retro-samurai-8-bit | CC-BY 3.0 (https://creativecommons.org/licenses/by/3.0/) | "Retro Samurai (8-Bit)" by FoxSynergy, CC-BY 3.0 |
| `06_race_chipnese.mp3` | Chipnese | Spring Spring | https://opengameart.org/content/chipnese | CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) | none |
| `07_race_japanese_fight_loop.mp3` | Looping Japanese fight track | Pepsidog | https://opengameart.org/content/looping-japanese-fight-track | CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) | none |
| `08_final_samurai_nights.mp3` | Samurai Nights | Majadroid (Maik Hoffmann) | https://opengameart.org/content/samurai-nights | CC-BY 3.0 (https://creativecommons.org/licenses/by/3.0/) | "Samurai Nights" by Majadroid (Maik Hoffmann, majadroid.com), CC-BY 3.0 |
| `09_final_boss_koto.mp3` | Boss_Koto | G_P | https://opengameart.org/content/bosskoto | CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) | none |
| `10_victory_win_fanfare.mp3` | Win Fanfare | gchoc | https://opengameart.org/content/win-fanfare | CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) | none |
| `11_victory_fanfare_short.mp3` | Victory Fanfare Short | cynicmusic | https://opengameart.org/content/victory-fanfare-short | CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/) | none (author would like to hear about the project) |

## Fonts

| File | Title | Licence |
|---|---|---|
| `Assets/Resources/Fonts/RussoOne.ttf` | Russo One (Jovanny Lemonad) | SIL OFL 1.1 |
