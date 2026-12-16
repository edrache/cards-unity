using UnityEngine;
using UnityEngine.InputSystem;

namespace OsrDungeon
{
    /// <summary>
    /// Keeps the camera centred on a target with light smoothing (snaps on start)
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

        private const float BoardDistance = 24f;
        private const float MinZoom = 1.5f;
        private const float MaxZoom = 30f;

        private Camera view;
        private Vector3 velocity;
        private Bounds? boardBounds;
        private bool followHall;

        internal void FrameBoard(Bounds bounds, bool hall = false)
        {
            boardBounds = bounds;
            followHall = hall;
            transform.rotation = Quaternion.Euler(-24f, 0, 0);
            view.orthographic = false;
            ApplyZoom();
        }

        private void ApplyZoom()
        {
            // Keep zoom in metres at the focus plane for either projection.
            if (boardBounds.HasValue)
                view.fieldOfView = 2f * Mathf.Atan(zoom / BoardDistance) * Mathf.Rad2Deg;
            else
                view.orthographicSize = zoom;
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

        private void Update()
        {
            if (scrollWheelZoom && Mouse.current != null && Application.isFocused)
            {
                // Some platforms report 120 per wheel notch, others about 1 (and trackpads less).
                float scroll = Mouse.current.scroll.ReadValue().y;
                float notches = Mathf.Abs(scroll) >= 10f ? scroll / 120f : scroll;
                if (Mathf.Abs(notches) > 0.001f)
                    zoom = Mathf.Clamp(zoom * Mathf.Pow(1f - scrollStep, Mathf.Clamp(notches, -3f, 3f)), MinZoom, MaxZoom);
            }

            ApplyZoom();

            if (target != null)
                transform.position = Vector3.SmoothDamp(transform.position, TargetPosition(), ref velocity, smoothTime);
        }

        private Vector3 TargetPosition()
        {
            Vector3 focus = target.position;
            if (boardBounds is Bounds board)
            {
                // Bias the framing towards the room near an edge, retaining space for the pointer.
                float x = Mathf.Max(0, board.extents.x - zoom * view.aspect * .59f);
                float y = Mathf.Max(0, board.extents.y - zoom / transform.forward.z * .72f);
                focus.x = Mathf.Clamp(focus.x, board.center.x - x, board.center.x + x);
                focus.y = Mathf.Clamp(focus.y, board.center.y - y, board.center.y + y);
                // Limit the edge bias to keep the traveller in view.
                focus = Vector3.MoveTowards(target.position, focus, zoom * .44f * Mathf.Min(1, view.aspect));
                // Let the north rim enter the wider view without pushing
                // the traveller below the bottom margin along the south wall.
                float wide = Mathf.InverseLerp(2.8f, 3.78f, zoom);
                float roomCentre = board.center.y + .21f + (target.position.y - board.center.y) * .19f;
                if (!followHall) focus.y = Mathf.Lerp(focus.y, roomCentre, wide);
                focus.y = Mathf.Min(focus.y, target.position.y + zoom * .48f);
                // Frame the height of the traveller and the visible wall above the floor.
                focus.z -= Mathf.Lerp(.87f, 1.35f, Mathf.InverseLerp(MinZoom, 3f, zoom));
            }

            Vector3 forward = transform.forward;
            float depth = boardBounds.HasValue ? BoardDistance : (focus.z - transform.position.z) / forward.z;
            return focus - forward * depth;
        }
    }
}
