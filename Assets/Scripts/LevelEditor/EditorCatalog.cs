using System.Collections.Generic;
using UnityEngine;

/// Task 58 / EDITOR_SPEC §4: one table that drives the editor's palette, handles and settings sheet.
/// Adding a BlockType = one row here. Field values map onto BlockData.speed / distance with human labels.
public static class EditorCatalog
{
    public enum Cat { Terrain, Movers, Hazards, Travel, Race }
    public enum Resize { Both, Width, Height, None }

    public struct Field
    {
        public string en, ru; public int prop;   // 0 = speed, 1 = distance
        public float min, max, step; public bool keepSign;   // keepSign: the stepper edits |value|, the sign = direction (FLIP)
        public Field(string en, string ru, int prop, float min, float max, float step, bool keepSign = false)
        { this.en = en; this.ru = ru; this.prop = prop; this.min = min; this.max = max; this.step = step; this.keepSign = keepSign; }
    }

    public class Entry
    {
        public BlockType type; public Cat cat; public string en, ru; public Vector2 size; public Resize resize;
        public bool flip;            // speed sign = direction (FLIP button)
        public Field[] fields = new Field[0];
        public float speed = 2f, distance = 3.2f;   // defaults written on place
        public Color color;
    }

    static List<Entry> _all;
    public static List<Entry> All { get { if (_all == null) Build(); return _all; } }
    static Dictionary<int, Entry> _byType;
    public static Entry Get(BlockType t) { if (_byType == null) Build(); return _byType.TryGetValue((int)t, out var e) ? e : null; }

    static Entry E(BlockType t, Cat c, string en, string ru, float w, float h, Resize r, Color col, float spd = 2f, float dist = 3.2f, bool flip = false, params Field[] f)
    {
        var e = new Entry { type = t, cat = c, en = en, ru = ru, size = new Vector2(w, h), resize = r, color = col, speed = spd, distance = dist, flip = flip, fields = f ?? new Field[0] };
        _all.Add(e); _byType[(int)t] = e; return e;
    }

    static readonly Color Earth = new Color(0.49f, 0.35f, 0.24f), Wood = new Color(0.86f, 0.55f, 0.30f), Stone = new Color(0.46f, 0.52f, 0.60f),
        Cyan = new Color(0.13f, 0.83f, 0.93f), Teal = new Color(0.18f, 0.70f, 0.70f), Red = new Color(0.94f, 0.27f, 0.33f), Gold = new Color(1f, 0.78f, 0.05f),
        Green = new Color(0.13f, 0.77f, 0.37f), Purple = new Color(0.65f, 0.38f, 0.95f), Orange = new Color(1f, 0.55f, 0.15f), Mint = new Color(0.65f, 0.95f, 0.88f),
        Pink = new Color(0.91f, 0.12f, 0.39f), Sand = new Color(0.80f, 0.62f, 0.45f);

    static void Build()
    {
        _all = new List<Entry>(); _byType = new Dictionary<int, Entry>();
        // 1 Terrain
        E(BlockType.Ground,   Cat.Terrain, "Ground", "Земля", 6f, 1f, Resize.Both, Earth);
        E(BlockType.Platform, Cat.Terrain, "Plank", "Доска", 3.5f, 0.42f, Resize.Width, Wood);
        E(BlockType.Wall,     Cat.Terrain, "Wall", "Стена", 0.6f, 4f, Resize.Height, Stone);
        E(BlockType.OneWay,   Cat.Terrain, "Pass-through plank", "Сквозная доска", 3.5f, 0.35f, Resize.Width, new Color(0.62f, 0.78f, 0.36f));   // T52 N7
        E(BlockType.Crumble,  Cat.Terrain, "Crumble", "Хрупкая", 3f, 0.5f, Resize.Width, Sand);
        E(BlockType.Blink,    Cat.Terrain, "Blink", "Мигалка", 3f, 0.42f, Resize.Width, new Color(0.55f, 0.8f, 1f), 1f, 0f, false,
            new Field("Group (A/B)", "Группа (A/B)", 1, 0f, 1f, 1f), new Field("Bars per state", "Тактов на фазу", 0, 1f, 4f, 1f));
        E(BlockType.Crate,    Cat.Terrain, "Crate", "Ящик", 1.4f, 1.3f, Resize.None, new Color(0.7f, 0.5f, 0.3f));
        // 2 Movers
        E(BlockType.MovingH,  Cat.Movers, "Mover H", "Ездит вбок", 3f, 0.4f, Resize.Width, Cyan, 2f, 3.2f, false,
            new Field("Speed", "Скорость", 0, 0.2f, 10f, 0.2f), new Field("Travel (u)", "Ход (кл.)", 1, 0.5f, 20f, 0.5f));
        E(BlockType.MovingV,  Cat.Movers, "Lift", "Лифт", 3f, 0.4f, Resize.Width, Teal, 2f, 2.2f, false,
            new Field("Speed", "Скорость", 0, 0.2f, 10f, 0.2f), new Field("Travel (u)", "Ход (кл.)", 1, 0.5f, 20f, 0.5f));
        E(BlockType.StepPlat, Cat.Movers, "Step", "Шагалка", 3f, 0.42f, Resize.Width, new Color(0.4f, 0.75f, 0.95f), 4f, 1f, true,
            new Field("Tiles", "Шагов", 0, 1f, 12f, 1f, true), new Field("Tile length", "Длина шага", 1, 0.5f, 4f, 0.5f));
        E(BlockType.Wheel,    Cat.Movers, "Ferris wheel", "Колесо обозрения", 24f, 24f, Resize.Width, new Color(0.9f, 0.3f, 0.3f), 14f, 6f, true,
            new Field("Turn (s)", "Оборот (с)", 0, 6f, 30f, 1f, true), new Field("Cabins", "Кабинок", 1, 3f, 10f, 1f));
        E(BlockType.SpinBlock,Cat.Movers, "Wooden crate", "Деревянный ящик", 2.6f, 2.6f, Resize.Width, new Color(0.62f, 0.44f, 0.26f), 1f, 0f, true);
        E(BlockType.Conveyor, Cat.Movers, "Conveyor", "Конвейер", 8f, 1f, Resize.Width, new Color(0.35f, 0.25f, 0.3f), 2.5f, 0f, true,
            new Field("Belt speed", "Скорость ленты", 0, 0.5f, 6f, 0.5f, true));
        E(BlockType.IceSlide, Cat.Movers, "Ice luge", "Ледяной жёлоб", 10f, 1.4f, Resize.Width, new Color(0.55f, 0.8f, 0.96f), 4f, 0f, true,
            new Field("Push (u/s)", "Толчок (кл./с)", 0, 0.5f, 8f, 0.5f, true));
        E(BlockType.Fan,      Cat.Movers, "Snow blower", "Снегодув", 10f, 4f, Resize.Both, new Color(0.85f, 0.25f, 0.2f), -6f, 0f, true,
            new Field("Push (u/s)", "Толчок (кл./с)", 0, 1f, 10f, 0.5f, true), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 6f, 0.3f));
        E(BlockType.SnapMill, Cat.Movers, "Snap carousel", "Карусель-рывок", 9f, 9f, Resize.Width, new Color(0.9f, 0.3f, 0.3f), -4f, 0f, true,   // T52 N4
            new Field("Beats per snap", "Битов на рывок", 0, 2f, 8f, 1f, true));
        E(BlockType.RotorBar, Cat.Movers, "Rotor beam", "Балка-вертушка", 10f, 0.6f, Resize.Width, new Color(0.86f, 0.2f, 0.2f), 12f, 0f, true,   // T52 N5
            new Field("Beats per turn", "Битов на оборот", 0, 4f, 32f, 1f, true), new Field("Spikes (0/1)", "Шипы (0/1)", 1, 0f, 1f, 1f));
        E(BlockType.TiltBlock,Cat.Movers, "Tilt plank", "Качалка", 5f, 0.6f, Resize.Width, Wood, 8f, 30f, true,   // T52 N6
            new Field("Beats per swing", "Битов на качание", 0, 4f, 24f, 1f, true), new Field("Angle", "Угол", 1, 10f, 45f, 5f));
        E(BlockType.Seesaw,   Cat.Movers, "Seesaw", "Качели", 5.6f, 0.35f, Resize.Width, Wood);
        E(BlockType.Barrier,  Cat.Movers, "Boom", "Шлагбаум", 5f, 0.4f, Resize.Width, new Color(0.9f, 0.3f, 0.3f), 1f, 2.4f, true,
            new Field("Snap every (s)", "Взмах каждые (с)", 1, 1.2f, 8f, 0.6f));
        E(BlockType.Pusher,   Cat.Movers, "Piston", "Поршень", 4f, 1f, Resize.Both, new Color(0.75f, 0.6f, 0.45f), 2.4f, 0f, true,
            new Field("Period (s)", "Период (с)", 0, 1.2f, 8f, 0.6f, true), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 8f, 0.3f));
        // 3 Hazards
        E(BlockType.Kill,     Cat.Hazards, "Spikes", "Шипы", 3f, 0.6f, Resize.Both, Red);
        E(BlockType.Saw,      Cat.Hazards, "Saw", "Пила", 1.3f, 1.3f, Resize.None, new Color(0.85f, 0.15f, 0.25f), 2f, 1.6f, false,
            new Field("Speed", "Скорость", 0, 0.5f, 8f, 0.25f), new Field("Sweep ± (u)", "Размах ± (кл.)", 1, 0f, 12f, 0.5f));
        E(BlockType.SawArm,   Cat.Hazards, "Saw arm", "Пила-рука", 4.6f, 1f, Resize.Width, new Color(0.8f, 0.2f, 0.3f), 1.6f, 2f, true,
            new Field("Turn (rad/s)", "Вращение (рад/с)", 0, 0.4f, 5f, 0.2f, true), new Field("Blades", "Лезвий", 1, 1f, 3f, 1f));
        E(BlockType.SawRail,  Cat.Hazards, "Saw rail", "Пила на рельсе", 9f, 0.3f, Resize.Both, new Color(0.75f, 0.25f, 0.3f), 3.6f, 0f, false,
            new Field("Period (s)", "Период (с)", 0, 1.2f, 8f, 0.6f), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 8f, 0.3f));
        E(BlockType.Windmill, Cat.Hazards, "Windmill", "Мельница", 4.4f, 0.45f, Resize.Width, new Color(0.85f, 0.75f, 0.55f), 1.8f, 2f, true,
            new Field("Turn (rad/s)", "Вращение (рад/с)", 0, 0.4f, 5f, 0.2f, true), new Field("Arms", "Лопастей", 1, 2f, 4f, 1f));
        E(BlockType.Crusher,  Cat.Hazards, "Crusher", "Пресс", 1.6f, 4.5f, Resize.Both, new Color(0.5f, 0.5f, 0.58f), -2.4f, 0f, true,
            new Field("Period (s)", "Период (с)", 0, 1.2f, 8f, 0.6f, true), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 8f, 0.3f));
        E(BlockType.Pendulum, Cat.Hazards, "Log swing", "Бревно", 2.6f, 8.8f, Resize.Both, new Color(0.6f, 0.42f, 0.25f), 2.2f, 0f, false,
            new Field("Period (s)", "Период (с)", 0, 1f, 6f, 0.2f), new Field("Phase (0-1)", "Сдвиг (0-1)", 1, 0f, 0.95f, 0.05f));
        E(BlockType.GiantBell, Cat.Hazards, "Giant bell", "Гигантский колокол", 3.2f, 7f, Resize.Both, new Color(0.25f, 0.45f, 0.38f), 4.8f, 0f, false,   // T6
            new Field("Swing (s)", "Качание (с)", 0, 2.4f, 9.6f, 1.2f), new Field("Phase (0-1)", "Сдвиг (0-1)", 1, 0f, 0.95f, 0.05f));
        E(BlockType.GiantMallet, Cat.Hazards, "Spiked press (wide)", "Шипастый пресс", 5f, 8f, Resize.Both, new Color(0.85f, 0.62f, 0.35f), 4f, 0f, false,   // T6
            new Field("Beats per slam", "Битов на удар", 0, 3f, 8f, 1f), new Field("Phase (beats)", "Сдвиг (биты)", 1, 0f, 7f, 1f));
        E(BlockType.KillBlock, Cat.Hazards, "Kill block (+mover)", "Блок-убийца (+ход)", 2.5f, 3f, Resize.Both, new Color(0.55f, 0.5f, 0.58f), 2.4f, 0f, false,   // KRIS 18:5x (b)
            new Field("Period (s)", "Период (с)", 0, 0.6f, 9.6f, 0.3f), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 9.6f, 0.15f));
        E(BlockType.LaserBeam, Cat.Hazards, "Laser (gate/run/spin)", "Лазер (ворота/ход/вертушка)", 4f, 0.2f, Resize.Both, new Color(1f, 0.2f, 0.4f), 2.4f, 0f, false,   // ORCH 10:0x (f)
            new Field("Period (s)", "Период (с)", 0, 0.6f, 9.6f, 0.3f), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 9.6f, 0.15f));
        E(BlockType.Lava,     Cat.Hazards, "Lava", "Лава", 6f, 3f, Resize.Both, new Color(1f, 0.35f, 0.08f));
        E(BlockType.Geyser,   Cat.Hazards, "Lava geyser", "Лавовый гейзер", 2f, 6f, Resize.Height, new Color(1f, 0.55f, 0.1f), 2.4f, 0f, false,
            new Field("Cycle (s)", "Цикл (с)", 0, 1.2f, 6f, 0.6f), new Field("Phase (s)", "Сдвиг (с)", 1, 0f, 6f, 0.3f));
        E(BlockType.Flood,    Cat.Hazards, "Flood", "Потоп", 8f, 20f, Resize.Both, new Color(0.95f, 0.35f, 0.10f), 1.6f, 0f, false,
            new Field("Rise (u/s)", "Подъём (кл./с)", 0, 0.2f, 6f, 0.2f), new Field("Lava 1 / water 0", "Лава 1 / вода 0", 1, 0f, 1f, 1f));
        E(BlockType.Oni,      Cat.Hazards, "Oni eyes", "Глаза они", 24f, 6f, Resize.Both, new Color(0.6f, 0.2f, 0.5f));
        E(BlockType.Fireworks,Cat.Hazards, "Fireworks", "Салют", 24f, 8f, Resize.Both, new Color(1f, 0.5f, 0.8f), 4f, 3.2f, false,
            new Field("Seed", "Вариант", 0, 0f, 99f, 1f));
        // 4 Travel
        E(BlockType.Bumper,   Cat.Travel, "Taiko bumper", "Барабан-отбойник", 1.8f, 1.8f, Resize.Width, new Color(0.95f, 0.85f, 0.7f));
        E(BlockType.Bounce,   Cat.Travel, "Bounce", "Батут", 2f, 0.3f, Resize.Width, Purple);
        E(BlockType.Speed,    Cat.Travel, "Speed", "Ускорялка", 4f, 0.22f, Resize.Width, Orange);
        E(BlockType.Wind,     Cat.Travel, "Updraft", "Поток вверх", 1.6f, 11f, Resize.Both, Mint, 13f, 3.2f, false,
            new Field("Lift", "Сила", 0, 5f, 30f, 1f));
        E(BlockType.Rope,     Cat.Travel, "Rope", "Канат", 0.3f, 5f, Resize.Height, new Color(0.72f, 0.52f, 0.30f));
        E(BlockType.Zipline,  Cat.Travel, "Zipline", "Тролей", 12f, 5f, Resize.Both, new Color(0.95f, 0.75f, 0.20f), 2f, 3.2f, true);
        E(BlockType.WingGate, Cat.Travel, "Wing gate", "Крылья", 30f, 10f, Resize.Both, new Color(0.55f, 0.85f, 1f));
        E(BlockType.WingPillar,Cat.Travel,"Pillar gap", "Окно в столбе", 1.5f, 4.6f, Resize.Height, new Color(1f, 0.6f, 0.3f));
        E(BlockType.GravFlip, Cat.Travel, "Gravity flip", "Гравитация", 24f, 10f, Resize.Both, new Color(0.6f, 0.5f, 1f));
        // 5 Race
        E(BlockType.Checkpoint, Cat.Race, "Checkpoint", "Чекпоинт", 0.4f, 5f, Resize.Height, Gold);
        E(BlockType.Finish,   Cat.Race, "Finish", "Финиш", 0.5f, 6f, Resize.Height, Green);
        E(BlockType.Sign,     Cat.Race, "Arrow sign", "Знак-стрелка", 2.4f, 1.7f, Resize.Both, new Color(0.95f, 0.85f, 0.65f), 0f, 0.95f, false,   // KRIS 09:26
            new Field("Arrow angle (0 right, 90 up)", "Угол стрелки (0 вправо, 90 вверх)", 0, 0f, 315f, 45f), new Field("Post (u)", "Столбик (кл.)", 1, 0f, 4f, 0.25f));
        E(BlockType.Trapdoor, Cat.Race, "Trapdoor start", "Люк-старт", 24f, 0.5f, Resize.Width, new Color(0.55f, 0.33f, 0.2f));
        E(BlockType.Gate,     Cat.Race, "Start gate", "Ворота старта", 1f, 3.8f, Resize.Height, new Color(0.8f, 0.7f, 0.6f));
        E(BlockType.Coin,     Cat.Race, "Coin", "Монета", 0.8f, 0.8f, Resize.None, new Color(1f, 0.80f, 0.25f));
        E(BlockType.Shield,   Cat.Race, "Shield", "Щит", 1f, 1f, Resize.None, new Color(0.45f, 0.90f, 1f));
        E(BlockType.Boost,    Cat.Race, "Boost", "Рывок", 1f, 1f, Resize.None, new Color(1f, 0.55f, 0.15f));
        E(BlockType.Crown,    Cat.Race, "Crown", "Корона", 1f, 0.9f, Resize.None, Gold, 1f, 3.2f, false,
            new Field("Order", "Порядок", 0, 1f, 8f, 1f));
        // KRIS 15:4x RING / dojo objects
        E(BlockType.Dummy,    Cat.Race, "Training dummy", "Манекен", 1.4f, 2f, Resize.None, new Color(0.9f, 0.76f, 0.44f), 1f, 16f, false,
            new Field("0 roly / 1 light / 2 heavy", "0 неваляшка / 1 лёгкий / 2 тяжёлый", 0, 0f, 2f, 1f), new Field("Ruler (u)", "Линейка (кл.)", 1, 4f, 24f, 1f));
        E(BlockType.Pedestal, Cat.Race, "Weapon pedestal", "Пьедестал оружия", 1f, 1f, Resize.None, new Color(0.55f, 1f, 0.45f), 0f, 1f, false,
            new Field("Class 0-3 (-1 random)", "Класс 0-3 (-1 случайно)", 0, -1f, 3f, 1f), new Field("Respawn (s)", "Возврат (с)", 1, 1f, 9f, 1f));
        E(BlockType.Plate,    Cat.Race, "Exhibit plate", "Табличка", 6f, 1.6f, Resize.Both, new Color(0.98f, 0.78f, 0.3f));
    }

    public static List<Entry> InCat(Cat c) => All.FindAll(e => e.cat == c);
    public static string CatName(Cat c, bool ru)
    {
        switch (c)
        {
            case Cat.Terrain: return ru ? "ЗЕМЛЯ" : "GROUND";
            case Cat.Movers:  return ru ? "ДВИЖ." : "MOVE";
            case Cat.Hazards: return ru ? "ОПАСНО" : "DANGER";
            case Cat.Travel:  return ru ? "ПОЛЁТ" : "TRAVEL";
            default:          return ru ? "ГОНКА" : "RACE";
        }
    }
}
