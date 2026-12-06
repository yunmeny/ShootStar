using UnityEngine;
using UnityEngine.UI;

namespace Core.UI
{
    /// <summary>Original vector star chart, drawn directly as UI geometry.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsOrbitGraphic : MaskableGraphic
    {
        protected override void Awake() { base.Awake(); raycastTarget = false; }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 center = new Vector2(280, -220);
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 100; i++)
                {
                    float a = i * Mathf.PI * 2 / 100, b = (i + 1) * Mathf.PI * 2 / 100;
                    float r = 90 + ring * 70;
                    Line(vh, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, 1, new Color(color.r, color.g, color.b, .14f));
                }
            var random = new System.Random(24);
            for (int i = 0; i < 42; i++)
            {
                var p = new Vector2((float)random.NextDouble() * 440, -(float)random.NextDouble() * 980);
                float size = i % 6 == 0 ? 5 : 2;
                Line(vh, p - Vector2.right * size, p + Vector2.right * size, 1, new Color(color.r, color.g, color.b, .45f));
                Line(vh, p - Vector2.up * size, p + Vector2.up * size, 1, new Color(color.r, color.g, color.b, .45f));
            }
        }
        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color tint)
        {
            var n = new Vector2(-(b-a).y, (b-a).x).normalized * width * .5f;
            int start = vh.currentVertCount;
            vh.AddVert(a-n, tint, Vector2.zero); vh.AddVert(a+n, tint, Vector2.zero);
            vh.AddVert(b+n, tint, Vector2.zero); vh.AddVert(b-n, tint, Vector2.zero);
            vh.AddTriangle(start, start+1, start+2); vh.AddTriangle(start, start+2, start+3);
        }
    }
}
