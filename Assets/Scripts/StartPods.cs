using System.Collections.Generic;
using UnityEngine;

/// M22 (Kris 13:26) — race start on small checkered pods. Every racer gets its own little platform in a staggered grid
/// (~4 u apart in X and Y) over the start deck of a map with a StartGate. During GET READY 3-2-1 the feet are fixed
/// (left / right only turns); on GO everybody jumps down into the pen, the gate holds a few more seconds (the crush),
/// then opens. The pods stay as part of the start zone until the map is swapped.
public static class StartPods
{
    public const float POD_W = 1.8f, POD_H = 0.5f, DX = 3.8f, DY = 3.4f;
    static readonly List<GameObject> _pods = new List<GameObject>();

    public static void Clear()
    {
        foreach (var g in _pods) if (g != null) Object.Destroy(g);
        _pods.Clear();
    }

    /// Builds the pods and stands every racer on one (human: front row, nearest the start). Returns false when the
    /// map has no gate / no room (the old start stays).
    public static bool Place(List<RacePlayer> racers, Vector2 start)
    {
        Clear();
        if (racers == null || racers.Count == 0 || !StartGate.Any) return false;
        int gm = LayerMask.GetMask("Ground");
        Physics2D.SyncTransforms();
        // deck under the start
        var down = Physics2D.Raycast(new Vector2(start.x, start.y + 1.5f), Vector2.down, 8f, gm);
        if (down.collider == null) return false;
        float deck = down.point.y;
        // free span between the start-zone walls, measured a pod row up
        float probeY = deck + 3f;
        float L = start.x - 30f, R = start.x + 30f;
        var hl = Physics2D.Raycast(new Vector2(start.x, probeY), Vector2.left, 30f, gm); if (hl.collider != null) L = hl.point.x;
        var hr = Physics2D.Raycast(new Vector2(start.x, probeY), Vector2.right, 30f, gm); if (hr.collider != null) R = hr.point.x;
        L += 1.1f; R -= 1.1f;
        if (R - L < DX) return false;
        int cols = Mathf.FloorToInt((R - L) / DX) + 1;
        float x0 = (L + R) * 0.5f - (cols - 1) * DX * 0.5f;

        var cells = new List<Vector2>();   // pod top centre
        for (int row = 0; row < 12 && cells.Count < racers.Count; row++)
        {
            float top = deck + 2.7f + row * DY;
            bool odd = (row & 1) == 1;
            int n = odd ? cols - 1 : cols;
            for (int c = 0; c < n; c++)
            {
                float x = x0 + c * DX + (odd ? DX * 0.5f : 0f);
                // room for the pod and a standing racer (+ a hop) above it, nothing solid / deadly there
                bool bad = false;
                foreach (var h in Physics2D.OverlapBoxAll(new Vector2(x, top + 1.3f), new Vector2(POD_W + 0.4f, 3.0f), 0f, gm))
                    if (h != null && !h.isTrigger) { bad = true; break; }
                if (bad) continue;
                foreach (var h in Physics2D.OverlapBoxAll(new Vector2(x, top + 0.6f), new Vector2(POD_W + 1f, 2.6f), 0f))
                    if (h != null && (h.GetComponent<KillZone>() != null || h.GetComponentInParent<StartGate>() != null)) { bad = true; break; }
                if (!bad) cells.Add(new Vector2(x, top));
            }
        }
        if (cells.Count == 0) return false;

        var root = GameObject.Find("CustomTrack");
        // human first: front row, the cell nearest the start spot
        var order = new List<RacePlayer>(racers);
        order.Sort((a, b) => a.isHuman != b.isHuman ? (a.isHuman ? -1 : 1) : string.CompareOrdinal(a.name, b.name));
        int hi = 0; float hd = float.MaxValue;
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].y > cells[0].y + 0.1f) break;
            float d = Mathf.Abs(cells[i].x - start.x); if (d < hd) { hd = d; hi = i; }
        }
        if (hi != 0) { var t = cells[0]; cells[0] = cells[hi]; cells[hi] = t; }

        foreach (var c in cells)
        {
            var go = new GameObject("StartPod");
            if (root != null) go.transform.SetParent(root.transform, true);
            go.transform.position = new Vector3(c.x, c.y - POD_H * 0.5f, 0f);
            go.layer = gm != 0 ? Mathf.RoundToInt(Mathf.Log(gm, 2)) : 0;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = PodSprite; sr.sortingOrder = 1;
            var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(POD_W, POD_H);
            _pods.Add(go);
        }
        int placed = 0;
        for (int i = 0; i < order.Count; i++)
        {
            if (i >= cells.Count) break;   // not enough room: the rest keep their deck spot
            var p = order[i]; if (p == null) continue;
            float halfH = 0.7f;
            var col = p.GetComponent<Collider2D>(); if (col != null && col.bounds.extents.y > 0.1f) halfH = col.bounds.extents.y;
            p.PlaceAt(new Vector3(cells[i].x, cells[i].y + halfH + 0.05f, 0f));
            placed++;
        }
        Physics2D.SyncTransforms();
        Debug.Log($"[StartPods] {cells.Count} pods ({cols} cols) span [{L:F1},{R:F1}] deck={deck:F1}, {placed}/{racers.Count} racers placed");
        return true;
    }

    // ── art: small red-lacquer / cream checker slab with a gold rim ──
    static Sprite _spr;
    public static Sprite PodSprite
    {
        get
        {
            if (_spr != null) return _spr;
            const int W = 18, H = 5;
            var t = new Texture2D(W, H) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var red = new Color(0.80f, 0.17f, 0.20f); var cream = new Color(0.98f, 0.92f, 0.80f);
            var gold = new Color(0.98f, 0.78f, 0.30f); var dark = new Color(0.36f, 0.06f, 0.10f);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c;
                if (y == H - 1) c = gold;
                else if (y == 0) c = dark;
                else c = (((x / 2) + ((y - 1) / 2)) & 1) == 0 ? red : cream;
                if ((x == 0 || x == W - 1) && y < H - 1) c = dark;
                t.SetPixel(x, y, c);
            }
            t.Apply();
            _spr = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W / POD_W);
            return _spr;
        }
    }
}
