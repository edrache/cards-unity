using System.Collections.Generic;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Owns the scene's <see cref="TrackLog"/> and draws it: one pooled, lit sprite per print, so prints show
    /// only where a light falls. The log is the truth; the sprites are rebuilt from it every frame.
    /// </summary>
    public sealed class TrackField : MonoBehaviour
    {
        [SerializeField] private Sprite printSprite;
        [SerializeField] private Sprite smearSprite;
        [Tooltip("Lit sprite material, so prints are dark outside the lantern's light.")]
        [SerializeField] private Material material;
        [Tooltip("Colour of each substance's prints.")]
        [SerializeField] private SubstanceDefinition[] substances = new SubstanceDefinition[0];
        [SerializeField] private int sortingOrder = 1;
        [Tooltip("Size of a print relative to its sprite.")]
        [SerializeField, Range(0.5f, 3f)] private float printScale = 1.3f;
        [SerializeField, Min(1)] private int capacity = TrackLog.DefaultCapacity;
        [Tooltip("Oil prints hold fuel for this fire field. Optional.")]
        [SerializeField] private FireField fire;

        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        private readonly Dictionary<SubstanceKind, Color> colors = new Dictionary<SubstanceKind, Color>();
        private readonly List<TrackRecord> removed = new List<TrackRecord>();
        internal GymEffects Effects { get; set; }
        private TrackLog log;
        private int shown;

        public TrackLog Log => log ??= new TrackLog(capacity);

        private void Awake()
        {
            foreach (SubstanceDefinition substance in substances)
            {
                if (substance != null)
                    colors[substance.Kind] = substance.Color;
            }
        }

        public void Add(TrackRecord record)
        {
            if (fire == null)
            {
                Log.Add(record);
                return;
            }

            removed.Clear();
            Log.Add(record, removed);
            fire.AddPrintFuel(record);
            ReturnFuel();
        }

        private void ReturnFuel()
        {
            foreach (TrackRecord print in removed)
                fire.RemovePrintFuel(print);
            removed.Clear();
        }

        private void LateUpdate()
        {
            double now = Time.timeAsDouble;
            if (fire == null)
            {
                Log.Expire(now);
            }
            else
            {
                removed.Clear();
                Log.Expire(now, removed);
                ReturnFuel();
            }

            IReadOnlyList<TrackRecord> records = Log.Records;
            for (int i = 0; i < records.Count; i++)
            {
                TrackRecord record = records[i];
                SpriteRenderer print = i < pool.Count ? pool[i] : Grow();
                print.transform.SetPositionAndRotation(new Vector3(record.X, record.Y, 0f),
                    Quaternion.Euler(0f, 0f, record.AngleDegrees));
                bool smear = record.Shape == TrackShape.Smear;
                print.sprite = smear ? smearSprite : printSprite;
                // Keep the footprint in world units independent of the atlas resolution.
                print.size = smear ? new Vector2(.25f, .125f) : new Vector2(.125f, .21875f);
                print.flipX = record.Side == FootSide.Right;
                Color color = colors.TryGetValue(record.Substance, out Color tint) ? tint : Color.white;
                color.a *= TrackLog.Opacity(record, now);
                print.color = color;
                Effects?.Print(i, print, smear);
                if (!print.enabled)
                    print.enabled = true;
            }

            for (int i = records.Count; i < shown; i++)
                pool[i].enabled = false;
            Effects?.HidePrints(records.Count, shown);
            shown = records.Count;
        }

        private SpriteRenderer Grow()
        {
            var print = new GameObject($"Print {pool.Count}").AddComponent<SpriteRenderer>();
            print.transform.SetParent(transform, false);
            print.sharedMaterial = material;
            print.sortingOrder = sortingOrder;
            print.drawMode = SpriteDrawMode.Sliced;
            print.transform.localScale = Vector3.one * printScale;
            pool.Add(print);
            return print;
        }
    }
}
