using UnityEngine;

/// <summary>
/// Draws a faint snap grid behind the level in the editor, using immediate-mode
/// GL lines (no assets required). Lines align to <see cref="snap"/> world units
/// and cover whatever the orthographic camera currently sees, so the grid stays
/// crisp at any zoom. Attach to the editor camera's GameObject.
/// </summary>
[RequireComponent(typeof(Camera))]
public class EditorGrid : MonoBehaviour
{
    public float snap = 0.5f;
    public Color minorColor = new Color(1f, 1f, 1f, 0.06f);
    public Color axisColor  = new Color(0.20f, 0.58f, 1f, 0.35f);
    public bool show = true;

    Camera cam;
    Material mat;

    void Awake()
    {
        cam = GetComponent<Camera>();
        // Built-in colored material — always present, needs no asset.
        var shader = Shader.Find("Hidden/Internal-Colored");
        mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        mat.SetInt("_ZWrite", 0);
    }

    // OnRenderObject (unlike OnPostRender) is still invoked under URP/SRP, so the
    // grid draws in both the built-in pipeline and this project's URP 2D renderer.
    void OnRenderObject()
    {
        if (!show || cam == null || mat == null) return;
        if (Camera.current != cam) return;   // draw only for our editor camera

        float h = cam.orthographicSize;
        float w = h * cam.aspect;
        Vector3 c = cam.transform.position;

        // Step up the grid spacing when zoomed far out so we don't draw 10k lines.
        float step = snap;
        while ((w * 2f) / step > 220f) step *= 2f;

        float left   = Mathf.Floor((c.x - w) / step) * step;
        float right  = c.x + w;
        float bottom = Mathf.Floor((c.y - h) / step) * step;
        float top    = c.y + h;

        GL.PushMatrix();
        mat.SetPass(0);
        GL.Begin(GL.LINES);

        for (float x = left; x <= right; x += step)
        {
            GL.Color(Mathf.Abs(x) < 0.001f ? axisColor : minorColor);
            GL.Vertex3(x, bottom, 0); GL.Vertex3(x, top, 0);
        }
        for (float y = bottom; y <= top; y += step)
        {
            GL.Color(Mathf.Abs(y) < 0.001f ? axisColor : minorColor);
            GL.Vertex3(left, y, 0); GL.Vertex3(right, y, 0);
        }

        GL.End();
        GL.PopMatrix();
    }
}
