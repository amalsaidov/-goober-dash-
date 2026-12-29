using UnityEngine;
using UnityEngine.UI;

/// TASKS40 #14 shove feedback (cycle 60). Three things the hit code did not say before:
///  1. HIT vs HURT sound: landing a hit = the bright bonk (as before); being hit = a low thud + body "oof" layer,
///     so the ear tells "I hit" from "I got hit" without looking.
///  2. HURT EDGE: the human is hit → a short red glow on the screen edge the hit came FROM (who hit me / from where),
///     0.35 s, never both sides at once.
///  3. BLOCKED hit: a swing that connects but is eaten by grace (same attacker → victim too soon) or by the
///     "human takes ≤ 2 hits per 1.5 s" cap used to pass through silently → a small white guard ring + a dry tick.
/// ?hitfb=0 = old behaviour (review A/B).
public static class HitFeedback
{
    public static int Blocks, Edges, HurtSounds;
    static int _on = -1;
    public static bool On { get { if (_on < 0) _on = (Application.absoluteURL ?? "").Contains("hitfb=0") ? 0 : 1; return _on == 1; } }
    static bool? _log, _ht;
    public static bool HurtTest => _ht ??= (Application.absoluteURL ?? "").Contains("hurttest=1");
    public static bool Log => _log ??= (Application.absoluteURL ?? "").Contains("atklog=1");

    /// the human was hit (fist, weapon, dash shove): low thud + edge glow from the attacker's side (dir = push direction)
    public static void Hurt(float pushDir, bool big)
    {
        if (!On) return;
        HurtSounds++;
        if (Log) Debug.Log($"[HitFb] HURT dir={pushDir:F0} big={big} edges={Edges + 1}");
        Sfx.PlayPitched("bonk", big ? 1f : 0.75f, big ? 0.72f : 0.84f, 0.05f, 0.04f);
        Sfx.PlayPitched("land", big ? 0.8f : 0.55f, 0.62f, 0.05f, 0.04f);
        Edge.Pulse(pushDir > 0f ? -1 : 1, big ? 0.55f : 0.38f);   // pushed to the right → the hit came from the left
    }

    /// a connecting swing that did nothing (grace / cap): a white guard ring on the victim + dry tick
    public static void Blocked(Vector2 at, int order, string why)
    {
        Blocks++;
        if (Log) Debug.Log($"[HitFb] BLOCK why={why} x={at.x:F1} y={at.y:F1}");
        if (!On) return;
        RacerAttack.Fx.Ring(at, 0.55f, order, new Color(1f, 1f, 1f, 0.85f));
        Sfx.Tick(false, 0.55f);
    }

    /// a screen-edge red glow (left / right), one overlay canvas, under the HUD
    class Edge : MonoBehaviour
    {
        static Edge _i; static Sprite _grad;
        Image _l, _r; float _t0 = -9f, _a; int _side;
        public static void Pulse(int side, float alpha)
        {
            if (_i == null)
            {
                var go = new GameObject("HurtEdge", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                Object.DontDestroyOnLoad(go);
                var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 40;
                var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
                _i = go.AddComponent<Edge>();
                _i._l = _i.Make(go.transform, false); _i._r = _i.Make(go.transform, true);
            }
            Edges++;
            _i._side = side; _i._a = alpha; _i._t0 = Time.unscaledTime;
        }
        Image Make(Transform p, bool right)
        {
            var g = new GameObject(right ? "R" : "L", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)g.transform; rt.SetParent(p, false);
            rt.anchorMin = new Vector2(right ? 1f : 0f, 0f); rt.anchorMax = new Vector2(right ? 1f : 0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);   // right side: pivot on the screen edge + mirrored → grows inwards rt.sizeDelta = new Vector2(150f, 0f); rt.anchoredPosition = Vector2.zero;
            var im = g.GetComponent<Image>(); im.sprite = Grad(); im.raycastTarget = false; im.color = new Color(1f, 0.16f, 0.12f, 0f);
            if (right) rt.localScale = new Vector3(-1f, 1f, 1f);
            return im;
        }
        static Sprite Grad()
        {
            if (_grad != null) return _grad;
            const int W = 64, H = 64; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = 1f - x / (W - 1f), v = Mathf.Sin(Mathf.PI * (y + 0.5f) / H);   // strongest at the edge and mid-height
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, u * u * (0.55f + 0.45f * v)));
            }
            tex.Apply(); _grad = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0f, 0.5f), 100f);
            return _grad;
        }
        void Update()
        {
            float u = (Time.unscaledTime - _t0) / 0.35f;
            float a = u >= 1f || u < 0f ? 0f : _a * (u < 0.15f ? u / 0.15f : 1f - (u - 0.15f) / 0.85f);
            Set(_l, _side < 0 ? a : 0f); Set(_r, _side > 0 ? a : 0f);
        }
        static void Set(Image im, float a) { if (im == null) return; var c = im.color; if (Mathf.Abs(c.a - a) < 0.002f) return; c.a = a; im.color = c; }
    }
}
