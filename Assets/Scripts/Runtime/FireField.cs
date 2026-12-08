using System;
using System.Collections.Generic;
using OsrDungeon.Generation;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OsrDungeon
{
    /// <summary>
    /// Owns the scene's <see cref="FireGrid"/> and shows it. Oil patches and oil prints put fuel into 0.5-unit
    /// cells (the Gym's tiles); anything with a flame calls <see cref="TryIgnite"/>. Burning cells get an unlit
    /// flame, a shared light per 2×2 block and a crackle loop; burnt cells keep a scorch mark, lose their oil
    /// prints, and an oil patch whose every cell has burned stops soaking feet.
    /// </summary>
    public sealed class FireField : MonoBehaviour
    {
        public const float CellSize = 0.5f;

        [SerializeField] private FireProfile profile;
        [Tooltip("Oil patches that hold fuel. Patches of other substances are ignored.")]
        [SerializeField] private SubstancePatch[] oilPatches = new SubstancePatch[0];
        [Tooltip("Prints that burn are removed from this field's log. Optional.")]
        [SerializeField] private TrackField tracks;
        [Tooltip("Lit sprite material for scorch marks, so they are dark outside the light.")]
        [SerializeField] private Material litMaterial;
        [Tooltip("Flames draw here; scorch one below. Prints are at -1, characters above 0.")]
        [SerializeField] private int sortingOrder;

        private readonly List<FireCellChange> changes = new List<FireCellChange>();
        private readonly List<TrackRecord> burntPrints = new List<TrackRecord>();
        private readonly Dictionary<GridPoint, SpriteRenderer> flames = new Dictionary<GridPoint, SpriteRenderer>();
        private readonly Stack<SpriteRenderer> sparePool = new Stack<SpriteRenderer>();
        private readonly Dictionary<GridPoint, SpriteRenderer> scorches = new Dictionary<GridPoint, SpriteRenderer>();
        private readonly List<Light2D> lights = new List<Light2D>();
        private readonly Dictionary<GridPoint, Vector3> lightBlocks = new Dictionary<GridPoint, Vector3>();
        private readonly Dictionary<GridPoint, List<SubstancePatch>> patchesByCell = new Dictionary<GridPoint, List<SubstancePatch>>();
        private readonly Dictionary<SubstancePatch, HashSet<GridPoint>> unburnt = new Dictionary<SubstancePatch, HashSet<GridPoint>>();
        private FireGrid grid;
        private AudioSource loop;
        private double lastIgniteSound = double.NegativeInfinity;

        public static GridPoint CellOf(Vector2 world) =>
            new GridPoint(Mathf.FloorToInt(world.x / CellSize), Mathf.FloorToInt(world.y / CellSize));

        public static Vector2 CentreOf(GridPoint cell) =>
            new Vector2((cell.X + 0.5f) * CellSize, (cell.Y + 0.5f) * CellSize);

        /// <summary>Fuel an oil print adds: less for a faint print, but always enough to burn one spread delay.</summary>
        public static double PrintFuel(FireProfile profile, float strength) =>
            Math.Max(profile.FuelPerPrint * Mathf.Clamp01(strength), profile.SpreadDelay * profile.BurnRate);

        private FireGrid Grid => grid ??= new FireGrid(profile.Settings);

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(FireProfile)}", this);
                enabled = false;
            }
        }

        private void Start()
        {
            // Patch colliders must be where their transforms say before cells are tested against them.
            Physics2D.SyncTransforms();
            foreach (SubstancePatch patch in oilPatches)
            {
                if (patch == null || !patch.isActiveAndEnabled || patch.Definition == null
                    || patch.Definition.Kind != SubstanceKind.Oil || !patch.TryGetComponent(out Collider2D area))
                    continue;

                var cells = new HashSet<GridPoint>();
                Bounds bounds = area.bounds;
                GridPoint min = CellOf(bounds.min);
                GridPoint max = CellOf(bounds.max);
                for (int x = min.X; x <= max.X; x++)
                for (int y = min.Y; y <= max.Y; y++)
                {
                    var cell = new GridPoint(x, y);
                    if (!area.OverlapPoint(CentreOf(cell)))
                        continue;

                    cells.Add(cell);
                    Grid.AddFuel(cell, profile.FuelPerPatchCell);
                    if (!patchesByCell.TryGetValue(cell, out List<SubstancePatch> owners))
                        patchesByCell[cell] = owners = new List<SubstancePatch>();
                    owners.Add(patch);
                }

                if (cells.Count > 0)
                    unburnt[patch] = cells;
            }
        }

        public bool TryIgnite(Vector2 world)
        {
            return isActiveAndEnabled && Grid.Ignite(CellOf(world), Time.timeAsDouble);
        }

        public bool IsBurningAt(Vector2 world)
        {
            return isActiveAndEnabled && Grid.IsBurning(CellOf(world));
        }

        public bool HasFuelAt(Vector2 world)
        {
            return isActiveAndEnabled && Grid.StateOf(CellOf(world)) == FireCellState.Fresh;
        }

        public void AddPrintFuel(in TrackRecord print)
        {
            if (profile != null && print.Substance == SubstanceKind.Oil)
                Grid.AddFuel(CellOf(new Vector2(print.X, print.Y)), PrintFuel(profile, print.Strength));
        }

        /// <summary>A print that faded or was dropped takes its fuel with it, so no fuel lies where nothing shows.</summary>
        public void RemovePrintFuel(in TrackRecord print)
        {
            if (profile != null && print.Substance == SubstanceKind.Oil)
                Grid.RemoveFuel(CellOf(new Vector2(print.X, print.Y)), PrintFuel(profile, print.Strength));
        }

        private void Update()
        {
            double now = Time.timeAsDouble;
            Grid.Advance(now);
            changes.Clear();
            Grid.DrainChanges(changes);
            foreach (FireCellChange change in changes)
            {
                switch (change.State)
                {
                    case FireCellState.Burning:
                        ShowFlame(change.Cell);
                        if (now - lastIgniteSound > 0.15)
                        {
                            lastIgniteSound = now;
                            SoundEffects.PlayRandom(this, profile.IgniteSounds, profile.MixerGroup);
                        }
                        break;
                    case FireCellState.Burnt:
                        HideFlame(change.Cell);
                        BurnCell(change.Cell);
                        break;
                    default:
                        HideFlame(change.Cell);
                        break;
                }
            }

            AnimateFlames((float)now);
            UpdateLights((float)now);
            UpdateLoop();
        }

        private void BurnCell(GridPoint cell)
        {
            ShowScorch(cell);
            if (tracks != null)
            {
                burntPrints.Clear();
                tracks.Log.RemoveWhere(print => print.Substance == SubstanceKind.Oil
                    && CellOf(new Vector2(print.X, print.Y)) == cell, burntPrints);
            }

            if (!patchesByCell.TryGetValue(cell, out List<SubstancePatch> owners))
                return;

            foreach (SubstancePatch patch in owners)
            {
                if (unburnt.TryGetValue(patch, out HashSet<GridPoint> left) && left.Remove(cell) && left.Count == 0)
                    patch.BurnOut();
            }
        }

        private void ShowFlame(GridPoint cell)
        {
            if (flames.ContainsKey(cell))
                return;

            SpriteRenderer flame = sparePool.Count > 0 ? sparePool.Pop() : NewRenderer("Flame", profile.FlameMaterial, sortingOrder);
            int seed = cell.GetHashCode();
            var random = new System.Random(seed);
            Vector2 centre = CentreOf(cell);
            // Flames stand on the bottom of their cell, nudged so a pool does not look like a grid.
            flame.transform.position = new Vector3(centre.x + (float)(random.NextDouble() - 0.5) * 0.15f,
                centre.y - CellSize * 0.4f + (float)random.NextDouble() * 0.1f, 0f);
            flame.transform.localScale = Vector3.one * profile.FlameScale * (0.85f + (float)random.NextDouble() * 0.3f);
            flame.enabled = true;
            flames[cell] = flame;
        }

        private void HideFlame(GridPoint cell)
        {
            if (!flames.TryGetValue(cell, out SpriteRenderer flame))
                return;

            flame.enabled = false;
            flames.Remove(cell);
            sparePool.Push(flame);
        }

        private void ShowScorch(GridPoint cell)
        {
            if (scorches.ContainsKey(cell) || profile.Scorch == null)
                return;

            SpriteRenderer scorch = NewRenderer("Scorch", litMaterial, sortingOrder - 1);
            scorch.sprite = profile.Scorch;
            var random = new System.Random(cell.GetHashCode() * 31);
            Vector2 centre = CentreOf(cell);
            scorch.transform.SetPositionAndRotation(new Vector3(centre.x, centre.y, 0f),
                Quaternion.Euler(0f, 0f, (float)(random.NextDouble() * 30.0 - 15.0)));
            scorch.enabled = true;
            scorches[cell] = scorch;
        }

        private void AnimateFlames(float now)
        {
            Sprite[] frames = profile.FlameFrames;
            if (frames == null || frames.Length == 0)
                return;

            foreach (KeyValuePair<GridPoint, SpriteRenderer> pair in flames)
            {
                int offset = pair.Key.GetHashCode() & 0xff;
                pair.Value.sprite = frames[(int)(now * profile.FlameFps + offset) % frames.Length];
            }
        }

        private void UpdateLights(float now)
        {
            lightBlocks.Clear();
            foreach (GridPoint cell in Grid.BurningCells)
            {
                var block = new GridPoint(Mathf.FloorToInt(cell.X / 2f), Mathf.FloorToInt(cell.Y / 2f));
                Vector2 centre = CentreOf(cell);
                lightBlocks.TryGetValue(block, out Vector3 sum);
                lightBlocks[block] = sum + new Vector3(centre.x, centre.y, 1f);
            }

            int used = 0;
            foreach (KeyValuePair<GridPoint, Vector3> pair in lightBlocks)
            {
                Light2D light = used < lights.Count ? lights[used] : NewLight();
                Vector3 sum = pair.Value;
                light.transform.position = new Vector3(sum.x / sum.z, sum.y / sum.z, 0f);
                float flicker = 0.9f + 0.2f * Mathf.PerlinNoise(now * 6f, pair.Key.X * 1.7f + pair.Key.Y * 3.1f);
                light.intensity = profile.LightIntensity * flicker;
                light.color = profile.LightColor;
                light.pointLightOuterRadius = profile.LightRadius;
                light.enabled = true;
                used++;
            }

            for (int i = used; i < lights.Count; i++)
                lights[i].enabled = false;
        }

        private void UpdateLoop()
        {
            int burning = flames.Count;
            if (profile.BurningLoop == null)
                return;

            if (loop == null)
            {
                loop = gameObject.AddComponent<AudioSource>();
                loop.clip = profile.BurningLoop;
                loop.loop = true;
                loop.playOnAwake = false;
                loop.spatialBlend = 0f;
                loop.outputAudioMixerGroup = profile.MixerGroup;
            }

            loop.volume = Mathf.Clamp01((float)burning / profile.LoopFullAtCells);
            if (burning > 0 && !loop.isPlaying)
                loop.Play();
            else if (burning == 0 && loop.isPlaying)
                loop.Stop();
        }

        private SpriteRenderer NewRenderer(string label, Material material, int order)
        {
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return renderer;
        }

        private Light2D NewLight()
        {
            var light = new GameObject("Fire Light").AddComponent<Light2D>();
            light.transform.SetParent(transform, false);
            light.lightType = Light2D.LightType.Point;
            light.pointLightInnerRadius = 0.2f;
            light.falloffIntensity = 0.6f;
            lights.Add(light);
            return light;
        }
    }
}
