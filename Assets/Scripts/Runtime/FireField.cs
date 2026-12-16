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
    /// flame above a ground sprite, a shared light per 2×2 block and a crackle loop. In its last
    /// <see cref="FireProfile.DyingSeconds"/> a cell's flame, light and share of the crackle shrink; where the last
    /// flame dies a burnout sound plays. Burnt cells keep a scorch mark, lose their oil prints, and an oil patch
    /// whose every cell has burned stops soaking feet.
    /// </summary>
    public sealed class FireField : MonoBehaviour, IResettable
    {
        public const float CellSize = 0.5f;

        [SerializeField] private FireProfile profile;
        [Tooltip("Oil patches that hold fuel. Patches of other substances are ignored.")]
        [SerializeField] private SubstancePatch[] oilPatches = new SubstancePatch[0];
        [Tooltip("Prints that burn are removed from this field's log. Optional.")]
        [SerializeField] private TrackField tracks;
        [Tooltip("Lit sprite material for scorch marks, so they are dark outside the light.")]
        [SerializeField] private Material litMaterial;
        [Tooltip("Flames draw here; burning ground and scorch one below. Prints are at -1, characters above 0.")]
        [SerializeField] private int sortingOrder;

        private readonly List<FireCellChange> changes = new List<FireCellChange>();
        private readonly List<TrackRecord> burntPrints = new List<TrackRecord>();
        private readonly Dictionary<GridPoint, FireVisual> flames = new Dictionary<GridPoint, FireVisual>();
        private readonly Stack<FireVisual> sparePool = new Stack<FireVisual>();
        private readonly Dictionary<GridPoint, SpriteRenderer> scorches = new Dictionary<GridPoint, SpriteRenderer>();
        private readonly List<Light2D> lights = new List<Light2D>();
        private readonly Dictionary<GridPoint, Vector4> lightBlocks = new Dictionary<GridPoint, Vector4>();
        private readonly Dictionary<GridPoint, List<SubstancePatch>> patchesByCell = new Dictionary<GridPoint, List<SubstancePatch>>();
        private readonly Dictionary<SubstancePatch, HashSet<GridPoint>> unburnt = new Dictionary<SubstancePatch, HashSet<GridPoint>>();
        internal GymEffects Effects { get; set; }
        private FireGrid grid;
        private AudioSource loop;
        private double lastIgniteSound = double.NegativeInfinity;
        private double lastBurnoutSound = double.NegativeInfinity;

        private sealed class FireVisual
        {
            public FireVisual(SpriteRenderer flame, SpriteRenderer ground)
            {
                Flame = flame;
                Ground = ground;
            }

            public SpriteRenderer Flame { get; }
            public SpriteRenderer Ground { get; }
            public float BaseScale { get; set; }
        }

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
            FuelPatches();
        }

        /// <summary>
        /// Back to the start of play: every flame, light, scorch and crackle gone, burnt oil patches back and
        /// fuelled again, and all oil prints removed (a seeded fuse lays itself again after this).
        /// </summary>
        public void ResetToStart()
        {
            foreach (GridPoint cell in new List<GridPoint>(flames.Keys))
                HideFlame(cell);
            foreach (SpriteRenderer scorch in scorches.Values)
            {
                if (scorch != null)
                    Destroy(scorch.gameObject);
            }

            scorches.Clear();
            foreach (Light2D light in lights)
                light.enabled = false;
            if (loop != null)
                loop.Stop();

            // A new grid holds no fuel, so the prints below go without taking fuel back.
            grid = null;
            changes.Clear();
            if (tracks != null)
            {
                burntPrints.Clear();
                tracks.Log.RemoveWhere(print => print.Substance == SubstanceKind.Oil, burntPrints);
            }

            foreach (SubstancePatch patch in oilPatches)
            {
                if (patch != null && !patch.enabled && patch.Definition != null && patch.Definition.Kind == SubstanceKind.Oil)
                    patch.Restore();
            }

            patchesByCell.Clear();
            unburnt.Clear();
            FuelPatches();
        }

        private void FuelPatches()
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
                        if (!HasBurningNeighbour(change.Cell) && now - lastBurnoutSound > 0.3)
                        {
                            lastBurnoutSound = now;
                            SoundEffects.PlayRandom(this, profile.BurnoutSounds, profile.MixerGroup);
                        }
                        break;
                    default:
                        HideFlame(change.Cell);
                        break;
                }
            }

            AnimateFlames(now);
            UpdateLights(now);
            UpdateLoop(now);
        }

        /// <summary>0..1: how big the fire in a cell still is (shrinks over its last seconds of fuel).</summary>
        private float StrengthOf(GridPoint cell, double now) =>
            Grid.FlameStrengthAt(cell, now, profile.DyingSeconds);

        private bool HasBurningNeighbour(GridPoint cell)
        {
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                if ((x != 0 || y != 0) && Grid.IsBurning(new GridPoint(cell.X + x, cell.Y + y)))
                    return true;
            }

            return false;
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

            FireVisual visual = sparePool.Count > 0 ? sparePool.Pop() : new FireVisual(
                NewRenderer("Flame", profile.FlameMaterial, sortingOrder),
                NewRenderer("Burning Ground", profile.FlameMaterial, sortingOrder - 1));
            SpriteRenderer flame = visual.Flame;
            int seed = cell.GetHashCode();
            var random = new System.Random(seed);
            Vector2 centre = CentreOf(cell);
            // Flames stand on the bottom of their cell, nudged so a pool does not look like a grid.
            flame.transform.position = new Vector3(centre.x + (float)(random.NextDouble() - 0.5) * 0.15f,
                centre.y - CellSize * 0.4f + (float)random.NextDouble() * 0.1f, 0f);
            // Sprites pivot at the bottom, so a shrinking flame stays on the floor.
            visual.BaseScale = profile.FlameScale * (0.85f + (float)random.NextDouble() * 0.3f);
            flame.transform.localScale = Vector3.one * visual.BaseScale;
            flame.enabled = true;

            SpriteRenderer ground = visual.Ground;
            ground.sprite = profile.BurningGround;
            ground.enabled = ground.sprite != null;
            if (ground.enabled)
            {
                Vector3 spriteSize = ground.sprite.bounds.size;
                ground.transform.position = centre;
                ground.transform.localScale = new Vector3(CellSize / spriteSize.x, CellSize / spriteSize.y, 1f);
            }

            Effects?.ShowFlame(visual.Flame, visual.Ground);
            flames[cell] = visual;
        }

        private void HideFlame(GridPoint cell)
        {
            if (!flames.Remove(cell, out FireVisual visual))
                return;

            visual.Flame.enabled = false;
            visual.Ground.enabled = false;
            sparePool.Push(visual);
        }

        private void ShowScorch(GridPoint cell)
        {
            if (scorches.ContainsKey(cell) || profile.Scorch == null)
                return;

            SpriteRenderer scorch = NewRenderer("Scorch", litMaterial, sortingOrder - 1);
            scorch.sprite = profile.Scorch;
            scorch.drawMode = SpriteDrawMode.Sliced;
            scorch.size = Vector2.one * CellSize;
            var random = new System.Random(cell.GetHashCode() * 31);
            Vector2 centre = CentreOf(cell);
            scorch.transform.SetPositionAndRotation(new Vector3(centre.x, centre.y, 0f),
                Quaternion.Euler(0f, 0f, (float)(random.NextDouble() * 30.0 - 15.0)));
            scorch.enabled = true;
            Effects?.Scorch(scorch);
            scorches[cell] = scorch;
        }

        private void AnimateFlames(double now)
        {
            Sprite[] frames = profile.FlameFrames;
            bool animate = frames != null && frames.Length > 0;
            foreach (KeyValuePair<GridPoint, FireVisual> pair in flames)
            {
                FireVisual visual = pair.Value;
                float strength = StrengthOf(pair.Key, now);
                float size = Mathf.Lerp(profile.DyingFlameScale, 1f, strength);
                visual.Flame.transform.localScale = Vector3.one * (visual.BaseScale * size);
                if (visual.Ground.enabled)
                    visual.Ground.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.8f, strength));
                if (!animate)
                    continue;

                int offset = pair.Key.GetHashCode() & 0xff;
                visual.Flame.sprite = frames[(int)(now * profile.FlameFps + offset) % frames.Length];
            }
        }

        private void UpdateLights(double now)
        {
            // Per block: summed centres (x, y), cell count (z) and the strongest flame (w).
            lightBlocks.Clear();
            foreach (GridPoint cell in Grid.BurningCells)
            {
                var block = new GridPoint(Mathf.FloorToInt(cell.X / 2f), Mathf.FloorToInt(cell.Y / 2f));
                Vector2 centre = CentreOf(cell);
                lightBlocks.TryGetValue(block, out Vector4 sum);
                lightBlocks[block] = new Vector4(sum.x + centre.x, sum.y + centre.y, sum.z + 1f,
                    Mathf.Max(sum.w, StrengthOf(cell, now)));
            }

            int used = 0;
            foreach (KeyValuePair<GridPoint, Vector4> pair in lightBlocks)
            {
                Light2D light = used < lights.Count ? lights[used] : NewLight();
                Vector4 sum = pair.Value;
                light.transform.position = new Vector3(sum.x / sum.z, sum.y / sum.z, 0f);
                ApplyFireLight(light, profile, sum.w, now, pair.Key.X * 1.7f + pair.Key.Y * 3.1f);
                light.enabled = true;
                used++;
            }

            for (int i = used; i < lights.Count; i++)
                lights[i].enabled = false;
        }

        private void UpdateLoop(double now)
        {
            int burning = flames.Count;
            float loudness = 0f;
            foreach (GridPoint cell in flames.Keys)
                loudness += StrengthOf(cell, now);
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

            // Dying cells count for less, so the crackle fades out with the flames.
            loop.volume = Mathf.Clamp01(loudness / profile.LoopFullAtCells);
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
            Light2D light = NewFireLight(transform);
            Effects?.AddLight(light);
            lights.Add(light);
            return light;
        }

        /// <summary>A point light for fire, child of <paramref name="parent"/>; <see cref="ApplyFireLight"/> sets it.</summary>
        public static Light2D NewFireLight(Transform parent)
        {
            var light = new GameObject("Fire Light").AddComponent<Light2D>();
            light.transform.SetParent(parent, false);
            light.lightType = Light2D.LightType.Point;
            light.falloffIntensity = 0.6f;
            light.shadowsEnabled = true;
            light.shadowIntensity = 1f;
            return light;
        }

        /// <summary>
        /// Sets a fire light for a flame of the given strength (0..1): at full strength it is the profile's light;
        /// a dying fire dims, shrinks and flickers harder.
        /// </summary>
        public static void ApplyFireLight(Light2D light, FireProfile profile, float strength, double now, float seed)
        {
            float flickerDepth = Mathf.Lerp(0.6f, 0.2f, strength);
            float noise = Mathf.PerlinNoise((float)now * Mathf.Lerp(12f, 6f, strength), seed);
            float flicker = 1f - flickerDepth * 0.5f + flickerDepth * noise;
            float size = Mathf.Lerp(0.4f, 1f, strength);
            light.intensity = profile.LightIntensity * flicker * Mathf.Lerp(0.15f, 1f, strength);
            light.color = profile.LightColor;
            light.pointLightOuterRadius = profile.LightRadius * size;
            light.pointLightInnerRadius = Mathf.Min(profile.LightInnerRadius * size, light.pointLightOuterRadius * 0.9f);
        }
    }
}
