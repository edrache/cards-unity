using System.Collections.Generic;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// A wire across a passage (rules in <see cref="TripwireRules"/>). The wire trigger sits on this GameObject.
    /// Walking into it or cutting it with the pole fires one bolt from every hole after a short delay; each bolt
    /// hits the first <see cref="BoltTarget"/> in its lane or sticks in the wall. The wire is drawn only while
    /// the lantern is close enough to light it.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class Tripwire : MonoBehaviour, IResettable
    {
        private const float StepOverReach = 0.35f;
        private const float BoltFlightTime = 0.12f;
        // The wire is a hair-thin line: a pole strike this close to it still catches it.
        private const float PoleTolerance = 0.12f;

        [Tooltip("Lane origins, one per hole, just outside the wall face. Each fires along its own +X axis (red arrow), " +
                 "so holes can sit in different walls and fire in different directions.")]
        [SerializeField] private Transform[] holes = new Transform[0];
        [SerializeField] private TripwireProfile profile;
        [SerializeField, Min(0.1f)] private float laneLength = 4f;
        [SerializeField] private SpriteRenderer intactWire;
        [SerializeField] private SpriteRenderer cutWire;
        [Tooltip("One per hole, hidden until fired; they stay where they stop.")]
        [SerializeField] private SpriteRenderer[] bolts = new SpriteRenderer[0];
        [SerializeField] private Transform lantern;
        [SerializeField] private AudioSource sound;

        private readonly RaycastHit2D[] laneHits = new RaycastHit2D[16];
        private readonly List<LaneContact> contacts = new List<LaneContact>();
        private readonly List<BoltTarget> contactTargets = new List<BoltTarget>();
        private TripwireRules rules;
        private BoxCollider2D wire;
        private Vector3[] boltFrom;
        private Vector3[] boltTo;
        private double firedAt = double.NegativeInfinity;

        public WireState State => rules.State;
        public bool IsVisible { get; private set; }
        public Collider2D Wire => wire;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(TripwireProfile)}", this);
                enabled = false;
                return;
            }
            wire = GetComponent<BoxCollider2D>();
            rules = new TripwireRules(profile.FireDelay);
            boltFrom = new Vector3[bolts.Length];
            boltTo = new Vector3[bolts.Length];
            foreach (SpriteRenderer bolt in bolts)
            {
                if (bolt != null)
                    bolt.enabled = false;
            }

            if (cutWire != null)
                cutWire.enabled = false;
            UpdateVisibility();
        }

        private void Update()
        {
            UpdateVisibility();
            if (rules.Update(Time.timeAsDouble))
                Fire();

            AnimateBolts();
        }

        /// <summary>Armed again: bolts back in their holes, the wire whole (it shows again through the light).</summary>
        public void ResetToStart()
        {
            rules.Reset();
            firedAt = double.NegativeInfinity;
            foreach (SpriteRenderer bolt in bolts)
            {
                if (bolt != null)
                    bolt.enabled = false;
            }

            if (cutWire != null)
                cutWire.enabled = false;
            UpdateVisibility();
        }

        /// <summary>Whether a pole strike at <paramref name="point"/> catches the wire.</summary>
        public bool IsStruckAt(Vector2 point)
        {
            return Vector2.Distance(wire.ClosestPoint(point), point) <= PoleTolerance;
        }

        /// <summary>A pole strike on the wire: snaps it and starts the bolts.</summary>
        public bool Cut()
        {
            return Spring();
        }

        /// <summary>Steps carefully over a lit, armed wire right next to the delver.</summary>
        public bool TryStepOver(Rigidbody2D body, DelverHold hold)
        {
            if (!CanStepOver(body) || hold == null)
                return false;

            return hold.StepTo(StepOverDestination(body), profile.StepOverDuration);
        }

        public bool CanStepOver(Rigidbody2D body)
        {
            return rules.CanStepOver && IsVisible && body != null
                && Vector2.Distance(wire.ClosestPoint(body.position), body.position) <= StepOverReach + BodyExtent(body);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!enabled)
                return;

            Rigidbody2D otherBody = other.attachedRigidbody;
            BoltTarget target = otherBody != null ? otherBody.GetComponent<BoltTarget>() : other.GetComponent<BoltTarget>();
            // The wire catches the foot: the body stays in the line of fire until the bolts come.
            if (target != null && target.TripsWires && Spring())
                target.TripOver(profile.FireDelay + BoltFlightTime);
        }

        private bool Spring()
        {
            if (!rules.Trip(Time.timeAsDouble))
                return false;

            if (intactWire != null)
                intactWire.enabled = false;
            if (cutWire != null)
                cutWire.enabled = true;
            Play(profile.Clicks);
            return true;
        }

        private void Fire()
        {
            for (int i = 0; i < holes.Length; i++)
            {
                if (holes[i] == null)
                    continue;

                Vector2 direction = ((Vector2)holes[i].right).normalized;

                Vector2 origin = holes[i].position;
                float stop = ResolveLane(origin, direction, out BoltTarget hit);
                if (hit != null)
                    hit.TakeBolt(direction);

                if (i < bolts.Length && bolts[i] != null)
                {
                    boltFrom[i] = new Vector3(origin.x, origin.y, bolts[i].transform.position.z);
                    Vector2 end = origin + direction * stop;
                    boltTo[i] = new Vector3(end.x, end.y, boltFrom[i].z);
                    bolts[i].transform.SetPositionAndRotation(boltFrom[i], Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
                    bolts[i].enabled = true;
                }
            }

            firedAt = Time.timeAsDouble;
            Play(profile.Whooshes);
            Play(profile.Bolts);
        }

        /// <summary>Distance the bolt flies along its lane, and the target it hits there if any.</summary>
        private float ResolveLane(Vector2 origin, Vector2 direction, out BoltTarget hit)
        {
            contacts.Clear();
            contactTargets.Clear();
            var filter = new ContactFilter2D { useTriggers = false };
            int count = Physics2D.CircleCast(origin, profile.LaneRadius, direction, filter, laneHits, laneLength);
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = laneHits[i].collider;
                BoltTarget target = collider.attachedRigidbody != null
                    ? collider.attachedRigidbody.GetComponent<BoltTarget>()
                    : collider.GetComponent<BoltTarget>();
                contacts.Add(new LaneContact(laneHits[i].distance, target != null));
                contactTargets.Add(target);
            }

            int first = BoltLane.FirstHit(contacts);
            hit = first >= 0 ? contactTargets[first] : null;
            if (first >= 0)
                return (float)contacts[first].Distance;

            // Nothing to hit: the bolt sticks in the nearest wall, or flies the whole lane.
            float wall = laneLength;
            foreach (LaneContact contact in contacts)
                wall = Mathf.Min(wall, (float)contact.Distance);
            return wall;
        }

        private void AnimateBolts()
        {
            float t = Mathf.Clamp01((float)(Time.timeAsDouble - firedAt) / BoltFlightTime);
            if (t <= 0f)
                return;

            for (int i = 0; i < bolts.Length; i++)
            {
                if (bolts[i] != null && bolts[i].enabled)
                    bolts[i].transform.position = Vector3.Lerp(boltFrom[i], boltTo[i], t);
            }
        }

        private void UpdateVisibility()
        {
            float distance = lantern != null && lantern.gameObject.activeInHierarchy
                ? Vector2.Distance(wire.ClosestPoint(lantern.position), lantern.position)
                : float.PositiveInfinity;
            IsVisible = distance <= profile.VisibilityRadius;
            if (intactWire == null)
                return;

            // Fades in from 0 at visibility radius + fade distance to the wire alpha at the visibility radius.
            float reveal = profile.FadeDistance > 0f
                ? Mathf.Clamp01((profile.VisibilityRadius + profile.FadeDistance - distance) / profile.FadeDistance)
                : (IsVisible ? 1f : 0f);
            Color color = intactWire.color;
            color.a = profile.WireAlpha * reveal;
            intactWire.color = color;
            intactWire.enabled = reveal > 0f && rules.State == WireState.Armed;
        }

        /// <summary>The delver's position mirrored across the wire line, clear of the wire trigger.</summary>
        private Vector2 StepOverDestination(Rigidbody2D body)
        {
            Vector2 centre = wire.bounds.center;
            Vector2 across = wire.size.x >= wire.size.y ? (Vector2)transform.up : (Vector2)transform.right;
            float halfThickness = Mathf.Min(wire.bounds.extents.x, wire.bounds.extents.y);
            float side = Mathf.Sign(Vector2.Dot(body.position - centre, across));
            if (side == 0f)
                side = 1f;

            Vector2 along = body.position - across * Vector2.Dot(body.position - centre, across);
            return along - across * side * (halfThickness + BodyExtent(body) + 0.05f);
        }

        private static float BodyExtent(Rigidbody2D body)
        {
            var colliders = new List<Collider2D>();
            body.GetAttachedColliders(colliders);
            float extent = 0f;
            foreach (Collider2D collider in colliders)
            {
                if (!collider.isTrigger)
                    extent = Mathf.Max(extent, collider.bounds.extents.x, collider.bounds.extents.y);
            }

            return extent;
        }

        private void Play(AudioClip[] clips)
        {
            if (sound != null)
                SoundEffects.PlayRandom(sound, clips, profile.MixerGroup);
            else
                SoundEffects.PlayRandom(this, clips, profile.MixerGroup);
        }
    }
}
