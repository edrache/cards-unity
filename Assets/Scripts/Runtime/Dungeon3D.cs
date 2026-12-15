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
        [SerializeField] private Transform seal;
        [SerializeField] private Transform grate;
        [SerializeField] private Transform[] rubble;
        [SerializeField] private PressurePlateTrap plate;
        [SerializeField] private PoleContactFeedback feedback;

        // Unity imports the kit Y-up. Height on the existing board points towards negative Z.
        internal static readonly Quaternion Upright = Quaternion.Euler(-90, 0, 0);
        private static readonly int Focus = Shader.PropertyToID("_CryptFocus");
        private Vector3 previousPosition, previousRight;
        private float cutawayPhase;
        private CryptSight sight;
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
            follow.EnableOrbit(floor.GetComponent<TilemapRenderer>().bounds);
            delver.GetComponent<DelverAim>().Orbit = follow;
            previousPosition = delver.position;
            previousRight = view.transform.right;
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
            var clearance = delver.GetComponent<Delver3D>().Clearance;
            foreach (Vector4 wall in sight.Walls)
                clearance.AddWall(new Vector3(wall.x, wall.y), new Vector3(wall.z, wall.w));
            sight.AddGate(grate.GetComponent<Collider2D>());
            BuildTiles();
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
                clearance.AddFrame(door, portalScale);
                float width = door.Doorway.size.x / 1.5f;
                Place("Frame", door.transform).localScale = new Vector3(width, portalScale, 1);
                Transform leaf = Place("Door", door.Target.transform);
                leaf.localScale = new Vector3(width, portalScale, 1);
                clearance.AddGate(leaf.GetComponent<Renderer>());
            }

            clearance.AddProp(Place("Seal", seal));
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
                clearance.AddProp(Place("Rubble", rock));
        }

        private Transform Place(string part, Transform parent)
        {
            var model = Instantiate(kit.Find(part), parent, false);
            model.SetLocalPositionAndRotation(Vector3.zero, Upright);
            return model;
        }

        private void BuildTiles()
        {
            var field = new GameObject("Masonry").transform;
            field.SetParent(transform, false);
            var bounds = floor.cellBounds;
            // Undo the kit's XY flip and align the Blender contours to the cell origin.
            var shell = Place("WallShell", field);
            shell.SetPositionAndRotation(walls.GetCellCenterWorld(Vector3Int.zero),
                Quaternion.AngleAxis(180f, Vector3.forward) * Upright);
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_Lower", 1f);
            Vector3 min = floor.CellToWorld(bounds.min);
            Vector3 max = floor.CellToWorld(bounds.max);
            properties.SetVector("_BoardEdges", new Vector4(min.x, min.y, max.x, max.y));
            shell.GetComponent<Renderer>().SetPropertyBlock(properties);

            // Lay staggered courses of flagstones across the prototype's continuous floor.
            var pavement = new GameObject("Flagstones");
            pavement.transform.SetParent(field, false);
            Vector3 start = min + new Vector3(.18f, .18f);
            Vector3 end = max - new Vector3(.18f, .18f);
            var rng = new System.Random(287);
            for (float y = start.y; y < end.y; y += .343f)
            {
                float depth = Mathf.Min(.343f, end.y - y);
                for (float x = start.x; x < end.x; )
                {
                    float width = Mathf.Min(.34f + rng.Next(8) * .047f, end.x - x);
                    var slab = Place("Floor" + rng.Next(6), pavement.transform);
                    slab.localScale = new Vector3(width * 2, 1f, depth * 2);
                    slab.position = new Vector3(x + width * .5f, y + depth * .5f, 0);
                    x += width;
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
                clearance.AddProp(model);
            }
            void Candles(float x, float y)
            {
                Prop("Candles", x, y);
                // A wide pool below each flame needs one shadow map instead of six.
                var candle = AddSpot("Votive", x, y, .43f, 1.42f, .84f, new Color(1f, .59f, .27f));
                candle.spotAngle = 154f;
                candle.innerSpotAngle = 104f;
            }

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
            Prop("Rubble", -3.58f, -.26f);
            Prop("Rubble", -4.77f, -.76f);
            Candles(-4.92f, -1.37f);
            Candles(-2.01f, -2.87f);
            Candles(.51f, 1.11f);
            Candles(1.63f, -1.34f);
            Candles(4.24f, .78f);
            Candles(-2.02f, 1.05f);

            var ice = new Color(.62f, .9f, 1f);
            // Positions also drive the depth-tested shafts in the atmosphere pass.
            var shafts = new[] { new Vector4(-4.58f, .28f, .93f, 1.26f),
                new Vector4(-.71f, 2.19f, 1.10f, 1.16f), new Vector4(3.85f, -2.44f, .89f, .77f) };
            foreach (Vector4 shaft in shafts)
            {
                // One shadow projection per skylight keeps the lantern shadows sharp.
                const float height = 3.5f;
                var light = AddSpot("Fissure", shaft.x + height * .10f, shaft.y + height * .18f,
                    height, 5.3f, 31f * shaft.w, ice);
                light.transform.rotation = Quaternion.LookRotation(new Vector3(-.10f, -.18f, 1f));
                light.spotAngle = 78f;
                light.innerSpotAngle = 29f;
            }
            SetAtmosphere(shafts);
        }

        private void SetAtmosphere(Vector4[] shafts)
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
            surface.SetPropertyBlock(dust);
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.allowOcclusionWhenDynamic = false;

            var volume = air.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var vignette = volume.profile.Add<Vignette>();
            vignette.intensity.Override(.33f);
            vignette.smoothness.Override(.53f);
            volume.profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grain = volume.profile.Add<FilmGrain>();
            grain.intensity.Override(.45f);
            grain.response.Override(.5f);
        }

        private Light AddSpot(string label, float x, float y, float height, float range, float intensity, Color color)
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

        private void LateUpdate()
        {
            // Travel through a repeating noise field. Retracing a route reveals
            // different chips, while a stationary player and camera freeze the rim.
            Vector4 focus = delver.position;
            float distance = Vector3.Distance(previousPosition, delver.position);
            float turn = Vector3.Distance(previousRight, view.transform.right);
            if (distance + turn > .00001f)
                cutawayPhase = Mathf.Repeat(cutawayPhase + distance * .053f + turn * .105f, 1f);
            focus.w = cutawayPhase;
            Shader.SetGlobalVector(Focus, focus);
            sight.Publish();
            previousPosition = delver.position;
            previousRight = view.transform.right;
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
