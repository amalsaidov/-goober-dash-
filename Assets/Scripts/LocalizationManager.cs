using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages EN / RU localization. Add LocalizedText to any UI Text
/// component to auto-update when the language changes.
/// </summary>
public class LocalizationManager : MonoBehaviour
{
    public static LocalizationManager Instance;
    public static event System.Action OnLanguageChanged;

    public enum Lang { English = 0, Russian = 1 }
    public Lang Current { get; private set; } = Lang.English;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
        Current = (Lang)PlayerPrefs.GetInt("Language", 0); // English for now (Kris's call 2026-12-17)
    }

    public void SetLanguage(Lang lang)
    {
        if (Current == lang) return;
        Current = lang;
        PlayerPrefs.SetInt("Language", (int)lang);
        PlayerPrefs.Save();
        OnLanguageChanged?.Invoke();
    }

    public string Get(string key)
    {
        if (_t.TryGetValue(key, out var arr))
            return Current == Lang.Russian ? arr[1] : arr[0];
        return key; // fallback: show key
    }

    // Static version used before Instance exists (e.g. SceneSetup)
    public static string Default(string key)
    {
        if (_t.TryGetValue(key, out var arr)) return arr[0];
        return key;
    }

    // ── String table  [English, Russian] ──────────────────────────────────
    static readonly Dictionary<string, string[]> _t = new()
    {
        // ── Main Menu ─────────────────────────────────────────────────────
        { "menu.subtitle",       new[] { "RACE  \u00b7  JUMP  \u00b7  WIN",
                                          "\u0413\u041e\u041d\u041a\u0410  \u00b7  \u041f\u0420\u042b\u0416\u041a\u0418  \u00b7  \u041f\u041e\u0411\u0415\u0414\u0410" }},
        { "menu.play",           new[] { "PLAY",
                                          "\u0418\u0413\u0420\u0410\u0422\u042c" }},
        { "menu.multiplayer",    new[] { "MULTI",
                                          "\u041c\u0423\u041b\u042c\u0422\u0418" }},
        { "settings.touchlayout", new[] { "CONTROLS LAYOUT", "РАСКЛАДКА КНОПОК" }},
        { "settings.reset",      new[] { "RESET DEFAULTS", "СБРОСИТЬ" }},
        { "settings.graphics",   new[] { "GRAPHICS", "ГРАФИКА" }},
        { "settings.player",     new[] { "PLAYER", "ИГРОК" }},
        { "settings.color",      new[] { "Your Color", "Твой цвет" }},
        { "menu.heroes",         new[] { "HEROES",
                                          "\u0413\u0415\u0420\u041e\u0418" }},
        { "menu.maps",           new[] { "MAPS",
                                          "\u041c\u0410\u0420\u0428\u0420\u0423\u0422\u042b" }},
        { "menu.records",        new[] { "RECORDS",
                                          "\u0420\u0415\u041a\u041e\u0420\u0414\u042b" }},
        { "menu.settings",       new[] { "SETTINGS",
                                          "НАСТРОЙКИ" }},

        // ── Settings ──────────────────────────────────────────────────────
        { "settings.title",      new[] { "SETTINGS",
                                          "\u041d\u0410\u0421\u0422\u0420\u041e\u0419\u041a\u0418" }},
        { "settings.subtitle",   new[] { "Customize your experience",
                                          "\u041d\u0430\u0441\u0442\u0440\u043e\u0439\u0442\u0435 \u0438\u0433\u0440\u0443 \u043f\u043e\u0434 \u0441\u0435\u0431\u044f" }},
        { "settings.display",    new[] { "DISPLAY",
                                          "ЭКРАН" }},
        { "settings.gameplay",   new[] { "GAMEPLAY",
                                          "ГЕЙМПЛЕЙ" }},
        { "settings.experience", new[] { "EXPERIENCE",
                                          "ОПЫТ" }},
        { "settings.controls",   new[] { "CONTROLS",
                                          "УПРАВЛЕНИЕ" }},
        { "settings.language",   new[] { "Language",     "\u042f\u0437\u044b\u043a" }},
        { "settings.quality",    new[] { "Quality",      "\u041a\u0430\u0447\u0435\u0441\u0442\u0432\u043e" }},
        { "settings.roundtime",  new[] { "Round Time",   "\u0412\u0440\u0435\u043c\u044f \u0440\u0430\u0443\u043d\u0434\u0430" }},
        { "settings.elim",       new[] { "Bots Out / Round",
                                          "\u0412\u044b\u0431. \u0431\u043e\u0442\u043e\u0432 / \u0440\u0430\u0443\u043d\u0434" }},
        { "settings.shake",      new[] { "Camera Shake", "\u0422\u0440\u044f\u0441\u043a\u0430 \u043a\u0430\u043c\u0435\u0440\u044b" }},
        { "settings.trails",     new[] { "Player Trails","\u0421\u043b\u0435\u0434\u044b \u0438\u0433\u0440\u043e\u043a\u0430" }},
        { "settings.debug",      new[] { "Debug Overlay","\u0414\u0435\u0431\u0430\u0433 \u0425\u0423\u0414" }},
        { "settings.back",       new[] { "‹  BACK",
                                          "‹  НАЗАД" }},

        // ── Difficulty ────────────────────────────────────────────────────
        { "diff.select",         new[] { "SELECT DIFFICULTY",
                                          "\u0412\u042b\u0411\u0415\u0420\u0418\u0422\u0415 \u0421\u041b\u041e\u0416\u041d\u041e\u0421\u0422\u042c" }},
        { "diff.easy.d1",        new[] { "Beginner bots",
                                          "Боты-новички" }},
        { "diff.easy.d2",        new[] { "Fall off, get stuck",
                                          "Падают и застревают" }},
        { "diff.normal.d1",      new[] { "Balanced race",
                                          "Честная гонка" }},
        { "diff.normal.d2",      new[] { "Fair fight, small slips",
                                          "Редкие ошибки" }},
        { "diff.hard.d1",        new[] { "Sharp bots",
                                          "Опытные боты" }},
        { "diff.hard.d2",        new[] { "Rarely miss a jump",
                                          "Почти без ошибок" }},
        { "diff.ultra.d1",       new[] { "Flawless pros",
                                          "Идеальные профи" }},
        { "diff.ultra.d2",       new[] { "Never miss a shortcut",
                                          "Без единой ошибки" }},

        // ── End Screen ────────────────────────────────────────────────────
        { "end.playagain",       new[] { "PLAY AGAIN",
                                          "Ещё раз" }},
        { "end.mainmenu",        new[] { "MAIN MENU",
                                          "ГЛАВНОЕ МЕНЮ" }},

        // ── Pause ─────────────────────────────────────────────────────────
        { "pause.title",         new[] { "PAUSED",         "\u041f\u0410\u0423\u0417\u0410" }},
        { "pause.resume",        new[] { "RESUME",
                                          "ПРОДОЛЖИТЬ" }},
        { "pause.restart",       new[] { "RESTART",
                                          "ЗАНОВО" }},
        { "pause.mainmenu",      new[] { "MAIN MENU",
                                          "ГЛАВНОЕ МЕНЮ" }},

        // ── Lobby ─────────────────────────────────────────────────────────
        { "lobby.title",         new[] { "MULTIPLAYER",
                                          "\u041c\u0423\u041b\u042c\u0422\u0418\u041f\u041b\u0415\u0415\u0420" }},
        { "lobby.subtitle",      new[] { "LAN  \u00b7  LOCAL NETWORK",
                                          "\u041b\u0410\u041d  \u00b7  \u041b\u041e\u041a\u0410\u041b\u042c\u041d\u0410\u042f \u0421\u0415\u0422\u042c" }},
        { "lobby.connecthdr",    new[] { "JOIN OR HOST",
                                          "\u041f\u041e\u0414\u041a\u041b\u042e\u0427\u0418\u0422\u042c\u0421\u042f" }},
        { "lobby.host",          new[] { "HOST GAME",
                                          "СОЗДАТЬ ИГРУ" }},
        { "lobby.iplabel",       new[] { "Host IP:",       "IP \u0445\u043e\u0441\u0442\u0430:" }},
        { "lobby.join",          new[] { "JOIN GAME",
                                          "ПОДКЛЮЧИТЬСЯ" }},
        { "lobby.back",          new[] { "‹  BACK",
                                          "‹  НАЗАД" }},
        { "lobby.roomhdr",       new[] { "WAITING FOR PLAYERS",
                                          "\u041e\u0416\u0418\u0414\u0410\u041d\u0418\u0415 \u0418\u0413\u0420\u041e\u041a\u041e\u0412" }},
        { "lobby.togglebots",    new[] { "TOGGLE BOTS",
                                          "БОТЫ   ВКЛ/ВЫКЛ" }},
        { "lobby.start",         new[] { "START GAME",
                                          "НАЧАТЬ ИГРУ" }},
        { "lobby.leave",         new[] { "LEAVE",
                                          "ВЫЙТИ" }},
        { "lobby.yourip",        new[] { "Your IP:  ",
                                          "Ваш IP:  " }},
        { "lobby.connected",     new[] { "Connected to host",
                                          "\u041f\u043e\u0434\u043a\u043b\u044e\u0447\u0435\u043d\u043e \u043a \u0445\u043e\u0441\u0442\u0443" }},
        { "lobby.bots.on",       new[] { "Bots: ON",       "\u0411\u043e\u0442\u044b: \u0412\u041a\u041b" }},
        { "lobby.bots.off",      new[] { "Bots: OFF",      "\u0411\u043e\u0442\u044b: \u0412\u042b\u041a\u041b" }},
        { "lobby.players.fmt",   new[] { "Players: {0} / 16",
                                          "\u0418\u0433\u0440\u043e\u043a\u0438: {0} / 16" }},

        // ── UI 2.0 Profile (U1–U4) ──
        { "prof.title",          new[] { "PROFILE", "ПРОФИЛЬ" }},
        { "prof.back",           new[] { "BACK", "НАЗАД" }},
        { "prof.tab.overview",   new[] { "OVERVIEW", "ОБЗОР" }},
        { "prof.tab.history",    new[] { "HISTORY", "ИСТОРИЯ" }},
        { "prof.edit",           new[] { "EDIT", "ИЗМЕНИТЬ" }},
        { "prof.level",          new[] { "LEVEL", "УРОВЕНЬ" }},
        { "prof.matches",        new[] { "MATCHES", "МАТЧИ" }},
        { "prof.wins",           new[] { "WINS", "ПОБЕДЫ" }},
        { "prof.winrate",        new[] { "WIN RATE", "% ПОБЕД" }},
        { "prof.best",           new[] { "BEST FINISH", "ЛУЧШЕЕ МЕСТО" }},
        { "prof.tophero",        new[] { "MOST PLAYED HEROES", "ЛЮБИМЫЕ ГЕРОИ" }},
        { "prof.tophero.empty",  new[] { "Play a match to see your favourite heroes here", "Сыграй матч, и здесь появятся любимые герои" }},
        { "prof.games.fmt",      new[] { "{0} matches", "матчей: {0}" }},
        { "prof.t.rookie",       new[] { "Sakura rookie", "Сакура-новичок" }},
        { "prof.t.roof",         new[] { "Rooftop runner", "Бегун по крышам" }},
        { "prof.t.runner",       new[] { "Festival regular", "Завсегдатай фестиваля" }},
        { "prof.t.winner",       new[] { "Champion of the night", "Чемпион ночи" }},
        { "prof.t.legend",       new[] { "Lantern legend", "Легенда фонарей" }},
        { "prof.hist.empty",     new[] { "No matches yet", "Матчей пока нет" }},
        { "prof.hist.empty2",    new[] { "Your last 50 matches will show up here", "Здесь будут твои последние 50 матчей" }},
        { "prof.hist.count",     new[] { "last {0} matches", "последних матчей: {0}" }},
        { "prof.play",           new[] { "PLAY", "ИГРАТЬ" }},
        { "prof.res.win",        new[] { "WIN", "ПОБЕДА" }},
        { "prof.res.final",      new[] { "FINAL", "ФИНАЛ" }},
        { "prof.res.r3",         new[] { "ROUND 3", "РАУНД 3" }},
        { "prof.res.r2",         new[] { "ROUND 2", "РАУНД 2" }},
        { "prof.res.r1",         new[] { "OUT R1", "ВЫЛЕТ Р1" }},
        { "prof.res.left",       new[] { "LEFT", "ПОКИНУЛ" }},
        { "prof.place.fmt",      new[] { "Place #{0} of {1}", "Место #{0} из {1}" }},
        { "prof.round.final",    new[] { "Final", "Финал" }},
        { "prof.ago.now",        new[] { "just now", "только что" }},
        { "prof.ago.min",        new[] { "{0} min ago", "{0} мин назад" }},
        { "prof.ago.h",          new[] { "{0} h ago", "{0} ч назад" }},
        { "prof.ago.d",          new[] { "{0} d ago", "{0} дн назад" }},
        { "res.stage.win",       new[] { "Win", "Победа" }},
        { "res.you",             new[] { "YOU", "ТЫ" }},
        { "res.reached.win",     new[] { "Champion!", "Чемпион!" }},
        { "res.reached.final",   new[] { "reached the final", "дошёл до финала" }},
        { "res.reached.r",       new[] { "out in round {0}", "вылет в раунде {0}" }},
        { "res.rewards",         new[] { "REWARDS", "НАГРАДЫ" }},
        { "res.r.place",         new[] { "Place #{0}", "Место #{0}" }},
        { "res.r.rounds",        new[] { "Rounds passed x{0}", "Пройдено раундов x{0}" }},
        { "res.r.track",         new[] { "Coins on the track", "Монеты на трассе" }},
        { "res.total",           new[] { "TOTAL", "ИТОГО" }},
        { "res.stats",           new[] { "MATCH", "МАТЧ" }},
        { "res.s.time",          new[] { "time", "время" }},
        { "res.s.jumps",         new[] { "jumps", "прыжки" }},
        { "res.s.dashes",        new[] { "dashes", "рывки" }},
        { "res.s.falls",         new[] { "falls", "падения" }},
        { "res.winner",          new[] { "Winner: {0}", "Победитель: {0}" }},
        { "res.levelup",         new[] { "LEVEL {0}!", "УРОВЕНЬ {0}!" }},
        { "res.profile",         new[] { "PROFILE", "ПРОФИЛЬ" }},
        { "res.home",            new[] { "HOME", "ДОМОЙ" }},
        { "res.again",           new[] { "PLAY AGAIN", "ИГРАТЬ СНОВА" }},
        { "lobby.mode.fmt",      new[] { "MATCH  \u00b7  {0} PLAYERS", "МАТЧ  \u00b7  {0} ИГРОКА" }},
        { "lobby.change",        new[] { "CHANGE", "СМЕНИТЬ" }},
        { "lh.profile",          new[] { "PROFILE", "ПРОФИЛЬ" }},
        { "lh.shop",             new[] { "SHOP", "МАГАЗИН" }},
        { "lh.friends",          new[] { "FRIENDS", "ДРУЗЬЯ" }},
        { "lh.firstwin",         new[] { "First win of the day: x2 coins", "Первая победа дня: x2 монет" }},
        { "lh.firstwin.done",    new[] { "First win done · x2 again tomorrow", "Победа дня есть · x2 снова завтра" }},
        { "res.r.firstwin",      new[] { "First win of the day x2", "Первая победа дня x2" }},
        { "lobby.choose",        new[] { "Choose a map", "Выбери карту" }},

        // ── HUD ───────────────────────────────────────────────────────────
        { "lobby.joined.fmt",    new[] { "{0} joined",          "{0} зашёл" }},
        { "lobby.count.fmt",     new[] { "PLAYERS  {0} / {1}",  "ИГРОКИ  {0} / {1}" }},
        { "lobby.startin.fmt",   new[] { "STARTING IN {0}",     "СТАРТ ЧЕРЕЗ {0}" }},
        { "lobby.hud",           new[] { "Lobby",               "Лобби" }},
        { "lobby.wait",          new[] { "WAITING FOR PLAYERS…", "ЖДЁМ ИГРОКОВ…" }},
        { "spectate.qualified",  new[] { "YOU QUALIFIED!",      "ТЫ ПРОШЁЛ!" }},
        { "hub.secret",          new[] { "AWESOME!",            "КРАСАВЧИК!" }},
        { "hub.secret.sub.fmt",  new[] { "SECRET FOUND  +{0} COINS", "СЕКРЕТ НАЙДЕН  +{0} МОНЕТ" }},
        { "spectate.watching.fmt", new[] { "WATCHING {0}",      "СМОТРИМ: {0}" }},
        { "spectate.hint",       new[] { "<  >   switch racer", "<  >   другой игрок" }},
        { "hud.qualified.fmt",   new[] { "{0} / {1} QUALIFIED", "ПРОШЛИ {0} из {1}" }},
        { "hud.final.rule",      new[] { "FINAL \u00b7 first wins", "ФИНАЛ \u00b7 кто первый" }},
        { "hud.getready",        new[] { "GET READY!",     "ПРИГОТОВЬСЯ!" }},
        { "hud.round",           new[] { "Round ",         "Раунд " }},
        { "hud.players.fmt",     new[] { "Players: {0}",   "\u0418\u0433\u0440\u043e\u043a\u0438: {0}" }},

        // ── Messages ──────────────────────────────────────────────────────
        { "msg.youreout",        new[] { "YOU'RE OUT!",
                                          "\u0422\u042b \u0412\u042b\u0411\u042b\u041b!" }},
        { "msg.finished.fmt",    new[] { "You finished #{0}!",
                                          "\u0422\u044b \u0444\u0438\u043d\u0438\u0448\u0438\u0440\u043e\u0432\u0430\u043b #{0}!" }},
        { "msg.youwin",          new[] { "YOU WIN!",
                                          "\u0422\u042b \u041f\u041e\u0411\u0415\u0414\u0418\u041b!" }},
        { "msg.gameover",        new[] { "GAME OVER",
                                          "\u0418\u0413\u0420\u0410 \u041e\u041a\u041e\u041d\u0427\u0415\u041d\u0410" }},
        { "msg.wintext",         new[] { "You beat everyone!",
                                          "\u0422\u044b \u043f\u043e\u0431\u0435\u0434\u0438\u043b \u0432\u0441\u0435\u0445!" }},
        { "msg.losetext",        new[] { "Better luck next time...",
                                          "\u0412 \u0441\u043b\u0435\u0434\u0443\u044e\u0449\u0438\u0439 \u0440\u0430\u0437 \u043f\u043e\u0432\u0435\u0437\u0451\u0442..." }},
        // ── Settings 2.0 (U41/U42) ──
        { "st.tab.game", new[] { "GAME", "ИГРА" }},
        { "st.tab.controls", new[] { "CONTROLS", "УПРАВЛЕНИЕ" }},
        { "st.tab.graphics", new[] { "GRAPHICS", "ГРАФИКА" }},
        { "st.tab.sound", new[] { "SOUND", "ЗВУК" }},
        { "st.tab.access", new[] { "ACCESSIBILITY", "ДОСТУПНОСТЬ" }},
        { "st.tab.profile", new[] { "PROFILE", "ПРОФИЛЬ" }},
        { "st.sec.lang", new[] { "LANGUAGE", "ЯЗЫК" }},
        { "st.sec.feel", new[] { "FEEL", "ОЩУЩЕНИЯ" }},
        { "st.sec.touch", new[] { "TOUCH BUTTONS", "СЕНСОРНЫЕ КНОПКИ" }},
        { "st.sec.keys", new[] { "KEYBOARD", "КЛАВИАТУРА" }},
        { "st.sec.display", new[] { "DISPLAY", "ЭКРАН" }},
        { "st.sec.effects", new[] { "EFFECTS", "ЭФФЕКТЫ" }},
        { "st.sec.debug", new[] { "TESTING", "ДЛЯ ТЕСТОВ" }},
        { "st.sec.volume", new[] { "VOLUME", "ГРОМКОСТЬ" }},
        { "st.sec.vision", new[] { "VISION", "ЗРЕНИЕ" }},
        { "st.sec.you", new[] { "YOU", "ТЫ" }},
        { "st.r.lang", new[] { "Language", "Язык" }},
        { "st.d.lang", new[] { "Text in menus and races", "Текст в меню и в гонках" }},
        { "st.r.shake", new[] { "Camera Shake", "Тряска камеры" }},
        { "st.d.shake", new[] { "Screen shakes on hard landings and hits", "Экран дрожит от ударов и жёстких приземлений" }},
        { "st.r.trails", new[] { "Player Trails", "Шлейф бегунов" }},
        { "st.d.trails", new[] { "Afterimages behind fast runners", "Остаточные силуэты за быстрыми бегунами" }},
        { "st.r.opacity", new[] { "Button Opacity", "Прозрачность кнопок" }},
        { "st.d.opacity", new[] { "How solid the touch buttons look", "Насколько плотные сенсорные кнопки" }},
        { "st.r.layout", new[] { "Button Layout", "Раскладка кнопок" }},
        { "st.d.layout", new[] { "Drag the buttons to where your thumbs rest", "Расставь кнопки под свои пальцы" }},
        { "st.r.quality", new[] { "Quality", "Качество" }},
        { "st.d.quality", new[] { "Lower is smoother on weak phones", "Ниже — плавнее на слабых телефонах" }},
        { "st.r.petals", new[] { "Sakura Petals", "Лепестки сакуры" }},
        { "st.d.petals", new[] { "Petals drifting over the world", "Лепестки, летящие над миром" }},
        { "st.r.debug", new[] { "Debug Overlay", "Отладочный экран" }},
        { "st.d.debug", new[] { "FPS and physics numbers, for testing", "FPS и физика — для тестов" }},
        { "st.r.sfx", new[] { "Effects", "Эффекты" }},
        { "st.d.sfx", new[] { "Jumps, dashes, coins and buttons", "Прыжки, рывки, монеты и кнопки" }},
        { "st.r.music", new[] { "Music", "Музыка" }},
        { "st.d.music", new[] { "Menu and race tracks", "Треки меню и гонок" }},
        { "st.r.theme", new[] { "Theme", "Тема" }},
        { "st.d.theme", new[] { "B & W takes the colour out of the world", "Ч/Б убирает цвет из мира" }},
        { "st.r.cb", new[] { "Colour Blind", "Дальтонизм" }},
        { "st.d.cb", new[] { "Shifts colours so red and green stay apart", "Сдвигает цвета, чтобы красное и зелёное различались" }},
        { "st.r.cbstr", new[] { "Filter Strength", "Сила фильтра" }},
        { "st.d.cbstr", new[] { "How strongly the colour filter works", "Насколько сильно работает фильтр" }},
        { "st.r.hc", new[] { "High Contrast", "Высокий контраст" }},
        { "st.d.hc", new[] { "Light outline on hazards, darker sky, plates under names", "Обводка опасностей, тёмный фон, плашки под никами" }},
        { "opt.protan", new[] { "PROTAN", "ПРОТАН" }},
        { "opt.deutan", new[] { "DEUTAN", "ДЕЙТЕР" }},
        { "opt.tritan", new[] { "TRITAN", "ТРИТАН" }},
        { "st.r.color", new[] { "Your Color", "Твой цвет" }},
        { "st.d.color", new[] { "Colour of your name tag in races", "Цвет твоего ника в гонке" }},
        { "st.r.nick", new[] { "Nickname", "Ник" }},
        { "st.d.nick", new[] { "Change it in your profile", "Меняется в профиле" }},
        { "st.b.profile", new[] { "OPEN PROFILE", "ОТКРЫТЬ ПРОФИЛЬ" }},
        { "st.k.move", new[] { "Move", "Бег" }},
        { "st.k.jump", new[] { "Jump  (x2 in air)", "Прыжок  (x2 в воздухе)" }},
        { "st.k.wall", new[] { "Wall jump", "Прыжок от стены" }},
        { "st.k.dash", new[] { "Dash  (x2 in air)", "Рывок  (x2 в воздухе)" }},
        { "st.k.space", new[] { "Space", "Пробел" }},
        { "opt.on", new[] { "ON", "ВКЛ" }},
        { "opt.off", new[] { "OFF", "ВЫКЛ" }},
        { "opt.high", new[] { "HIGH", "ВЫС" }},
        { "opt.mid", new[] { "MID", "СРЕД" }},
        { "opt.med", new[] { "MED", "СРЕД" }},
        { "opt.low", new[] { "LOW", "НИЗК" }},
        { "opt.ultra", new[] { "ULTRA", "УЛЬТРА" }},
        { "opt.standard", new[] { "STANDARD", "ОБЫЧНАЯ" }},
        { "opt.bw", new[] { "B & W", "Ч/Б" }},
        { "opt.light", new[] { "LIGHT", "МАЛО" }},
        { "opt.full", new[] { "FULL", "МНОГО" }},
        { "prev.title", new[] { "PREVIEW", "ПРЕВЬЮ" }},
        { "prev.live", new[] { "LIVE", "ВЖИВУЮ" }},
        { "prev.chip", new[] { "QUALIFIED", "ПРОХОДИШЬ" }},
        { "prev.you", new[] { "YOU", "ТЫ" }},
        { "prev.hint", new[] { "How a race looks with these picture settings", "Так будет выглядеть гонка с этими настройками" }},
    };
}
