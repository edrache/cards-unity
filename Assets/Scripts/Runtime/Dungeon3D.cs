using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>Builds the prototype's 3D view from the same XY cells and triggers used for play.</summary>
    [DefaultExecutionOrder(120)]
    public sealed class Dungeon3D : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Transform delver;
        [SerializeField] private Material atmosphere;
        [SerializeField] private Tilemap floor;
        [SerializeField] private Tilemap walls;
        [SerializeField] private Transform kit;
        [SerializeField] private Gym3D gym;
        [SerializeField] private Transform seal;
        [SerializeField] private Transform grate;
        [SerializeField] private Transform[] rubble;
        [SerializeField] private PressurePlateTrap plate;
        [SerializeField] private PoleContactFeedback feedback;

        // Unity imports the kit Y-up. Height on the existing board points towards negative Z.
        internal static readonly Quaternion Upright = Quaternion.Euler(-90, 0, 0);
        private static readonly int Focus = Shader.PropertyToID("_CryptFocus");
        private CryptSight sight;
        private DelverAim aim;
        private readonly List<Light> votives = new();
        private readonly List<Renderer> dressing = new();
        private Renderer plateModel;
        private PressurePlateTrap.TrapState lastState;
        private MaterialPropertyBlock tint;

        private void Awake()
        {
            var cameraData = view.GetUniversalAdditionalCameraData();
            cameraData.SetRenderer(0);
            cameraData.renderPostProcessing = true;
            cameraData.requiresColorTexture = true;
            cameraData.requiresDepthTexture = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var follow = view.GetComponent<CameraFollow>();
            follow.FrameBoard(floor.GetComponent<TilemapRenderer>().bounds, gym != null);
            view.backgroundColor = Color.black;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.reflectionIntensity = 0f;

            floor.GetComponent<DungeonDressing>().enabled = false;
            walls.GetComponent<WallVisibility>().enabled = false;
            floor.GetComponent<TilemapRenderer>().enabled = false;
            walls.GetComponent<TilemapRenderer>().enabled = false;
        }

        private void Start()
        {
            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>(true))
                if (!sprite.transform.IsChildOf(feedback.transform))
                    sprite.forceRenderingOff = true;

            sight = new CryptSight(walls);
            aim = delver.GetComponent<DelverAim>();
            var clearance = delver.GetComponent<Delver3D>().Clearance;
            sight.AddGate(grate.GetComponent<Collider2D>());
            BuildTiles(clearance);
            if (gym != null)
                gym.Build(this, delver.GetComponent<Delver3D>(), aim);
            else
                DressCrypt(clearance);
            // The life-size traveller needs clearance for the brim and candle.
            const float portalScale = 1.65f;
            foreach (var door in FindObjectsByType<Door>(FindObjectsSortMode.None))
            {
                if (door.gameObject.scene != gameObject.scene)
                    continue;
                foreach (var sprite in door.GetComponentsInChildren<SpriteRenderer>(true))
                    sprite.forceRenderingOff = true;
                sight.AddGate(door.Target);
                float width = door.Doorway.size.x / 1.5f;
                Transform frame = Place("Frame", door.transform);
                frame.localScale = new Vector3(width, portalScale, 1);
                MarkStone(frame, isDoorFrame: true);
                clearance.AddFrame(door, frame);
                Transform leaf = Place("Door", door.Target.transform);
                leaf.localScale = new Vector3(width, portalScale, 1);
                clearance.AddGate(leaf.GetComponent<Renderer>());
                if (gym != null) gym.DressDoor(door);
            }

            if (seal != null) clearance.AddProp(Place("Seal", seal));
            Transform track = Place("Track", transform);
            track.position = grate.position;
            clearance.AddProp(track);
            Transform bars = Place("Grate", grate);
            bars.localScale = new Vector3(1, portalScale, 1);
            bars.localRotation = Quaternion.Euler(0, 0, 90) * Upright;
            clearance.AddGate(bars.GetComponent<Renderer>());
            plateModel = Place("Plate", plate.transform).GetComponent<Renderer>();
            clearance.AddProp(plateModel.transform);
            foreach (var rock in rubble)
                if (rock != null) clearance.AddProp(Place("Rubble", rock));
        }

        internal Transform Place(string part, Transform parent)
        {
            var model = Instantiate(kit.Find(part), parent, false);
            model.SetLocalPositionAndRotation(Vector3.zero, Upright);
            return model;
        }

        private static void MarkStone(Transform model, bool isDoorFrame = false)
        {
            var stone = new MaterialPropertyBlock();
            stone.SetFloat("_Wall", isDoorFrame ? 2f : 1f);
            model.GetComponent<Renderer>().SetPropertyBlock(stone);
        }

        private void BuildTiles(PoleClearance clearance)
        {
            var field = new GameObject("Masonry").transform;
            field.SetParent(transform, false);
            var bounds = floor.cellBounds;
            // Undo the kit's XY flip and align the Blender contours to the cell origin.
            var shell = gym != null ? gym.Place("WallShell", field) : Place("WallShell", field);
            shell.SetPositionAndRotation(walls.GetCellCenterWorld(Vector3Int.zero),
                Quaternion.AngleAxis(180f, Vector3.forward) * Upright);
            MarkStone(shell);
            clearance.AddSurface(shell);

            if (gym != null)
            {
                gym.Pave(floor, field, kit);
                return;
            }

            // Near-square slabs with occasional wider replacements.
            var pavement = new GameObject("Flagstones");
            pavement.transform.SetParent(field, false);
            Vector3 start = floor.CellToWorld(bounds.min) + new Vector3(.18f, .18f);
            Vector3 end = floor.CellToWorld(bounds.max) - new Vector3(.18f, .18f);
            var paving = new MaterialPropertyBlock();
            paving.SetFloat("_Paving", 1f);
            var rng = new System.Random(287);
            int rows = Mathf.RoundToInt((end.y - start.y) / .45f);
            int columns = Mathf.RoundToInt((end.x - start.x) / .45f);
            float depth = (end.y - start.y) / rows;
            float pitch = (end.x - start.x) / columns;
            for (int row = 0; row < rows; row++)
            {
                float y = start.y + depth * row;
                float x = start.x;
                for (int col = 0; col < columns; col++)
                {
                    if (col + 1 < columns && rng.Next(14) == 0) col++;
                    float right = col == columns - 1 ? end.x
                        : start.x + pitch * (col + 1) + (rng.Next(5) - 2) * .009f;
                    float width = right - x;
                    var slab = Place("Floor" + rng.Next(6), pavement.transform);
                    slab.GetComponent<Renderer>().SetPropertyBlock(paving);
                    slab.localScale = new Vector3(width * 2, 1f, depth * 2);
                    slab.position = new Vector3(x + width * .5f, y + depth * .5f, 0);
                    x = right;
                }
            }
            StaticBatchingUtility.Combine(pavement);
        }

        private void DressCrypt(PoleClearance clearance)
        {
            var props = new GameObject("Ossuary").transform;
            props.SetParent(transform, false);
            void Prop(string part, float x, float y, float yaw = 0)
            {
                Transform model = Place(part, props);
                model.SetPositionAndRotation(new Vector3(x, y, 0), Quaternion.AngleAxis(yaw, Vector3.forward) * Upright);
                if (part == "Shutter" || part == "Ladder")
                    clearance.AddSurface(model);
                else
                    clearance.AddProp(model);
                dressing.Add(model.GetComponent<Renderer>());
            }
            void Candles(float x, float y)
            {
                Prop("Candles", x, y);
                // A wide pool below each flame needs one shadow map instead of six.
                var candle = AddSpot("Votive", x, y, .43f, 1.48f, .67f, new Color(1f, .72f, .42f));
                candle.spotAngle = 154f;
                candle.innerSpotAngle = 104f;
                votives.Add(candle);
            }

            Prop("Shutter", -3.27f, -.06f);
            Prop("Shutter", -1.32f, 2.94f);
            Prop("Ladder", -4.46f, 2.92f);
            Prop("Ladder", -2.09f, 2.92f);
            Prop("Crate", -.03f, 2.69f, -6);
            Prop("Crate", -3.71f, -.30f, 4);
            Prop("Crate", 4.77f, 1.77f, 11);
            Prop("Barrel0", -2.72f, -.315f, 33);
            Prop("Barrel1", -3.1f, -.29f);
            Prop("Bones1", -3.16f, -.64f, -23);
            Prop("Bones0", -4.78f, -1.02f, 65);
            Prop("Bones2", -2.4f, -2.79f, 12);
            Prop("Bones0", -4.13f, -.34f, -41);
            Prop("Bones1", -2.21f, -.53f, -65);
            Prop("Rubble", -1.86f, -.43f, 21);
            Prop("Bones1", -.72f, 2.64f, -139);
            Prop("Bones1", .48f, -1.24f, -74);
            Prop("Barrel1", .53f, -1.92f, 14);
            Prop("Barrel0", .48f, -2.33f, 39);
            Prop("Bones2", 1.68f, 1.64f, 76);
            Prop("Bones1", 4.77f, 2.56f, -8);
            Prop("Barrel0", 3.03f, 2.57f);
            Prop("Bones1", -1.48f, -2.41f, 27);
            Prop("Bones2", -.92f, -2.15f, 53);
            Prop("Bones0", -2.12f, .37f, 45);
            Prop("Bones1", .38f, 1.34f, -50);
            Prop("Rubble", -3.64f, -.61f);
            Prop("Rubble", -4.77f, -.76f);
            // Keep the passage clear between the threshold and grate.
            Prop("Crate", 1.87f, 2.68f, -8);
            Prop("Barrel1", 2.39f, 2.72f, 19);
            Prop("Bones0", 2.18f, 2.29f, -62);
            Prop("Rubble", 3.19f, -1.78f, -19);
            Prop("Barrel0", 4.77f, -2.63f, -13);
            Prop("Barrel1", 4.33f, -2.70f, 32);
            Prop("Bones1", 4.69f, -2.27f, 61);
            Prop("Bones0", -3.72f, 1.13f, -38);
            Prop("Bones2", -3.19f, 1.45f, 9);
            Prop("Rubble", -4.67f, 2.39f, 51);

            Candles(-4.92f, -1.37f);
            Candles(-2.01f, -2.87f);
            Candles(1.69f, 2.15f);
            Candles(1.63f, -1.34f);
            Candles(4.24f, .78f);
            Candles(-2.02f, 1.05f);

            var ice = new Color(.62f, .9f, 1f);
            // Positions also drive the depth-tested shafts in the atmosphere pass.
            var shafts = new[] { new Vector4(-4.58f, .28f, .93f, 1.26f),
                new Vector4(-1.64f, 2.16f, 1.10f, .74f), new Vector4(3.85f, -2.44f, .89f, .77f) };
            foreach (Vector4 shaft in shafts)
            {
                // One shadow projection per skylight keeps the lantern shadows sharp.
                const float height = 3.5f;
                var light = AddSpot("Fissure", shaft.x + height * .10f, shaft.y + height * .18f,
                    height, 5.3f, 19f * shaft.w, ice);
                light.transform.rotation = Quaternion.LookRotation(new Vector3(-.10f, -.18f, 1f));
                light.spotAngle = 78f;
                light.innerSpotAngle = 29f;
            }
            SetAtmosphere(shafts);
        }

        internal Renderer SetAtmosphere(Vector4[] shafts)
        {
            var air = GameObject.CreatePrimitive(PrimitiveType.Quad);
            air.name = "Dust and light shafts";
            Destroy(air.GetComponent<Collider>());
            air.transform.SetParent(view.transform, false);
            air.transform.localPosition = Vector3.forward * (view.nearClipPlane + 1f);
            var surface = air.GetComponent<Renderer>();
            surface.sharedMaterial = atmosphere;
            var dust = new MaterialPropertyBlock();
            dust.SetVectorArray("_Shafts", shafts);
            dust.SetFloat("_SouthEdge", walls.CellToWorld(walls.cellBounds.min).y);
            surface.SetPropertyBlock(dust);
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.allowOcclusionWhenDynamic = false;

            var volume = air.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var vignette = volume.profile.Add<Vignette>();
            vignette.intensity.Override(.24f);
            vignette.smoothness.Override(.53f);
            volume.profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grain = volume.profile.Add<FilmGrain>();
            grain.intensity.Override(.45f);
            grain.response.Override(.5f);
            return surface;
        }

        internal Light AddSpot(string label, float x, float y, float height, float range, float intensity, Color color)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = new Vector3(x, y, -height);
            light.type = LightType.Spot;
            light.shadows = LightShadows.Soft;
            light.shadowNearPlane = .05f;
            light.shadowBias = .035f;
            light.shadowNormalBias = .12f;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            return light;
        }

        // Cull small static decorations before the shadow and colour passes.
        // Leave the exact contour of a partially visible mesh to Crypt.shader.
        private bool CanSeeProp(Bounds bounds)
        {
            if (aim.HasClearPath(bounds.center))
                return true;

            Vector2 min = bounds.min, max = bounds.max;
            return aim.HasClearPath(min) || aim.HasClearPath(max)
                || aim.HasClearPath(new Vector2(min.x, max.y))
                || aim.HasClearPath(new Vector2(max.x, min.y));
        }

        private void OnDestroy() => sight?.Release();

        private void LateUpdate()
        {
            Shader.SetGlobalVector(Focus, delver.position);
            sight.Publish(delver.position, view);
            // The shadow atlas can omit a small light. A candle behind a
            // closed door must never project a pool through the stone.
            foreach (Light candle in votives)
                candle.enabled = aim.HasClearPath(candle.transform.position);

            foreach (Renderer prop in dressing)
                prop.forceRenderingOff = !CanSeeProp(prop.bounds);

            if (plate.State == lastState)
                return;

            lastState = plate.State;
            tint ??= new MaterialPropertyBlock();
            tint.Clear();
            if (lastState != PressurePlateTrap.TrapState.Armed)
                tint.SetColor("_BaseColor", lastState == PressurePlateTrap.TrapState.Wedged
                    ? new Color(.15f, .9f, .48f) : new Color(.9f, .22f, .12f));
            plateModel.SetPropertyBlock(tint);
        }
    }
}
