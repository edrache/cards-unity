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
        [SerializeField] private Transform rightHand;
        [SerializeField] private DelverProfile profile;
        [SerializeField] private Vector2 pointerOffset = new Vector2(0f, .8f);

        private readonly List<RaycastHit2D> reachHits = new List<RaycastHit2D>();
        private readonly List<RaycastResult> interfaceHits = new List<RaycastResult>();
        private PointerEventData pointerEvent;
        private Rigidbody2D body;
        private DelverHold hold;
        private Vector3 rightRest;
        private double reachUntil;
        private float extension;
        private float requestedRange;

        internal CameraFollow Orbit { get; set; }
        public Vector2 PointerScreen => dungeonCamera.WorldToScreenPoint(PointerWorld);
        public Vector2 PointerWorld { get; private set; }

        /// <summary>Where the delver faces (the aim rig's up axis).</summary>
        public Vector2 Facing => rig != null ? (Vector2)rig.up : Vector2.up;
        public bool HasPointer => Mouse.current != null;

        /// <summary>True while the mouse drives the pointer (system cursor locked and hidden).</summary>
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>True on the frame a click captured the mouse; that click must not act in the world.</summary>
        public bool CapturedThisFrame { get; private set; }

        /// <summary>The pointer's current limit: <see cref="DelverProfile.PointerRange"/> or a longer reach asked for this frame.</summary>
        public float PointerRange => Mathf.Max(profile.PointerRange, requestedRange);

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            rightRest = rightHand.localPosition;
            TryGetComponent(out hold);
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

        /// <summary>Lets a tool held this frame push the pointer limit out, e.g. a ten-foot pole.</summary>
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
            if (hold != null && hold.IsDown)
                return;
            if (Captured && (Orbit == null || !Orbit.Dragging))
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                // Project the screen displacement onto the XY board along the view ray.
                Transform view = dungeonCamera.transform;
                Vector3 world = view.right * delta.x + view.up * delta.y;
                world -= view.forward * (world.z / view.forward.z);
                pointerOffset += (Vector2)world * (WorldUnitsPerPixel(depth) * profile.PointerSensitivity);
            }

            pointerOffset = Vector2.ClampMagnitude(pointerOffset, PointerRange);
            requestedRange = 0f;
            PointerWorld = origin + pointerOffset;
            Vector2 direction = pointerOffset;
            if (direction.sqrMagnitude > 0.0001f)
                rig.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, direction));
        }

        private void LateUpdate()
        {
            float amount = Mathf.Clamp01((float)((reachUntil - Time.timeAsDouble) / 0.22));
            Vector3 offset = Vector3.up * (extension * Mathf.Sin(amount * Mathf.PI));
            rightHand.localPosition = rightRest + offset;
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
            return (point - body.position).sqrMagnitude <= range * range && HasClearPath(point, target);
        }

        internal bool HasClearPath(Vector2 point, Collider2D target = null)
        {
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

        public void Reach(float distance)
        {
            extension = distance;
            reachUntil = Time.timeAsDouble + 0.22;
        }
    }
}
