using UnityEngine;
using UnityEngine.UI;

/// Live2D-style puppet for a single 2D hero image: the texture is drawn on a grid mesh and
/// deformed per body region (feet pinned). Driven by MenuHero each frame.
/// Rig (neck height/x) is found AUTOMATICALLY from the silhouette (AutoRig), so any hero works.
/// The same math is previewed offline by ~/goober-diag/puppet/sim.py — keep them in sync.
public class HeroPuppet : RawImage
{
    [System.NonSerialized] public float breath, sway, tilt, yaw, nod, hair;
    public float neckV = 0.80f;      // 0 = feet, 1 = top of hair
    public float neckU = 0.50f;      // neck x (0..1)
    const int GX = 14, GY = 40;

    static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    /// Neck = bottom of the narrowest band in the upper 12–40% (head→shoulders), from the alpha.
    public static bool AutoRig(Texture2D tex, out float nV, out float nU)
    {
        nV = 0.80f; nU = 0.5f;
        if (tex == null || !tex.isReadable) return false;
        var px = tex.GetPixels32(); int W = tex.width, H = tex.height;
        var width = new float[H]; var cx = new float[H];
        for (int r = 0; r < H; r++)            // r = row from TOP
        {
            int y = H - 1 - r, mn = -1, mx = -1; long sum = 0; int n = 0;
            for (int x = 0; x < W; x++) if (px[y * W + x].a > 40) { if (mn < 0) mn = x; mx = x; sum += x; n++; }
            width[r] = mn < 0 ? 0 : mx - mn + 1; cx[r] = n > 0 ? (float)sum / n : W * 0.5f;
        }
        var k = new float[H];
        for (int r = 0; r < H; r++) { float s = 0; int c = 0; for (int d = -3; d <= 3; d++) { int q = r + d; if (q >= 0 && q < H) { s += width[q]; c++; } } k[r] = s / c; }
        int lo = (int)(H * 0.12f), hi = (int)(H * 0.40f), best = lo;
        for (int r = lo; r < hi; r++) if (k[r] < k[best]) best = r;
        float m = k[best]; int j = best, lim = Mathf.Min(H - 1, best + (int)(H * 0.08f));
        while (j + 1 < lim && k[j + 1] <= m * 1.30f) j++;
        nV = 1f - (float)j / H; nU = cx[j] / W;
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (texture == null) return;
        Rect r = GetPixelAdjustedRect();
        float W = r.width, H = r.height;
        var uv = uvRect;
        Color32 c = color;
        float a = tilt * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
        float sy = Mathf.Sign(yaw + 1e-6f);

        for (int j = 0; j <= GY; j++)
        {
            float v = (float)j / GY;
            for (int i = 0; i <= GX; i++)
            {
                float u = (float)i / GX;
                float x = u * W, y = v * H, dx = 0f, dy = 0f;

                float body = SS(0.02f, 0.6f, v);
                dx += sway * W * 0.05f * body * v;                                  // lean around the feet
                float chest = Mathf.Exp(-Mathf.Pow((v - (neckV - 0.14f)) / 0.10f, 2f));
                dx += (u - neckU) * W * 0.06f * breath * chest;                    // ribcage widens
                dy += breath * H * 0.012f * SS(neckV - 0.32f, neckV - 0.04f, v);   // shoulders rise

                float head = SS(neckV - 0.025f, neckV + 0.035f, v);
                if (head > 0f)
                {
                    float hx = x - neckU * W, hy = y - neckV * H;
                    float hy2 = hy * (1f - nod * 0.10f) - nod * H * 0.012f;
                    float hx2 = hx + yaw * W * 0.09f * (0.35f + 0.65f * Mathf.Clamp(hy / (H * (1f - neckV) + 1e-3f), 0f, 1.2f));
                    hx2 *= 1f - Mathf.Abs(yaw) * 0.10f * (0.5f + (u - neckU) * sy);
                    float rx = hx2 * cs - hy2 * sn, ry = hx2 * sn + hy2 * cs;
                    dx += head * (rx - hx); dy += head * (ry - hy);
                    float tip = SS(0.93f, 1f, v) + SS(0.25f, 0f, Mathf.Min(u, 1f - u)) * SS(neckV + 0.04f, 0.97f, v) * 0.6f;
                    dx += hair * W * 0.045f * tip * head;
                }
                vh.AddVert(new Vector3(r.x + x + dx, r.y + y + dy), c, new Vector2(uv.x + u * uv.width, uv.y + v * uv.height));
            }
        }
        int row = GX + 1;
        for (int j = 0; j < GY; j++)
            for (int i = 0; i < GX; i++)
            {
                int q = j * row + i;
                vh.AddTriangle(q, q + row, q + row + 1);
                vh.AddTriangle(q, q + row + 1, q + 1);
            }
    }
}
