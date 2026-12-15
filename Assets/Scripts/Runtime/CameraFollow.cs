using UnityEngine;
using UnityEngine.InputSystem;

namespace OsrDungeon
{
    /// <summary>
    /// Keeps an orthographic camera centred on a target with light smoothing (snaps on start)
    /// and controls its zoom: the Zoom field (also live in Play mode) or the mouse wheel.
    /// </summary>
    [DefaultExecutionOrder(-100)] // Update the view before the pointer and movement read its axes.
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float smoothTime = 0.12f;
        [Tooltip("Half of the visible height in world units. Smaller = closer.")]
        [SerializeField, Range(MinZoom, MaxZoom)] private float zoom = 4.65f;
        [SerializeField] private bool scrollWheelZoom = true;
        [Tooltip("Zoom change per mouse wheel notch, as a fraction of the current zoom.")]
        [SerializeField, Range(0.02f, 0.5f)] private float scrollStep = 0.12f;

        private const float MinZoom = 1.5f;
        private const float MaxZoom = 30f;

        private Camera view;
        private Vector3 velocity;
        private Bounds? boardBounds;
        private float turnSpeed;
        internal bool Dragging { get; private set; }

        internal void EnableOrbit(Bounds bounds)
        {
            boardBounds = bounds;
            transform.rotation = Quaternion.AngleAxis(-31f, Vector3.forward) * Quaternion.Euler(-44f, 0, 0);
        }

        internal Vector2 BoardMovement(Vector2 input)
        {
            Vector2 right = transform.right;
            return right * input.x + Vector2.Perpendicular(right) * input.y;
        }

        private void Update()
        {
            if (!boardBounds.HasValue || target == null)
                return;

            var keyboard = Keyboard.current;
            float axis = Gamepad.current?.rightStick.ReadValue().x ?? 0f;
            if (keyboard != null)
                axis += keyboard.xKey.ReadValue() - keyboard.zKey.ReadValue();

            turnSpeed = Mathf.MoveTowards(turnSpeed, Mathf.Clamp(axis, -1f, 1f) * 105f, 950f * Time.deltaTime);
            float degrees = turnSpeed * Time.deltaTime;
            var mouse = Mouse.current;
            Dragging = mouse != null && mouse.middleButton.isPressed;
            if (Dragging)
                degrees += mouse.delta.ReadValue().x * .24f;

            // Rotate the camera arm immediately. Smoothing the arm itself would
            // pull the player off screen during fast turns.
            if (degrees != 0f)
            {
                transform.RotateAround(target.position, Vector3.forward, degrees);
                velocity = Quaternion.AngleAxis(degrees, Vector3.forward) * velocity;
            }
        }

        private void Awake()
        {
            view = GetComponent<Camera>();
        }

        private void Start()
        {
            if (target != null)
                transform.position = TargetPosition();
        }

        /// <summary>Jumps to the target at once (after a teleport) instead of panning there.</summary>
        public void Snap()
        {
            velocity = Vector3.zero;
            if (target != null)
                transform.position = TargetPosition();
        }

        private void LateUpdate()
        {
            if (scrollWheelZoom && Mouse.current != null && Application.isFocused)
            {
                // Some platforms report 120 per wheel notch, others about 1 (and trackpads less).
                float scroll = Mouse.current.scroll.ReadValue().y;
                float notches = Mathf.Abs(scroll) >= 10f ? scroll / 120f : scroll;
                if (Mathf.Abs(notches) > 0.001f)
                    zoom = Mathf.Clamp(zoom * Mathf.Pow(1f - scrollStep, Mathf.Clamp(notches, -3f, 3f)), MinZoom, MaxZoom);
            }

            view.orthographicSize = zoom;

            if (target != null)
                transform.position = Vector3.SmoothDamp(transform.position, TargetPosition(), ref velocity, smoothTime);
        }

        private Vector3 TargetPosition()
        {
            Vector3 focus = target.position;
            if (boardBounds is Bounds board)
            {
                // Bias the framing towards the room near an edge, retaining space for the pointer.
                float x = Mathf.Max(0, board.extents.x - zoom * view.aspect * .74f);
                float y = Mathf.Max(0, board.extents.y - zoom / transform.forward.z * .72f);
                focus.x = Mathf.Clamp(focus.x, board.center.x - x, board.center.x + x);
                focus.y = Mathf.Clamp(focus.y, board.center.y - y, board.center.y + y);
                // A rotated view projects both board axes onto the same screen edge.
                focus = Vector3.MoveTowards(target.position, focus, zoom * .44f * Mathf.Min(1, view.aspect));
                // At close zoom frame the whole figure, including the candle.
                focus.z -= Mathf.Lerp(.87f, .34f, Mathf.InverseLerp(MinZoom, 3f, zoom));
            }

            Vector3 forward = transform.forward;
            float depth = (focus.z - transform.position.z) / forward.z;
            return focus - forward * depth;
        }
    }
}
