using UnityEngine;

/// B4 lobby: a small burst of sakura petals where a racer pops in ("X joined"). Self-destroys after ~0.8 s.
public class JoinPuff : MonoBehaviour
{
    static Sprite _petal;
    const int N = 12; const float LIFE = 1.0f;
    Transform[] _p; SpriteRenderer[] _r; Vector2[] _v; float[] _spin; float _t;

    public static void At(Vector3 pos, int sortingOrder)
    {
        var go = new GameObject("JoinPuff"); go.transform.position = pos;
        go.AddComponent<JoinPuff>().Init(sortingOrder);
    }

    /// A6 super-jump: ~10 petals thrown up and BACK (backDir = -1 left / +1 right), shorter life (0.5 s).
    public static void Burst(Vector3 pos, int sortingOrder, float backDir)
    {
        var go = new GameObject("SuperJumpPuff"); go.transform.position = pos;
        var p = go.AddComponent<JoinPuff>(); p._n = 12; p._life = 0.6f; p._back = backDir; p.Init(sortingOrder);
    }
    int _n = N; float _life = LIFE, _back;

    void Init(int order)
    {
        int cnt = _n;
        if (_petal == null) _petal = SakuraPetals.MakePetal();
        _p = new Transform[cnt]; _r = new SpriteRenderer[cnt]; _v = new Vector2[cnt]; _spin = new float[cnt];
        for (int i = 0; i < cnt; i++)
        {
            var g = new GameObject("p"); g.transform.SetParent(transform, false);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = _petal; sr.sortingOrder = order;
            sr.color = new Color(1f, Random.Range(0.6f, 0.78f), Random.Range(0.8f, 0.92f), 0.95f);
            g.transform.localScale = Vector3.one * (_back != 0f ? Random.Range(0.3f, 0.45f) : Random.Range(0.16f, 0.26f));
            if (_back != 0f) sr.color = new Color(1f, Random.Range(0.55f, 0.75f), Random.Range(0.75f, 0.9f), 1f);
            if (_back != 0f)
            {   // fan behind and above the feet, faster so it reads in half a second
                float a2 = Mathf.Deg2Rad * Mathf.Lerp(15f, 100f, (i + Random.value) / cnt);
                _v[i] = new Vector2(_back * Mathf.Cos(a2), Mathf.Sin(a2)) * Random.Range(3.5f, 6.5f);
            }
            else
            {
                float a = (i + Random.value * 0.6f) / cnt * Mathf.PI * 2f;
                _v[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.5f) * Random.Range(1.6f, 2.6f);
            }
            _spin[i] = Random.Range(-360f, 360f);
            _p[i] = g.transform; _r[i] = sr;
        }
    }

    void Update()
    {
        if (_p == null) return;
        float dt = Time.deltaTime; _t += dt;
        float k = _t / _life;
        for (int i = 0; i < _p.Length; i++)
        {
            _v[i] *= 1f - 3f * dt; _v[i].y -= 1.5f * dt;
            _p[i].localPosition += (Vector3)(_v[i] * dt);
            _p[i].Rotate(0f, 0f, _spin[i] * dt);
            var c = _r[i].color; c.a = Mathf.Clamp01(1f - k) * 0.95f; _r[i].color = c;
        }
        if (_t >= _life) Destroy(gameObject);
    }
}
