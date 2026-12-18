using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Offscreen screenshots of a hand map (edit mode, no play): builds the level, puts the zone backdrop
/// behind each shot and renders an orthographic camera to PNG. Env SHOTS="map:x,y;map:x,y;..." , SHOTDIR.
public static class ShotTest
{
    public static void Shoot()
    {
        string spec = System.Environment.GetEnvironmentVariable("SHOTS") ?? "caverns:78,66";
        string dir = System.Environment.GetEnvironmentVariable("SHOTDIR") ?? "/tmp/shots";
        System.IO.Directory.CreateDirectory(dir);
        string loaded = null; int n = 0;
        foreach (var item in spec.Split(';'))
        {
            var parts = item.Split(':'); if (parts.Length < 2) continue;
            string map = parts[0]; var xy = parts[1].Split(',');
            float x = float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), y = float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture);
            float size = xy.Length > 2 ? float.Parse(xy[2], System.Globalization.CultureInfo.InvariantCulture) : 6.5f;
            if (loaded != map)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var ta = Resources.Load<TextAsset>("Maps/" + map);
                var lv = JsonUtility.FromJson<LevelData>(ta.text);
                RuntimeLevelBuilder.Build(lv, true, "CustomTrack");
                foreach (var bd in Object.FindObjectsByType<CameraBackdrop>(FindObjectsSortMode.None)) bd.gameObject.SetActive(false);
                loaded = map;
            }
            var camGo = new GameObject("ShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = size;
            cam.transform.position = new Vector3(x, y, -10f);
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.12f); cam.clearFlags = CameraClearFlags.SolidColor;
            int W = 1280, H = 720;
            // zone backdrop
            GameObject bg = null;
            string file = null;
            if (RuntimeLevelBuilder.CurrentZones != null)
                foreach (var z in RuntimeLevelBuilder.CurrentZones)
                    if (x >= z.x0 && x <= z.x1 && y >= z.y0 && y <= z.y1) { file = Bg(z.theme); break; }
            var tex = Resources.Load<Texture2D>("Backgrounds/" + (file ?? "night_town_pot"));
            if (tex != null)
            {
                bg = new GameObject("bg");
                var sr = bg.AddComponent<SpriteRenderer>();
                sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sr.sortingOrder = -50; if (file != null) sr.color = new Color(0.72f, 0.72f, 0.78f);
                float h = size * 2f, w = h * W / H; Vector2 b = sr.sprite.bounds.size;
                float s = Mathf.Max(w / b.x, h / b.y) * 1.05f;
                bg.transform.localScale = new Vector3(s, s, 1); bg.transform.position = new Vector3(x, y, 9f);
            }
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt; cam.Render(); cam.Render();   // first render after a scene build comes out half-drawn
            RenderTexture.active = rt;
            var outT = new Texture2D(W, H, TextureFormat.RGB24, false); outT.ReadPixels(new Rect(0, 0, W, H), 0, 0); outT.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"shot{n++}_{map}_{x}_{y}.png"), outT.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo); if (bg) Object.DestroyImmediate(bg);
        }
        Debug.Log("[SHOT] done " + n);
    }
    static string Bg(string t)
    {
        switch (t) { case "ice": return "zone_ice"; case "crimson": return "zone_crimson"; case "grotto": case "bamboo": return "zone_grotto";
            case "mine": case "cellar": case "cave": return "zone_mine"; case "sakura": return "zone_sakura"; }
        return null;
    }
}
