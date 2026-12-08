using System.Collections.Generic;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Leaves prints behind any creature that has walked through a <see cref="SubstancePatch"/>: one print per
    /// stride, alternating feet. Prints point where the creature faces, not where it moves, so walking backwards
    /// leaves a trail that seems to lead the other way. It measures distance itself, so it works on creatures
    /// without a <see cref="DelverGait"/>.
    /// </summary>
    public sealed class TrackMaker : MonoBehaviour
    {
        [SerializeField] private TrackField field;
        [Tooltip("Transform whose up axis is where the creature faces (the delver's aim rig). Empty: prints follow the direction of travel.")]
        [SerializeField] private Transform facing;
        [SerializeField] private DelverProfile profile;

        private readonly FootLoad load = new FootLoad();
        // Patches overlapped now, in the order they were entered, with the number of colliders inside each.
        private readonly List<SubstancePatch> patches = new List<SubstancePatch>();
        private readonly Dictionary<SubstancePatch, int> overlaps = new Dictionary<SubstancePatch, int>();
        private Vector2 anchor;
        private Vector2 lastPosition;
        private FootSide nextSide = FootSide.Left;

        public FootLoad Load => load;

        /// <summary>Strength of oil on the feet now (0 when the feet carry something else or nothing).</summary>
        public float FootOil(double now) =>
            load.HasLoad && load.Profile.Kind == SubstanceKind.Oil ? load.Strength(now) : 0f;

        /// <summary>Whatever was on the feet is gone (burned off).</summary>
        public void ClearFeet() => load.Clear();

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            anchor = lastPosition = transform.position;
        }

        public void EnterPatch(SubstancePatch patch)
        {
            overlaps.TryGetValue(patch, out int count);
            overlaps[patch] = count + 1;
            if (count == 0)
                patches.Add(patch);

            load.Soak(patch.Definition.Profile, Time.timeAsDouble);
        }

        public void ExitPatch(SubstancePatch patch)
        {
            if (!overlaps.TryGetValue(patch, out int count))
                return;

            if (count > 1)
            {
                overlaps[patch] = count - 1;
                return;
            }

            overlaps.Remove(patch);
            patches.Remove(patch);
        }

        private void Update()
        {
            // Standing in a patch keeps the feet fully soaked, so a wait there does not let the load dry out.
            SubstancePatch patch = NewestPatch();
            if (patch != null)
                load.Soak(patch.Definition.Profile, Time.timeAsDouble);

            Vector2 position = transform.position;
            Vector2 moved = position - lastPosition;
            lastPosition = position;

            // A teleport (a fall, a climb out) must not stretch a chain of prints across the jump.
            if (moved.sqrMagnitude > 4f * profile.StrideLength * profile.StrideLength)
            {
                anchor = position;
                return;
            }

            while ((position - anchor).sqrMagnitude >= profile.StrideLength * profile.StrideLength)
            {
                Vector2 direction = (position - anchor).normalized;
                anchor += direction * profile.StrideLength;
                Step(anchor, direction);
            }
        }

        private void Step(Vector2 centre, Vector2 direction)
        {
            double now = Time.timeAsDouble;
            FootSide side = nextSide;
            nextSide = side == FootSide.Left ? FootSide.Right : FootSide.Left;
            if (field == null || !load.TryTakeStep(now, out float strength))
                return;

            // Feet sit either side of where the body faces; the toe points that way too.
            Vector2 forward = facing != null ? (Vector2)facing.up : direction;
            Vector2 left = new Vector2(-forward.y, forward.x);
            Vector2 at = centre + left * (side == FootSide.Left ? profile.SideOffset : -profile.SideOffset)
                + Random.insideUnitCircle * profile.PositionJitter;
            float angle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg - 90f
                + Random.Range(-profile.AngleJitter, profile.AngleJitter);
            SubstanceProfile substance = load.Profile;
            field.Add(new TrackRecord(at.x, at.y, angle, substance.Kind, GetInstanceID(), profile.Foot, TrackShape.Footprint,
                side, now, strength, substance.PrintLifetime));
        }

        private SubstancePatch NewestPatch()
        {
            for (int i = patches.Count - 1; i >= 0; i--)
            {
                if (patches[i] != null && patches[i].isActiveAndEnabled)
                    return patches[i];
            }

            return null;
        }
    }
}
