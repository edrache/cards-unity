using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OsrDungeon
{
    /// <summary>
    /// Where the delver's hands point. The mouse is captured and drives a virtual pointer that moves with
    /// the delver and never leaves the hands' reach. Escape frees the system cursor for the interface;
    /// a click outside the interface captures it again.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverAim : MonoBehaviour
    {
        public readonly struct PoleContact
        {
            public readonly Vector2 Point;
            public readonly Vector2 Normal;
            public readonly bool HitSolid;

            public PoleContact(Vector2 point, Vector2 normal, bool hitSolid)
            {
                Point = point;
                Normal = normal;
                HitSolid = hitSolid;
            }
        }

        [SerializeField] private Camera dungeonCamera;
        [SerializeField] private GraphicRaycaster interfaceRaycaster;
        [SerializeField] private Transform rig;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;
        [Tooltip("How far the pointer may move from the delver with empty hands (world units).")]
        [SerializeField, Min(0.1f)] private float pointerRange = 1.45f;
        [Tooltip("Pointer movement per pixel of mouse movement, relative to the screen.")]
        [SerializeField, Min(0.05f)] private float pointerSensitivity = 1f;

        private readonly List<RaycastHit2D> reachHits = new List<RaycastHit2D>();
        private readonly List<RaycastResult> interfaceHits = new List<RaycastResult>();
        private PointerEventData pointerEvent;
        private Rigidbody2D body;
        private Vector3 leftRest;
        private Vector3 rightRest;
        private double reachUntil;
        private float extension;
        private bool usesBothHands;
        private Vector2 pointerOffset = new Vector2(0f, 0.8f);
        private float requestedRange;

        public Vector2 PointerScreen { get; private set; }
        public Vector2 PointerWorld { get; private set; }
        public bool HasPointer => Mouse.current != null;

        /// <summary>True while the mouse drives the pointer (system cursor locked and hidden).</summary>
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>True on the frame a click captured the mouse; that click must not act in the world.</summary>
        public bool CapturedThisFrame { get; private set; }

        /// <summary>The pointer's current limit: <see cref="pointerRange"/> or a longer reach asked for this frame.</summary>
        public float PointerRange => Mathf.Max(pointerRange, requestedRange);

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            leftRest = leftHand.localPosition;
            rightRest = rightHand.localPosition;
        }

        private void Start()
        {
            if (HasPointer)
                Capture();
        }

        private void OnDisable()
        {
            Release();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                Release();
        }

        /// <summary>Lets a tool held this frame push the pointer limit out, e.g. a pole held in both hands.</summary>
        public void RequestRange(float range)
        {
            requestedRange = Mathf.Max(requestedRange, range);
        }

        private void Update()
        {
            CapturedThisFrame = false;
            if (!HasPointer)
                return;

            UpdateCapture();
            Vector2 origin = transform.position;
            float depth = dungeonCamera.WorldToScreenPoint(origin).z;
            if (Captured)
                pointerOffset += Mouse.current.delta.ReadValue() * (WorldUnitsPerPixel(depth) * pointerSensitivity);

            pointerOffset = Vector2.ClampMagnitude(pointerOffset, PointerRange);
            requestedRange = 0f;
            PointerWorld = origin + pointerOffset;
            PointerScreen = dungeonCamera.WorldToScreenPoint(new Vector3(PointerWorld.x, PointerWorld.y, transform.position.z));
            Vector2 direction = pointerOffset;
            if (direction.sqrMagnitude > 0.0001f)
                rig.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, direction));
        }

        private void LateUpdate()
        {
            float amount = Mathf.Clamp01((float)((reachUntil - Time.timeAsDouble) / 0.22));
            Vector3 offset = Vector3.up * (extension * Mathf.Sin(amount * Mathf.PI));
            rightHand.localPosition = rightRest + offset;
            leftHand.localPosition = usesBothHands
                ? Vector3.Lerp(leftRest, new Vector3(0.055f, leftRest.y, leftRest.z) + offset, amount)
                : leftRest;
        }

        private void UpdateCapture()
        {
            if (Captured)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                    Release();
                return;
            }

            // Mirror Escape's state: the system cursor is free, so it must be visible.
            Cursor.visible = true;
            if (Application.isFocused && Mouse.current.leftButton.wasPressedThisFrame
                && !IsOverInterface(Mouse.current.position.ReadValue()))
            {
                Capture();
                CapturedThisFrame = true;
            }
        }

        private static void Capture()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void Release()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private float WorldUnitsPerPixel(float depth)
        {
            if (dungeonCamera.orthographic)
                return dungeonCamera.orthographicSize * 2f / Screen.height;

            Vector3 a = dungeonCamera.ScreenToWorldPoint(new Vector3(0f, 0f, depth));
            Vector3 b = dungeonCamera.ScreenToWorldPoint(new Vector3(0f, 1f, depth));
            return (b - a).magnitude;
        }

        public bool CanReach(Vector2 point, float range, Collider2D target = null)
        {
            if ((point - body.position).sqrMagnitude > range * range)
                return false;

            FindSolidHits(point);
            foreach (RaycastHit2D hit in reachHits)
            {
                if (hit.rigidbody != body && hit.collider != target)
                    return false;
            }

            return true;
        }

        public PoleContact GetPoleContact(Vector2 requestedPoint, float range)
        {
            Vector2 end = body.position + Vector2.ClampMagnitude(requestedPoint - body.position, range);
            FindSolidHits(end);

            RaycastHit2D nearest = default;
            foreach (RaycastHit2D hit in reachHits)
            {
                if (hit.rigidbody != body && (nearest.collider == null || hit.fraction < nearest.fraction))
                    nearest = hit;
            }

            return nearest.collider != null
                ? new PoleContact(nearest.point, nearest.normal, true)
                : new PoleContact(end, Vector2.zero, false);
        }

        private void FindSolidHits(Vector2 end)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            Physics2D.Linecast(body.position, end, filter, reachHits);
        }

        private bool IsOverInterface(Vector2 screenPoint)
        {
            if (EventSystem.current == null)
                return false;

            interfaceHits.Clear();
            pointerEvent ??= new PointerEventData(EventSystem.current);
            pointerEvent.position = screenPoint;
            interfaceRaycaster.Raycast(pointerEvent, interfaceHits);
            return interfaceHits.Count > 0;
        }

        public void Reach(float distance, bool bothHands = false)
        {
            extension = distance;
            usesBothHands = bothHands;
            reachUntil = Time.timeAsDouble + 0.22;
        }
    }
}
