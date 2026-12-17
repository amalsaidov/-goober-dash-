using System.Collections.Generic;
using UnityEngine;

/// Route map for bots, built from whatever level geometry is in the scene (built-in track or any
/// community map). Every solid top surface is a node; edges are moves a racer can physically make
/// (walk across, run-off drop, jump, jump + double jump), checked with the real jump arc.
/// Dijkstra from the finish gives every surface its best next move → bots find their way on ANY map.
public class NavGraph
{
    public class Surface { public int id; public float x0, x1, y; public Collider2D col; public bool goal; public float cost = float.MaxValue; public Edge best; }
    public class Edge
    {
        public Surface from, to;
        public float takeoffX;     // where to leave the surface
        public int dir;            // +1 right, -1 left
        public int kind;           // 0 walk/drop, 1 jump, 2 jump + double jump
        public float landX;        // aim point on the target surface
        public float time;         // flight time
    }

    public readonly List<Surface> surfaces = new List<Surface>();
    public float finishX, finishY0, finishY1;
    public static NavGraph Current;

    // physics model (matches AIPlayer)
    public float runSpeed = 7f, jumpV = 14f, airJumpV = 14f * 0.88f, gravity = 9.81f * 3.6f, halfH = 0.69f, halfW = 0.44f;

    int _groundMask;

    public static NavGraph Build(float runSpeed, float gravity)
    {
        var g = new NavGraph { runSpeed = runSpeed, gravity = gravity };
        g.DoBuild();
        Current = g;
        return g;
    }

    void DoBuild()
    {
        _groundMask = LayerMask.GetMask("Ground");
        var fin = Object.FindAnyObjectByType<FinishLine>();
        if (fin != null)
        {
            var b = fin.GetComponent<Collider2D>() != null ? fin.GetComponent<Collider2D>().bounds : new Bounds(fin.transform.position, Vector3.one);
            finishX = b.center.x; finishY0 = b.min.y; finishY1 = b.max.y;
        }

        foreach (var c in Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            if (((1 << c.gameObject.layer) & _groundMask) == 0) continue;
            if (c.GetComponentInParent<RacePlayer>() != null) continue;
            var bb = c.bounds;
            if (bb.size.x < 0.6f) continue;                         // too thin to stand on
            var s = new Surface { id = surfaces.Count, x0 = bb.min.x + halfW * 0.6f, x1 = bb.max.x - halfW * 0.6f, y = bb.max.y, col = c };
            // something solid sitting right on top? (stacked blocks) → not a standable surface
            if (Physics2D.OverlapBox(new Vector2(bb.center.x, bb.max.y + halfH), new Vector2(bb.size.x * 0.9f, halfH * 1.6f), 0f, _groundMask) is Collider2D o && o != c) continue;
            s.goal = fin != null && finishX >= bb.min.x - 1.5f && finishX <= bb.max.x + 1.5f && s.y <= finishY1 + 0.5f && s.y >= finishY0 - 3f;
            surfaces.Add(s);
        }

        var edges = new List<Edge>();
        foreach (var a in surfaces)
            foreach (var b in surfaces)
                if (a != b) TryLink(a, b, edges);

        // Dijkstra backwards from goal surfaces
        foreach (var s in surfaces) if (s.goal) s.cost = 0f;
        var open = new List<Surface>(surfaces);
        while (open.Count > 0)
        {
            open.Sort((p, q) => p.cost.CompareTo(q.cost));
            var cur = open[0]; open.RemoveAt(0);
            if (cur.cost == float.MaxValue) break;
            foreach (var e in edges)
            {
                if (e.to != cur) continue;
                float run = Mathf.Abs(e.takeoffX - (e.from.x0 + e.from.x1) * 0.5f) / runSpeed;
                float c = cur.cost + e.time + run * 0.5f + (e.kind == 2 ? 0.25f : 0f) + Mathf.Abs(e.landX - (cur.goal ? finishX : (cur.x0 + cur.x1) * 0.5f)) / runSpeed * 0.5f;
                if (c < e.from.cost) { e.from.cost = c; e.from.best = e; }
            }
        }
        int reach = 0; foreach (var s in surfaces) if (s.cost < float.MaxValue) reach++;
        Debug.Log($"[NavGraph] surfaces={surfaces.Count} edges={edges.Count} reachable={reach}");
    }

    void TryLink(Surface a, Surface b, List<Edge> edges)
    {
        int dir = (b.x0 + b.x1) * 0.5f > (a.x0 + a.x1) * 0.5f ? 1 : -1;
        // neighbouring blocks at the same height → just walk across
        if (Mathf.Abs(a.y - b.y) < 0.3f)
        {
            float gap = dir > 0 ? b.x0 - a.x1 : a.x0 - b.x1;
            if (gap < 1.2f && gap > -0.5f)
            { edges.Add(new Edge { from = a, to = b, takeoffX = dir > 0 ? a.x1 : a.x0, dir = dir, kind = 0, landX = dir > 0 ? b.x0 + 0.3f : b.x1 - 0.3f, time = Mathf.Max(gap, 0f) / runSpeed }); return; }
        }
        // overlapping horizontally & b higher → can jump straight up onto it from under its edge
        for (int kind = 0; kind <= 2; kind++)
        {
            Edge bestE = null; float bestT = float.MaxValue;
            // try takeoff points along a
            for (float tx = a.x0; tx <= a.x1 + 0.01f; tx += Mathf.Max(0.5f, (a.x1 - a.x0) / 12f))
            {
                float edgeX = dir > 0 ? a.x1 : a.x0;
                if (kind == 0 && Mathf.Abs(tx - edgeX) > 0.01f) continue;   // drops leave from the edge
                if (Flight(a, b, tx, dir, kind, out float t, out float lx) && t < bestT) { bestT = t; bestE = new Edge { from = a, to = b, takeoffX = tx, dir = dir, kind = kind, landX = lx, time = t }; }
            }
            if (bestE != null) { edges.Add(bestE); return; }   // simplest working move only
        }
    }

    // Simulate the arc (with full air control toward the target) and see if we land on b.
    bool Flight(Surface a, Surface b, float tx, int dir, int kind, out float time, out float landX)
    {
        time = 0; landX = 0;
        float x = tx, y = a.y + halfH, vy = kind == 0 ? 0f : jumpV;
        bool usedAir = kind < 2;
        float targetX = Mathf.Clamp(tx + dir * 3f, b.x0, b.x1);
        const float dt = 1f / 30f;
        Vector2 prev = new Vector2(x, y);
        for (int i = 0; i < 90; i++)
        {
            float tgt = Mathf.Clamp(x, b.x0 + 0.2f, b.x1 - 0.2f);
            float vx = Mathf.Abs(tgt - x) < 0.05f ? 0f : Mathf.Sign(tgt - x) * runSpeed;
            if (!usedAir && vy < 1.5f) { vy = airJumpV; usedAir = true; }
            vy -= gravity * dt; vy = Mathf.Max(vy, -24f);
            x += vx * dt; y += vy * dt; time += dt;
            // hit something solid on the way (head bump / wall)?
            var hit = Physics2D.OverlapBox(new Vector2(x, y), new Vector2(halfW * 1.6f, halfH * 1.6f), 0f, _groundMask);
            if (hit != null && hit != a.col && hit != b.col) return false;
            if (vy <= 0f && y - halfH <= b.y + 0.05f && prev.y - halfH >= b.y - 0.05f)
            {
                if (x >= b.x0 - 0.1f && x <= b.x1 + 0.1f) { landX = Mathf.Clamp(x, b.x0, b.x1); return true; }
                return false;
            }
            if (y < Mathf.Min(a.y, b.y) - 2f) return false;
            prev = new Vector2(x, y);
        }
        return false;
    }

    public Surface SurfaceAt(Vector2 feet)
    {
        Surface best = null; float bd = 0.35f;
        foreach (var s in surfaces)
        {
            if (feet.x < s.x0 - 0.5f || feet.x > s.x1 + 0.5f) continue;
            float d = Mathf.Abs(feet.y - s.y);
            if (d < bd) { bd = d; best = s; }
        }
        return best;
    }
}
