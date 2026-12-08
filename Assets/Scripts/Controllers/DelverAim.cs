using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OsrDungeon
{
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

        private readonly List<RaycastHit2D> reachHits = new List<RaycastHit2D>();
        private readonly List<RaycastResult> interfaceHits = new List<RaycastResult>();
        private PointerEventData pointerEvent;
        private Rigidbody2D body;
        private Vector3 leftRest;
        private Vector3 rightRest;
        private double reachUntil;
        private float extension;
        private bool usesBothHands;

        public Vector2 PointerScreen { get; private set; }
        public Vector2 PointerWorld { get; private set; }
        public bool HasPointer => Mouse.current != null;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            leftRest = leftHand.localPosition;
            rightRest = rightHand.localPosition;
        }

        private void Update()
        {
            if (!HasPointer)
                return;

            PointerScreen = Mouse.current.position.ReadValue();
            float depth = dungeonCamera.WorldToScreenPoint(transform.position).z;
            PointerWorld = dungeonCamera.ScreenToWorldPoint(new Vector3(PointerScreen.x, PointerScreen.y, depth));
            Vector2 direction = PointerWorld - body.position;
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

        public bool IsPointerOverInterface()
        {
            if (EventSystem.current == null)
                return false;

            interfaceHits.Clear();
            pointerEvent ??= new PointerEventData(EventSystem.current);
            pointerEvent.position = PointerScreen;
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
