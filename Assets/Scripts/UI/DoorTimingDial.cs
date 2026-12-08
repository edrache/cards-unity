using UnityEngine;
using UnityEngine.UI;

namespace OsrDungeon
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DoorTimingDial : MaskableGraphic
    {
        private const float Sweep = 300f;
        private const float StartAngle = -Sweep / 2f;

        [SerializeField] private Color trackColor = new Color32(102, 91, 83, 255);
        [SerializeField] private Color targetColor = new Color32(242, 172, 82, 255);
        [SerializeField] private Color outlineColor = new Color32(14, 11, 16, 255);

        private float windowStart;
        private float windowEnd;
        private float progress;

        public void SetTiming(float start, float end, float position)
        {
            windowStart = start;
            windowEnd = end;
            progress = position;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Rect rect = GetPixelAdjustedRect();
            float radius = Mathf.Min(rect.width, rect.height) * 0.39f;

            AddArc(vertices, rect.center, radius, 0.24f, 0f, 1f, outlineColor);
            AddArc(vertices, rect.center, radius, 0.12f, 0f, 1f, trackColor);
            AddArc(vertices, rect.center, radius, 0.19f, windowStart, windowEnd, targetColor);

            Vector2 marker = rect.center + GetDirection(progress) * radius;
            AddDisc(vertices, marker, radius * 0.16f, outlineColor);
            AddDisc(vertices, marker, radius * 0.10f, color);
        }

        private static void AddArc(VertexHelper vertices, Vector2 center, float radius, float width,
            float start, float end, Color color)
        {
            int segments = Mathf.Max(1, Mathf.CeilToInt((end - start) * 72f));
            float halfWidth = radius * width * 0.5f;
            int first = vertices.currentVertCount;

            for (int step = 0; step <= segments; step++)
            {
                Vector2 direction = GetDirection(Mathf.Lerp(start, end, (float)step / segments));
                vertices.AddVert(center + direction * (radius - halfWidth), color, Vector2.zero);
                vertices.AddVert(center + direction * (radius + halfWidth), color, Vector2.zero);
            }

            for (int segment = 0; segment < segments; segment++)
            {
                int index = first + segment * 2;
                vertices.AddTriangle(index, index + 1, index + 2);
                vertices.AddTriangle(index + 1, index + 3, index + 2);
            }
        }

        private static void AddDisc(VertexHelper vertices, Vector2 center, float radius, Color color)
        {
            const int segments = 20;
            int first = vertices.currentVertCount;
            vertices.AddVert(center, color, Vector2.zero);

            for (int step = 0; step < segments; step++)
            {
                float angle = 2f * Mathf.PI * step / segments;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                vertices.AddVert(center + direction * radius, color, Vector2.zero);
            }

            for (int step = 0; step < segments; step++)
                vertices.AddTriangle(first, first + 1 + step, first + 1 + (step + 1) % segments);
        }

        private static Vector2 GetDirection(float position)
        {
            float angle = (StartAngle + position * Sweep) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }
    }
}
