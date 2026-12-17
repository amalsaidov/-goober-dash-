using UnityEngine;
using UnityEngine.UI;

/// Live2D-style puppet for a single 2D hero image: the texture is drawn on a grid mesh and
/// deformed per body region (feet pinned). Driven by MenuHero each frame.
///   breath  0..1   chest expands, shoulders rise
///   sway    -1..1  weight shift / lean pivoting at the feet
///   tilt    deg    head roll around the neck
///   yaw     -1..1  head turn (shift + skew of the head block)
///   nod     -1..1  head pitch (down +)
///   hair    -1..1  secondary lag on the hair tips
public class HeroPuppet : RawImage
{
    [System.NonSerialized] public float breath, sway, tilt, yaw, nod, hair;
    public float neckV = 0.79f;      // normalized height of the neck (0 = feet, 1 = top of hair)
    const int GX = 12, GY = 36;

    static float SS(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (texture == null) return;
        Rect r = GetPixelAdjustedRect();
        float W = r.width, H = r.height;
        var uv = uvRect;
        Color32 c = color;
        Vector2 neck = new Vector2(r.x + W * 0.5f, r.y + H * neckV);
        float tiltRad = tilt * Mathf.Deg2Rad;
        float cs = Mathf.Cos(tiltRad), sn = Mathf.Sin(tiltRad);

        for (int j = 0; j <= GY; j++)
        {
            float v = (float)j / GY;
            for (int i = 0; i <= GX; i++)
            {
                float u = (float)i / GX;
                float x = r.x + u * W, y = r.y + v * H;

                // body: lean around the feet (pinned at v=0)
                float body = SS(0.02f, 0.55f, v);
                x += sway * W * 0.035f * body * v;

                // breathing: chest widens, shoulders/head rise slightly
                float chest = Mathf.Exp(-Mathf.Pow((v - (neckV - 0.15f)) / 0.11f, 2f));
                x += (u - 0.5f) * W * 0.045f * breath * chest;
                y += breath * H * 0.007f * SS(neckV - 0.32f, neckV - 0.05f, v);

                // head block (above neck), rotated around the neck pivot
                float head = SS(neckV - 0.03f, neckV + 0.04f, v);
                if (head > 0f)
                {
                    float hx = x - neck.x, hy = y - neck.y;
                    // pitch: compress toward neck + drop
                    hy *= 1f - nod * 0.06f;
                    hy -= nod * H * 0.008f;
                    // yaw: shift and skew (far side narrows)
                    hx += yaw * W * 0.06f * (0.4f + 0.6f * (hy / (H * (1f - neckV) + 1e-3f)));
                    hx *= 1f - Mathf.Abs(yaw) * 0.05f * (0.5f + (u - 0.5f) * Mathf.Sign(yaw));
                    float rx = hx * cs - hy * sn, ry = hx * sn + hy * cs;
                    x = Mathf.Lerp(x, neck.x + rx + sway * W * 0.035f * body * v * 0.3f, head);
                    y = Mathf.Lerp(y, neck.y + ry, head);
                    // hair tips: secondary motion
                    float tip = SS(0.90f, 1f, v) + SS(0.30f, 0f, Mathf.Min(u, 1f - u)) * SS(neckV + 0.05f, 0.95f, v) * 0.5f;
                    x += hair * W * 0.025f * tip;
                }

                vh.AddVert(new Vector3(x, y), c, new Vector2(uv.x + u * uv.width, uv.y + v * uv.height));
            }
        }
        int row = GX + 1;
        for (int j = 0; j < GY; j++)
            for (int i = 0; i < GX; i++)
            {
                int a = j * row + i;
                vh.AddTriangle(a, a + row, a + row + 1);
                vh.AddTriangle(a, a + row + 1, a + 1);
            }
    }
}
