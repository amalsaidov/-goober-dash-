using System.Collections.Generic;
using UnityEngine;

/// Builds "solid mass with carved corridors" levels: a stack of corridors (floors) that run
/// alternately right / left, joined by wall-jump shafts at the ends — a zig-zag snake you climb
/// through. Each corridor gets its own challenge mix (pits with spikes, steps, floor/ceiling
/// spikes, low ceilings, ropes over open pits). Everything outside the corridors is solid rock,
/// so walls, floors and ceilings frame the path.
///
/// Geometry per floor j (y_j = floor top): corridor air y_j .. y_j + HC, then a rock slab of
/// thickness T up to y_{j+1}. A shaft at the corridor's end (3 wide) climbs to the next floor:
/// inner wall hangs from the slab down to y_j + 2.1 (you walk in under it), outer wall is the
/// level's boundary. NavGraph turns each shaft into a wall-jump "chimney" edge.
public static class CaveGen
{
    public class Spec
    {
        public string name, theme = "night";
        public int seed = 1, floors = 4;
        public float length = 48f;           // corridor length (inner)
        public float hc = 5f;                // corridor height
        public string[] mixes;               // per floor: comma list of features
    }

    const float T = 4f, SW = 3f, WW = 0.55f;   // slab thickness, shaft width, wall thickness

    class Slab { public float[] top, bot; }   // per 1-unit column; NaN = hole

    public static LevelData Generate(Spec s)
    {
        var rng = new System.Random(s.seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int I(int a, int b) => rng.Next(a, b + 1);

        var L = new LevelData { name = s.name, author = "Built-in", theme = s.theme };
        int N = Mathf.RoundToInt(s.length) + (int)SW * 2 + 2;   // columns 0..N-1, x = column left edge
        float S = s.hc + T;
        float Y(int j) => j * S;                                // floor top of corridor j

        // slab j sits between corridor j-1 (below) and j; slab 0 is the base
        var slabs = new Slab[s.floors + 1];
        for (int j = 0; j <= s.floors; j++)
        {
            var sl = new Slab { top = new float[N], bot = new float[N] };
            for (int x = 0; x < N; x++)
            {
                sl.top[x] = j < s.floors ? Y(j) : Y(j - 1) + s.hc + 6f;   // last one = roof
                sl.bot[x] = j == 0 ? -6f : Y(j - 1) + s.hc;
            }
            slabs[j] = sl;
        }
        // shaft holes: corridor j (j < floors-1) climbs at its far end through slab j+1
        for (int j = 0; j < s.floors - 1; j++)
        {
            bool right = j % 2 == 0;
            var sl = slabs[j + 1];
            for (int k = 0; k < (int)SW + 1; k++)
            {
                int x = right ? N - 1 - k : k;
                sl.top[x] = float.NaN; sl.bot[x] = float.NaN;
            }
        }

        var extra = new List<BlockData>();
        // features per corridor
        for (int j = 0; j < s.floors; j++)
        {
            bool right = j % 2 == 0;
            var fl = slabs[j]; var ce = slabs[j + 1];
            string[] mix = s.mixes != null && s.mixes.Length > 0 ? s.mixes[j % s.mixes.Length].Split(',') : new[] { "pits", "spikes" };
            int x0 = (int)SW + 3, x1 = N - (int)SW - 5;    // keep shaft areas clear
            int cur = right ? x0 : x1;
            int guard = 0;
            while (guard++ < 40)
            {
                string f = mix[rng.Next(mix.Length)].Trim();
                int w;
                int a = right ? cur : cur;   // feature occupies [a, a+w) going right, or (a-w, a] going left
                switch (f)
                {
                    case "pits":      w = I(2, 4); break;
                    case "steps":     w = I(4, 7); break;
                    case "spikes":    w = I(1, 2); break;
                    case "ceilspikes":w = I(3, 5); break;
                    case "low":       w = I(4, 7); break;
                    case "rope":      w = I(4, 4); break;
                    case "pillars":   w = I(6, 9); break;
                    default:          w = 3; break;
                }
                int lo = right ? cur : cur - w + 1, hi = lo + w - 1;
                if (lo < x0 || hi > x1) break;
                float fy = Y(j);
                switch (f)
                {
                    case "pits":   // floor drops 1.5 with spikes at the bottom
                        for (int x = lo; x <= hi; x++) fl.top[x] = fy - 1.5f;
                        extra.Add(new BlockData(BlockType.Kill, (lo + hi + 1) / 2f, fy - 1.5f + 0.3f, w - 0.2f, 0.6f));
                        break;
                    case "steps":  // a raised block to hop over
                        float h = R(1f, 1.8f);
                        for (int x = lo + 1; x <= hi - 1; x++) fl.top[x] = fy + h;
                        break;
                    case "spikes":
                        extra.Add(new BlockData(BlockType.Kill, (lo + hi + 1) / 2f, fy + 0.3f, w - 0.3f, 0.6f));
                        break;
                    case "ceilspikes":   // don't jump here
                        extra.Add(new BlockData(BlockType.Kill, (lo + hi + 1) / 2f, fy + s.hc - 0.3f, w, 0.6f));
                        break;
                    case "low":          // ceiling comes down: no double jumps
                        for (int x = lo; x <= hi; x++) ce.bot[x] = fy + 3.0f;
                        break;
                    case "rope":         // wide spiky pit + rope above it
                        for (int x = lo; x <= hi; x++) fl.top[x] = fy - 2f;
                        extra.Add(new BlockData(BlockType.Kill, (lo + hi + 1) / 2f, fy - 2f + 0.3f, w - 0.2f, 0.6f));
                        extra.Add(new BlockData(BlockType.Rope, (lo + hi + 1) / 2f, fy + s.hc - 0.2f - 1.6f, 0.3f, 3.2f));
                        break;
                    case "pillars":      // spiky floor with stepping posts
                        for (int x = lo; x <= hi; x++) fl.top[x] = fy - 1.5f;
                        extra.Add(new BlockData(BlockType.Kill, (lo + hi + 1) / 2f, fy - 1.5f + 0.3f, w - 0.2f, 0.6f));
                        for (int x = lo + 2; x <= hi - 1; x += 3) fl.top[x] = fy;   // 1-wide posts
                        break;
                }
                cur = right ? hi + I(3, 6) : lo - I(3, 6);
            }
            // checkpoint at the start of each corridor (after the shaft)
            float cpx = right ? SW + 2.5f : N - SW - 2.5f;
            if (j > 0) extra.Add(new BlockData(BlockType.Checkpoint, cpx, Y(j) + 2.5f, 0.4f, 4.5f));
        }

        // emit slabs as merged Ground blocks
        foreach (var sl in slabs)
        {
            int x = 0;
            while (x < N)
            {
                if (float.IsNaN(sl.top[x])) { x++; continue; }
                int e = x;
                while (e + 1 < N && !float.IsNaN(sl.top[e + 1]) && sl.top[e + 1] == sl.top[x] && sl.bot[e + 1] == sl.bot[x]) e++;
                float t = sl.top[x], b = sl.bot[x];
                if (t - b > 0.05f) L.blocks.Add(new BlockData(BlockType.Ground, (x + e + 1) / 2f, (t + b) / 2f, e - x + 1, t - b));
                x = e + 1;
            }
        }
        // shaft inner walls (hang from the slab down to 2.1 above the floor)
        for (int j = 0; j < s.floors - 1; j++)
        {
            bool right = j % 2 == 0;
            float innerX = right ? N - SW - 1 - WW / 2f : SW + 1 + WW / 2f;
            float yb = Y(j) + 2.1f, yt = Y(j + 1);
            L.blocks.Add(new BlockData(BlockType.Wall, innerX, (yb + yt) / 2f, WW, yt - yb));
        }
        // outer boundary walls (full height) — the shafts' far walls
        float top = Y(s.floors - 1) + s.hc + 6f;
        L.blocks.Add(new BlockData(BlockType.Wall, -WW / 2f, (top - 6f) / 2f, WW, top + 6f));
        L.blocks.Add(new BlockData(BlockType.Wall, N + WW / 2f, (top - 6f) / 2f, WW, top + 6f));
        L.blocks.AddRange(extra);

        // start bottom-left, finish at the end of the last corridor
        L.startX = 2.5f; L.startY = 1.0f;
        bool lastRight = (s.floors - 1) % 2 == 0;
        float fx = lastRight ? N - 2.5f : 2.5f;
        L.blocks.Add(new BlockData(BlockType.Finish, fx, Y(s.floors - 1) + s.hc / 2f, 0.5f, s.hc));
        return L;
    }

    /// The candidate set shown to Kris for review.
    public static List<Spec> Candidates() => new List<Spec>
    {
        new Spec { name = "A Lantern Caves", seed = 11, floors = 4, length = 46, hc = 5f, theme = "night",
                   mixes = new[] { "pits,steps,spikes", "spikes,low,pits", "ceilspikes,pits,steps", "rope,pits,spikes" } },
        new Spec { name = "B Koi Grotto",    seed = 22, floors = 3, length = 64, hc = 5.5f, theme = "mist",
                   mixes = new[] { "rope,pits,steps", "pillars,spikes", "rope,low,pits" } },
        new Spec { name = "C Temple Spire",  seed = 33, floors = 6, length = 30, hc = 5f, theme = "dawn",
                   mixes = new[] { "pits,steps", "spikes,pits", "low,spikes", "pits,ceilspikes", "steps,spikes", "pillars" } },
        new Spec { name = "D Oni Mines",     seed = 44, floors = 5, length = 40, hc = 4.6f, theme = "oni",
                   mixes = new[] { "spikes,pits,low", "pillars,ceilspikes", "pits,spikes,steps", "low,spikes,pits", "pillars,rope" } },
        new Spec { name = "E Sunset Maze",   seed = 55, floors = 4, length = 54, hc = 5f, theme = "sunset",
                   mixes = new[] { "steps,pits,steps", "rope,spikes", "pillars,low", "pits,ceilspikes,spikes" } },
    };
}
