using UnityEngine;
using UnityEngine.UI;

namespace CyberDuel
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ScoreStar : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
            mesh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float angle = (90f - i * 36f) * Mathf.Deg2Rad;
                float length = i % 2 == 0 ? radius : radius * 0.45f;
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
                mesh.AddVert(center + offset, color, Vector2.zero);
            }
            for (int i = 0; i < 10; i++) mesh.AddTriangle(0, i + 1, (i + 1) % 10 + 1);
        }
    }
}
