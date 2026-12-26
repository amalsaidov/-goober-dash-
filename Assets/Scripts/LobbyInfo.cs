using System;
using UnityEngine;
using UnityEngine.UI;

/// Task 50 (GAPS G10/G29): the lobby's PASS / MAIL / EVENTS buttons used to open grey wireframe mockups
/// ("PREVIEW · COMING SOON"). They now open small real pages built from data the game already keeps:
///   pass   = the free level-reward track (LevelUpMoment.UNLOCKS) with your level and the XP still needed,
///   mail   = a welcome letter + "what's new" (the latest shipped changes),
///   events = this week's event: points (100 per finished match, max 1000), time left, how to earn.
/// No gems in the game yet → gem chips / the currency tab are hidden while GemsLive is false.
public partial class LobbyV2
{
    internal const bool GemsLive = false;

    static bool IsInfoPage(string key) => key == "pass" || key == "mail" || key == "events";

    static string InfoCaption(string key)
    {
        switch (key)
        {
            case "pass": return L("FREE · REWARDS FOR LEVELS", "БЕСПЛАТНО · НАГРАДЫ ЗА УРОВНИ");
            case "mail": return L("2 LETTERS", "2 ПИСЬМА");
            default: return L("WEEKLY · RESETS ON MONDAY", "НЕДЕЛЬНОЕ · СБРОС В ПОНЕДЕЛЬНИК");
        }
    }

    static string InfoTitle(string key)
    {
        switch (key)
        {
            case "pass": return L("LEVEL REWARDS", "НАГРАДЫ ЗА УРОВНИ");
            case "mail": return L("MAIL", "ПОЧТА");
            default: return L("HANAMI FESTIVAL", "ФЕСТИВАЛЬ ХАНАМИ");
        }
    }

    void BuildInfo(RectTransform body, string key)
    {
        if (key == "pass") BuildPassPage(body);
        else if (key == "mail") BuildMailPage(body);
        else BuildEventPage(body);
    }

    // ── shared bits ─────────────────────────────────────────────────────────────────────────────
    static Image Card(RectTransform p, string n, float x0, float x1, float yTop, float h, Color c)
    {
        var img = Panel(p, n, c, 14); var r = img.rectTransform;
        r.anchorMin = new Vector2(x0, 1); r.anchorMax = new Vector2(x1, 1); r.pivot = new Vector2(0.5f, 1);
        r.offsetMin = new Vector2(0, -yTop - h); r.offsetMax = new Vector2(0, -yTop);
        return img;
    }
    static Text Line(Transform p, string s, int size, Color c, Font f, float x, float y, float w, float h, TextAnchor a = TextAnchor.MiddleLeft)
    {
        var t = T(p, s, size, c, f, a);
        Place(t.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Max(14, size / 2); t.lineSpacing = 1.08f;
        return t;
    }
    static void Bar(Transform p, float x, float y, float w, float h, float k)
    {
        var bar = Panel(p, "Bar", Dark, 6); Place(bar.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
        if (k <= 0f) return;
        var fill = Panel(bar.transform, "Fill", Yel, 6); var fr = fill.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01(k), 1); fr.offsetMin = new Vector2(3, 3); fr.offsetMax = new Vector2(-3, -3);
    }

    // ── PASS: free level rewards ────────────────────────────────────────────────────────────────
    void BuildPassPage(RectTransform body)
    {
        int lv = CoinHud.Level, xp = CoinHud.Xp, need = Mathf.Max(1, CoinHud.XpToNext(lv));
        // left: your level
        var me = Card(body, "Me", 0f, 0.31f, 0f, 420f, Pan);
        Line(me.transform, L("YOUR LEVEL", "ТВОЙ УРОВЕНЬ"), 26, Mut, Bold, 32, 30, 480, 34);
        Line(me.transform, lv.ToString(), 120, Yel, Heavy, 28, 70, 300, 140);
        Bar(me.transform, 32, 230, 470, 34, xp / (float)need);
        Line(me.transform, xp + " / " + need + " XP", 28, Txt, Bold, 32, 276, 470, 36);
        Line(me.transform, L("XP for every match — more the further you get. Rewards unlock by themselves.",
                             "Опыт за каждый матч — чем дальше прошёл, тем больше. Награды открываются сами."), 24, Mut, Semi, 32, 324, 470, 80);

        // right: the track
        var list = LevelUpMoment.Track;
        float rowH = 156f, gap = 12f;
        for (int i = 0; i < list.Length; i++)
        {
            var u = list[i]; bool got = lv >= u.lv;
            var row = Card(body, "Lv" + u.lv, 0.33f, 1f, i * (rowH + gap), rowH, got ? Hex(0x2a2f22, 0.97f) : Pan);
            var badge = Panel(row.transform, "Badge", got ? Yel : In2, 10);
            Place(badge.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(150, 112));
            var bl = T(badge.transform, L("LV ", "УР ") + u.lv, 40, got ? Ink : Txt, Heavy, TextAnchor.MiddleCenter); Stretch(bl.rectTransform);
            string kind = u.kind == "frame" ? L("Avatar frame", "Рамка аватара") : u.kind == "title" ? L("Title", "Титул") : L("Game mode", "Режим игры");
            Line(row.transform, kind.ToUpperInvariant(), 22, Mut, Bold, 200, 30, 640, 30);
            Line(row.transform, Ru ? u.ru : u.en, 40, Txt, Heavy, 200, 62, 760, 56);
            string st;
            if (got) st = L("UNLOCKED", "ОТКРЫТО");
            else
            {
                int left = need - xp; for (int k = lv + 1; k < u.lv; k++) left += CoinHud.XpToNext(k);
                st = L(left + " XP to go", "ещё " + left + " XP");
            }
            var s = T(row.transform, st, 30, got ? Yel : Mut, got ? Heavy : Bold, TextAnchor.MiddleRight);
            Place(s.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(320, 50));
        }
    }

    // ── MAIL: welcome + what's new ──────────────────────────────────────────────────────────────
    void BuildMailPage(RectTransform body)
    {
        string nick = ProfilePanel.Nick ?? L("runner", "бегун");
        var a = Card(body, "Welcome", 0f, 0.42f, 0f, 860f, Pan);
        Line(a.transform, L("FROM THE TEAM", "ОТ КОМАНДЫ"), 22, Yel, Bold, 36, 32, 700, 30);
        Line(a.transform, L("Welcome, ", "Привет, ") + nick + "!", 48, Txt, Heavy, 36, 70, 700, 64);
        Line(a.transform, L("Sakura Dash is a party race show: up to 32 runners, every round only the fastest go through, the last one standing wins.\n\n"
                          + "Run with the arrows, jump (one jump — time it), dash — dash then jump right away for a super jump. Push others off their line.\n\n"
                          + "Every match gives coins and XP: new outfits in the shop, frames and titles for levels. See you on the track!",
                            "Sakura Dash — гоночное шоу: до 32 бегунов, в каждом раунде проходят только самые быстрые, побеждает последний.\n\n"
                          + "Беги стрелками, прыгай (прыжок один — выбирай момент), делай рывок — рывок и сразу прыжок = суперпрыжок. Толкай соперников.\n\n"
                          + "За каждый матч — монеты и опыт: наряды в магазине, рамки и титулы за уровни. Увидимся на трассе!"),
             32, Txt, Semi, 36, 150, 700, 680, TextAnchor.UpperLeft);

        var b = Card(body, "News", 0.44f, 1f, 0f, 860f, Pan);
        Line(b.transform, L("WHAT'S NEW", "ЧТО НОВОГО"), 22, Yel, Bold, 36, 32, 900, 30);
        Line(b.transform, L("Latest update", "Последнее обновление"), 48, Txt, Heavy, 36, 70, 900, 64);
        string[] en = {
            "A gold ring under your feet — find yourself among 32 runners",
            "One tap from the lobby straight into a match",
            "Jump input: presses just before landing and quick taps are never lost",
            "Falling out now has a puff and a short safe moment, no camera jolt",
            "Shorter waits between rounds",
            "Out of the show? Keep watching it to the final",
        };
        string[] ru = {
            "Золотое кольцо под ногами — себя видно среди 32 бегунов",
            "Из лобби в матч — одним нажатием",
            "Прыжок: нажатие перед приземлением и быстрые тапы больше не теряются",
            "Падение — облачко и короткая защита, без рывка камеры",
            "Паузы между раундами короче",
            "Выбыл? Досмотри шоу до финала",
        };
        for (int i = 0; i < en.Length; i++)
        {
            var dot = Panel(b.transform, "Dot", Yel, 3); Place(dot.gameObject, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(40, -190 - i * 104), new Vector2(16, 16));
            Line(b.transform, Ru ? ru[i] : en[i], 30, Txt, Semi, 72, 160 + i * 104, 900, 64);
        }
    }

    // ── EVENTS: this week's points ──────────────────────────────────────────────────────────────
    void BuildEventPage(RectTransform body)
    {
        var now = DateTime.Now; int dow = ((int)now.DayOfWeek + 6) % 7; var weekStart = now.Date.AddDays(-dow); var left = weekStart.AddDays(7) - now;
        long ws = new DateTimeOffset(weekStart).ToUnixTimeSeconds(); int matches = 0;
        foreach (var e in MatchLog.All()) if (e.t >= ws) matches++;
        int pts = Mathf.Min(1000, matches * 100);

        var c = Card(body, "Week", 0f, 1f, 0f, 380f, Pan);
        Line(c.transform, Ru ? ("ЕЩЁ " + left.Days + " Д " + left.Hours + " Ч") : (left.Days + " D " + left.Hours + " H LEFT"), 26, Yel, Bold, 36, 32, 700, 34);
        Line(c.transform, pts + " / 1000", 96, Txt, Heavy, 32, 76, 900, 120);
        Bar(c.transform, 36, 216, 400, 40, pts / 1000f);
        { var br = (RectTransform)c.transform.Find("Bar"); br.anchorMax = new Vector2(1, 1); br.sizeDelta = new Vector2(-72, 40); }   // full card width
        Line(c.transform, pts >= 1000 ? L("Done for this week — well run!", "На этой неделе всё набрано — отличный забег!")
                                      : L((1000 - pts) / 100 + " more finished matches to fill the bar", "Ещё " + (1000 - pts) / 100 + " " + Plural((1000 - pts) / 100, "матч", "матча", "матчей") + " до полной шкалы"),
             30, Mut, Semi, 36, 280, 1700, 50);

        string[,] how = {
            { "+100", "Finish any match (win or not)", "Сыграй любой матч до конца (победа не нужна)" },
            { "10", "matches fill the bar — 1000 points", "матчей заполняют шкалу — 1000 очков" },
            { "MON", "Points reset every Monday at 00:00", "Очки обнуляются в понедельник в 00:00" },
        };
        for (int i = 0; i < 3; i++)
        {
            var row = Card(body, "How" + i, i / 3f, (i + 1) / 3f, 400f, 300f, Pan);
            var rr = row.rectTransform; rr.offsetMin = new Vector2(i == 0 ? 0 : 8, rr.offsetMin.y); rr.offsetMax = new Vector2(i == 2 ? 0 : -8, rr.offsetMax.y);
            Line(row.transform, how[i, 0], 72, Yel, Heavy, 32, 40, 520, 96);
            Line(row.transform, Ru ? how[i, 2] : how[i, 1], 30, Txt, Semi, 32, 150, 520, 110, TextAnchor.UpperLeft);
        }
        Line(body, L("This week: ", "На этой неделе: ") + matches + " " + (Ru ? Plural(matches, "матч", "матча", "матчей") : (matches == 1 ? "match" : "matches")),
             28, Mut, Semi, 4, 730, 900, 40);
    }
}
