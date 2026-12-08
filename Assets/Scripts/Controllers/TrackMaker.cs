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
        [SerializeField] private FootKind foot = FootKind.Boot;
        [Tooltip("Distance between two prints (world units); matches the delver's gait step.")]
        [SerializeField, Min(0.05f)] private float strideLength = 0.36f;
        [Tooltip("How far left and right prints sit from the line of travel (world units).")]
        [SerializeField, Range(0f, 0.2f)] private float sideOffset = 0.06f;
        [Tooltip("Largest random turn of a print away from the facing (degrees), so a trail looks natural.")]
        [SerializeField, Range(0f, 30f)] private float angleJitter = 8f;
        [Tooltip("Largest random shift of a print from its ideal spot (world units).")]
        [SerializeField, Range(0f, 0.1f)] private float positionJitter = 0.025f;

        private readonly FootLoad load = new FootLoad();
        // Patches overlapped now, in the order they were entered, with the number of colliders inside each.
        private readonly List<SubstancePatch> patches = new List<SubstancePatch>();
        private readonly Dictionary<SubstancePatch, int> overlaps = new Dictionary<SubstancePatch, int>();
        private Vector2 anchor;
        private Vector2 lastPosition;
        private FootSide nextSide = FootSide.Left;

        public FootLoad Load => load;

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
            if (moved.sqrMagnitude > 4f * strideLength * strideLength)
            {
                anchor = position;
                return;
            }

            while ((position - anchor).sqrMagnitude >= strideLength * strideLength)
            {
                Vector2 direction = (position - anchor).normalized;
                anchor += direction * strideLength;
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
            Vector2 at = centre + left * (side == FootSide.Left ? sideOffset : -sideOffset)
                + Random.insideUnitCircle * positionJitter;
            float angle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg - 90f
                + Random.Range(-angleJitter, angleJitter);
            SubstanceProfile profile = load.Profile;
            field.Add(new TrackRecord(at.x, at.y, angle, profile.Kind, GetInstanceID(), foot, TrackShape.Footprint,
                side, now, strength, profile.PrintLifetime));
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
