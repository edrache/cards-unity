using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OsrDungeon
{
    /// <summary>The mouse selects a point on the board. Only the pole's contact is limited by reach.</summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverAim : MonoBehaviour
    {
        public readonly struct PoleContact
        {
            public readonly Vector3 Position;
            public Vector2 Point => Position;
            public readonly Vector3 Normal;
            public readonly bool HitSolid;

            public PoleContact(Vector3 point, Vector3 normal, bool hitSolid)
            {
                Position = point;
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
        private DelverHands hands;
        private Delver3D traveller;
        private Vector3 rightRest;
        private double reachUntil;
        private double tapUntil;
        private PoleContact hover;
        private float extension;

        internal bool Uses3DView => traveller && traveller.isActiveAndEnabled;
        internal PoleContact Contact { get; private set; }
        internal bool PressingPole { get; private set; }
        internal bool HoldingPole => hands != null && hands.HoldsPole;
        internal bool PoleReachesPointer { get; private set; }
        public bool PointerInWorld { get; private set; }
        public Vector2 PointerScreen { get; private set; }
        public Vector2 PointerWorld { get; private set; }

        /// <summary>Where the delver faces (the aim rig's up axis).</summary>
        public Vector2 Facing => rig != null ? (Vector2)rig.up : Vector2.up;
        public bool HasPointer => Mouse.current != null;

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
            TryGetComponent(out hands);
            TryGetComponent(out traveller);
        }

        private void OnDisable()
        {
            PointerInWorld = false;
            EndPolePress();
        }

        // Remember the chosen 3D point through a quick click, even when the
        // player has already moved the mouse by the time the hands catch up.
        internal void RequestTap(bool press)
        {
            if (!PointerInWorld || !PoleReachesPointer || !HoldingPole) return;
            Contact = hover;
            tapUntil = Time.timeAsDouble + 1;
            if (press) BeginPolePress();
        }

        internal void BeginPolePress()
        {
            PressingPole = PointerInWorld && HoldingPole && Mouse.current.leftButton.isPressed;
        }

        internal void EndPolePress()
        {
            PressingPole = false;
            tapUntil = 0;
        }

        internal void CheckPolePose(bool canPlant, Vector3 tip)
        {
            if (hover.Position == Contact.Position)
                PoleReachesPointer &= canPlant;
            if (PressingPole && !canPlant && tapUntil <= Time.timeAsDouble)
                EndPolePress();
            if (tapUntil <= Time.timeAsDouble || !canPlant || (tip - Contact.Position).sqrMagnitude > .0004f)
                return;

            tapUntil = 0;
            hands.UsePole(Contact);
        }

        private void Update()
        {
            PointerScreen = HasPointer ? Mouse.current.position.ReadValue() : default;
            PointerInWorld = HasPointer && Application.isFocused && dungeonCamera.pixelRect.Contains(PointerScreen)
                && !IsOverInterface(PointerScreen);
            if (hold != null && hold.IsDown)
            {
                EndPolePress();
                return;
            }

            Vector2 origin = body.position;
            Ray ray = default;
            if (PointerInWorld)
            {
                ray = dungeonCamera.ScreenPointToRay(PointerScreen);
                pointerOffset = (Vector2)ray.GetPoint(-ray.origin.z / ray.direction.z) - origin;
            }

            PointerWorld = origin + pointerOffset;
            if (!PointerInWorld && HoldingPole && Uses3DView)
                ray = dungeonCamera.ScreenPointToRay(dungeonCamera.WorldToScreenPoint(PointerWorld));
            hover = HoldingPole ? ResolvePole(ray) : new PoleContact(PointerWorld, Vector2.zero, false);

            // The cursor remains free while the hands keep pressure on a fixed point.
            PressingPole = PressingPole && PointerInWorld && HoldingPole && Mouse.current.leftButton.isPressed;
            if ((PressingPole || tapUntil > Time.timeAsDouble) && PointerInWorld && HoldingPole
                && (Contact.Point - origin).sqrMagnitude <= hands.PoleRange * hands.PoleRange
                && (Uses3DView || (GetPoleContact(Contact.Point, hands.PoleRange).Point - Contact.Point).sqrMagnitude < .0001f))
            {
                Face(Contact.Point - origin);
                return;
            }

            EndPolePress();
            Contact = hover;
            Face(HoldingPole && Uses3DView ? Contact.Point - origin : pointerOffset);
        }

        private PoleContact ResolvePole(Ray ray)
        {
            if (Uses3DView)
            {
                PoleContact contact = traveller.AimPole(ray, out bool reaches);
                PoleReachesPointer = reaches;
                return contact;
            }

            float range = hands.PoleRange;
            PoleContact hit = GetPoleContact(PointerWorld, range);
            PoleReachesPointer = (PointerWorld - body.position).sqrMagnitude <= range * range
                && (hit.Point - PointerWorld).sqrMagnitude < .0001f;
            return hit;
        }

        private void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f)
                rig.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, direction));
        }

        private void LateUpdate()
        {
            float amount = Mathf.Clamp01((float)((reachUntil - Time.timeAsDouble) / 0.22));
            float push = PressingPole ? .15f : 0f;
            Vector3 offset = Vector3.up * Mathf.Max(push, extension * Mathf.Sin(amount * Mathf.PI));
            rightHand.localPosition = rightRest + offset;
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

        // The animated head can lean beyond the movement collider. Keep
        // the point shadow origin clear of rock even at a grazing angle.
        internal Vector2 ConstrainLight(Vector2 wick)
        {
            Vector2 offset = wick - body.position;
            var filter = new ContactFilter2D { useTriggers = false };
            Physics2D.CircleCast(body.position, .10f, offset.normalized, filter, reachHits, offset.magnitude);
            foreach (var hit in reachHits)
                if (hit.rigidbody != body)
                    return hit.centroid;
            return wick;
        }

        private void FindSolidHits(Vector2 end)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            Physics2D.Linecast(body.position, end, filter, reachHits);
        }

        // Raised controls can project beyond the original floor trigger in perspective.
        internal Vector2 PointerOnControl(float height)
        {
            if (!Uses3DView || !PointerInWorld) return PointerWorld;
            Ray ray = dungeonCamera.ScreenPointToRay(PointerScreen);
            return ray.GetPoint((-height - ray.origin.z) / ray.direction.z);
        }

        private bool IsOverInterface(Vector2 screenPoint)
        {
            if (interfaceRaycaster == null || EventSystem.current == null)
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
