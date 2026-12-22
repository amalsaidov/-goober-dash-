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

    void Init(int order)
    {
        if (_petal == null) _petal = SakuraPetals.MakePetal();
        _p = new Transform[N]; _r = new SpriteRenderer[N]; _v = new Vector2[N]; _spin = new float[N];
        for (int i = 0; i < N; i++)
        {
            var g = new GameObject("p"); g.transform.SetParent(transform, false);
            var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = _petal; sr.sortingOrder = order;
            sr.color = new Color(1f, Random.Range(0.6f, 0.78f), Random.Range(0.8f, 0.92f), 0.95f);
            g.transform.localScale = Vector3.one * Random.Range(0.16f, 0.26f);
            float a = (i + Random.value * 0.6f) / N * Mathf.PI * 2f;
            _v[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.5f) * Random.Range(1.6f, 2.6f);
            _spin[i] = Random.Range(-360f, 360f);
            _p[i] = g.transform; _r[i] = sr;
        }
    }

    void Update()
    {
        if (_p == null) return;
        float dt = Time.deltaTime; _t += dt;
        float k = _t / LIFE;
        for (int i = 0; i < N; i++)
        {
            _v[i] *= 1f - 3f * dt; _v[i].y -= 1.5f * dt;
            _p[i].localPosition += (Vector3)(_v[i] * dt);
            _p[i].Rotate(0f, 0f, _spin[i] * dt);
            var c = _r[i].color; c.a = Mathf.Clamp01(1f - k) * 0.95f; _r[i].color = c;
        }
        if (_t >= LIFE) Destroy(gameObject);
    }
}
