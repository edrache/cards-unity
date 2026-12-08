using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Lays a ready-made trail of oil footprints when play starts, so a test fuse exists without walking it.
    /// Prints alternate feet and point along the trail; they fade like any other oil print.
    /// </summary>
    public sealed class OilTrailSeed : MonoBehaviour, IResettable
    {
        [SerializeField] private TrackField field;
        [SerializeField] private SubstanceDefinition oil;
        [Tooltip("World positions of the prints, in walking order.")]
        [SerializeField] private Vector2[] points = new Vector2[0];

        private void Start()
        {
            Lay();
        }

        /// <summary>Lays the trail again; old oil prints are the fire field's to clear first.</summary>
        public void ResetToStart()
        {
            Lay();
        }

        private void Lay()
        {
            if (field == null || oil == null || points.Length == 0)
                return;

            double now = Time.timeAsDouble;
            SubstanceProfile profile = oil.Profile;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 next = i + 1 < points.Length ? points[i + 1] : points[i] + (points[i] - points[Mathf.Max(0, i - 1)]);
                Vector2 forward = next - points[i];
                float angle = forward.sqrMagnitude > 0f ? Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg - 90f : 0f;
                FootSide side = i % 2 == 0 ? FootSide.Left : FootSide.Right;
                field.Add(new TrackRecord(points[i].x, points[i].y, angle, profile.Kind, GetInstanceID(), FootKind.Boot,
                    TrackShape.Footprint, side, now, 1f, profile.PrintLifetime));
            }
        }
    }
}
