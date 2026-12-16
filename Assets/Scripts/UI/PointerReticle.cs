using UnityEngine;
using UnityEngine.UI;

namespace OsrDungeon
{
    /// <summary>
    /// The in-game pointer: a small crosshair that follows the mouse, a hint beside it saying what the hands
    /// can do there and with which input, and a ring that fills while a timed hand action progresses.
    /// Systems offer hints every frame; the highest priority offer of the frame is shown, then offers clear.
    /// </summary>
    [DefaultExecutionOrder(150)] // After the two-hand pose confirms reach in Delver3D.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PointerReticle : MaskableGraphic
    {
        public const int PriorityAmbient = 0;
        public const int PriorityTarget = 10;
        public const int PriorityAction = 20;

        [SerializeField] private DelverAim aim;
        [Tooltip("Text beside the crosshair; keep Raycast Target off so it never hides the world from the pointer.")]
        [SerializeField] private Text hint;
        [SerializeField] private Color idleColor = new Color32(238, 222, 186, 150);
        [SerializeField] private Color actionColor = new Color32(245, 190, 110, 255);
        [SerializeField] private Color unavailableColor = new Color32(170, 160, 150, 200);
        [SerializeField] private Color outOfReachColor = new Color32(244, 145, 117, 255);
        [SerializeField] private Color fillTrackColor = new Color32(14, 11, 16, 160);
        [SerializeField, Min(1f)] private float tickLength = 6f;
        [SerializeField, Min(0f)] private float tickGap = 4f;
        [SerializeField, Min(0.5f)] private float thickness = 2f;
        [SerializeField, Min(1f)] private float fillRadius = 15f;
        [SerializeField] private Vector2 hintOffset = new Vector2(22f, 0f);

        private string offeredText;
        private bool offeredActionable;
        private int offeredPriority = int.MinValue;
        private float offeredFill = -1f;
        private bool hidden;

        private string shownText;
        private Color shownColor;
        private bool showPole;
        private bool inReach;
        private float shownFill = -1f;

        protected override void Awake()
        {
            base.Awake();
            // The reticle sits under the pointer: it must never count as interface the pointer is over.
            raycastTarget = false;
            if (hint != null)
                hint.raycastTarget = false;
        }

        /// <summary>Hides the crosshair during actions that occupy the hands.</summary>
        public void SetHidden(bool value)
        {
            hidden = value;
        }

        /// <summary>
        /// Offers a hint for this frame. <paramref name="actionable"/> lights the crosshair: something can be
        /// done here; otherwise the hint only informs (out of reach, barred...).
        /// </summary>
        public void Offer(string text, bool actionable, int priority)
        {
            if (priority < offeredPriority || string.IsNullOrEmpty(text))
                return;

            offeredText = text;
            offeredActionable = actionable;
            offeredPriority = priority;
        }

        /// <summary>Shows progress from 0 to 1 around the crosshair for this frame.</summary>
        public void OfferFill(float amount)
        {
            offeredFill = Mathf.Max(offeredFill, amount);
        }

        protected override void OnDisable()
        {
            Cursor.visible = true;
            base.OnDisable();
        }

        private void LateUpdate()
        {
            bool visible = !hidden && aim != null && aim.PointerInWorld;
            if (Cursor.visible == visible)
                Cursor.visible = !visible;
            canvasRenderer.cull = !visible;
            hint.enabled = visible && offeredText != null;
            if (visible)
                Place(aim.PointerScreen);

            bool pole = visible && aim.HoldingPole;
            bool reaches = pole && aim.PoleReachesPointer;
            Color target = pole ? (reaches ? actionColor : outOfReachColor)
                : offeredText == null ? idleColor : offeredActionable ? actionColor : unavailableColor;
            if (target != shownColor || pole != showPole || reaches != inReach || offeredFill != shownFill)
            {
                showPole = pole;
                inReach = reaches;
                shownColor = target;
                shownFill = offeredFill;
                SetVerticesDirty();
            }

            if (offeredText != shownText)
            {
                shownText = offeredText;
                hint.text = offeredText;
            }

            offeredText = null;
            offeredPriority = int.MinValue;
            offeredFill = -1f;
        }

        private void Place(Vector2 screenPoint)
        {
            var parent = (RectTransform)rectTransform.parent;
            Canvas root = canvas.rootCanvas;
            Camera eye = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, eye, out Vector2 local))
                return;

            rectTransform.localPosition = local;

            // Keep the hint on screen: it moves to the left of the crosshair near the right edge.
            bool flip = screenPoint.x > root.pixelRect.xMin + root.pixelRect.width * 0.72f;
            RectTransform label = hint.rectTransform;
            label.pivot = new Vector2(flip ? 1f : 0f, 0.5f);
            label.anchoredPosition = new Vector2(flip ? -hintOffset.x : hintOffset.x, hintOffset.y);
            hint.alignment = flip ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Color tint = shownColor;
            float half = thickness * 0.5f;
            float near = tickGap;
            float far = tickGap + tickLength;

            if (showPole)
            {
                float radius = near + tickLength * .5f;
                AddArc(vertices, radius, thickness + 2, 1, fillTrackColor);
                AddArc(vertices, radius, thickness, 1, tint);
                if (inReach)
                    AddQuad(vertices, -Vector2.one * thickness, Vector2.one * thickness, tint);
                else
                    AddSlash(vertices, far + half, half, tint);
            }
            else
            {
                AddQuad(vertices, new Vector2(-half, near), new Vector2(half, far), tint);
                AddQuad(vertices, new Vector2(-half, -far), new Vector2(half, -near), tint);
                AddQuad(vertices, new Vector2(near, -half), new Vector2(far, half), tint);
                AddQuad(vertices, new Vector2(-far, -half), new Vector2(-near, half), tint);
                AddQuad(vertices, new Vector2(-half, -half), new Vector2(half, half), tint);
            }

            if (shownFill <= 0f)
                return;

            AddArc(vertices, fillRadius, thickness * 1.6f, 1f, fillTrackColor);
            AddArc(vertices, fillRadius, thickness * 1.6f, Mathf.Clamp01(shownFill), actionColor);
        }

        private static void AddSlash(VertexHelper vertices, float length, float halfWidth, Color tint)
        {
            Vector2 along = new Vector2(1, 1).normalized * length;
            Vector2 across = new Vector2(-1, 1).normalized * halfWidth;
            int start = vertices.currentVertCount;
            vertices.AddVert(-along - across, tint, Vector4.zero);
            vertices.AddVert(-along + across, tint, Vector4.zero);
            vertices.AddVert(along + across, tint, Vector4.zero);
            vertices.AddVert(along - across, tint, Vector4.zero);
            vertices.AddTriangle(start, start + 1, start + 2);
            vertices.AddTriangle(start, start + 2, start + 3);
        }

        private static void AddQuad(VertexHelper vertices, Vector2 min, Vector2 max, Color tint)
        {
            int start = vertices.currentVertCount;
            vertices.AddVert(new Vector3(min.x, min.y), tint, Vector4.zero);
            vertices.AddVert(new Vector3(min.x, max.y), tint, Vector4.zero);
            vertices.AddVert(new Vector3(max.x, max.y), tint, Vector4.zero);
            vertices.AddVert(new Vector3(max.x, min.y), tint, Vector4.zero);
            vertices.AddTriangle(start, start + 1, start + 2);
            vertices.AddTriangle(start, start + 2, start + 3);
        }

        /// <summary>Arc clockwise from twelve o'clock covering <paramref name="amount"/> of a full turn.</summary>
        private static void AddArc(VertexHelper vertices, float radius, float width, float amount, Color tint)
        {
            int segments = Mathf.Max(2, Mathf.CeilToInt(48 * amount));
            float inner = radius - width * 0.5f;
            float outer = radius + width * 0.5f;
            int start = vertices.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (90f - 360f * amount * i / segments) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vertices.AddVert(direction * inner, tint, Vector4.zero);
                vertices.AddVert(direction * outer, tint, Vector4.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2;
                vertices.AddTriangle(a, a + 1, a + 3);
                vertices.AddTriangle(a, a + 3, a + 2);
            }
        }
    }
}
