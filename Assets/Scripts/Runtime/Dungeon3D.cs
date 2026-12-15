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
        [SerializeField] private Transform loosePole;
        [SerializeField] private Transform seal;
        [SerializeField] private Transform grate;
        [SerializeField] private Transform[] rubble;
        [SerializeField] private PressurePlateTrap plate;
        [SerializeField] private PoleContactFeedback feedback;

        // Unity imports the kit Y-up. Height on the existing board points towards negative Z.
        internal static readonly Quaternion Upright = Quaternion.Euler(-90, 0, 0);
        private static readonly int Focus = Shader.PropertyToID("_CryptFocus");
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
            view.transform.rotation = Quaternion.AngleAxis(-31f, Vector3.forward) * Quaternion.Euler(-44f, 0, 0);
            view.GetComponent<CameraFollow>().BoardBounds = floor.GetComponent<TilemapRenderer>().bounds;
            view.backgroundColor = new Color(.035f, .04f, .065f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.27f, .28f, .28f);
            RenderSettings.reflectionIntensity = 0f;
            var fill = new GameObject("Cool fill").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.LookRotation(new Vector3(.21f, -.34f, 1));
            fill.intensity = .22f;
            fill.color = new Color(.59f, .82f, .91f);
            fill.shadows = LightShadows.Soft;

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

            BuildTiles();
            DressCrypt();
            foreach (var door in FindObjectsByType<Door>(FindObjectsSortMode.None))
            {
                if (door.gameObject.scene != gameObject.scene)
                    continue;
                foreach (var sprite in door.GetComponentsInChildren<SpriteRenderer>(true))
                    sprite.forceRenderingOff = true;
                float width = door.Doorway.size.x / 1.5f;
                Place("Frame", door.transform).localScale = new Vector3(width, 1, 1);
                Place("Door", door.Target.transform).localScale = new Vector3(width, 1, 1);
            }

            Place("Pole", loosePole).localPosition = Vector3.back * .03f;
            Place("Seal", seal);
            Place("Track", transform).position = grate.position;
            Place("Grate", grate).localRotation = Quaternion.Euler(0, 0, 90) * Upright;
            plateModel = Place("Plate", plate.transform).GetComponent<Renderer>();
            foreach (var rock in rubble)
                Place("Rubble", rock);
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
            var properties = new MaterialPropertyBlock();
            var bounds = floor.cellBounds;

            // Leave each wall pivot intact for the view-dependent cutaway.
            void Obstacle(string part, Vector3 position, float angle, float heightScale)
            {
                Transform stone = Place(part, field);
                stone.SetPositionAndRotation(position, Quaternion.AngleAxis(angle, Vector3.forward) * Upright);
                stone.localScale = new Vector3(1, heightScale, 1);
                var mesh = stone.GetComponent<Renderer>();
                properties.SetFloat("_Lower", mesh.bounds.size.z);
                mesh.SetPropertyBlock(properties);
            }

            foreach (var cell in bounds.allPositionsWithin)
            {
                if (!floor.HasTile(cell))
                    continue;

                Vector3 center = floor.GetCellCenterWorld(cell);
                uint hash = DungeonTerrainTile.HashPosition(cell, 42);
                if (walls.HasTile(cell))
                {
                    bool eastFace = !walls.HasTile(cell + Vector3Int.left) && walls.HasTile(cell + Vector3Int.up);
                    float rotation = eastFace ? 90 : 180;
                    int variant = (int)(hash % 8);
                    if (cell.y == 0 && cell.x >= -8 && cell.x <= -5)
                        variant = cell.x switch { -8 => 2, -7 => 5, -6 => 6, _ => 1 };
                    Obstacle("Wall" + variant, center, rotation, .83f + (hash >> 12) % 27 * .01f);
                    if (hash % 3 == 0)
                    {
                        Vector3 edge = eastFace ? Vector3.left : Vector3.down;
                        if (!walls.HasTile(cell + Vector3Int.RoundToInt(edge)))
                        {
                            var chips = Place("Rubble", field);
                            chips.SetPositionAndRotation(center + edge * .33f, Quaternion.AngleAxis(rotation, Vector3.forward) * Upright);
                        }
                    }
                }
            }

            // Lay staggered courses of flagstones across the prototype's continuous floor.
            var pavement = new GameObject("Flagstones");
            pavement.transform.SetParent(field, false);
            Vector3 start = floor.CellToWorld(bounds.min);
            Vector3 end = floor.CellToWorld(bounds.max);
            var rng = new System.Random(287);
            for (float y = start.y; y < end.y; y += .343f)
            {
                for (float x = start.x; x < end.x; )
                {
                    float width = .34f + rng.Next(8) * .047f;
                    var slab = Place("Floor" + rng.Next(6), pavement.transform);
                    slab.localScale = new Vector3(width * 2, 1f, .686f);
                    slab.position = new Vector3(x + width * .5f, y + .1715f, 0);
                    x += width;
                }
            }
            StaticBatchingUtility.Combine(pavement);

            for (int y = bounds.yMin - 8; y <= bounds.yMax + 7; y += 2)
            for (int x = bounds.xMin - 8; x <= bounds.xMax + 7; x += 2)
            {
                if (x >= bounds.xMin - 1 && x <= bounds.xMax && y >= bounds.yMin - 1 && y <= bounds.yMax)
                    continue;
                var cell = new Vector3Int(x, y, 0);
                uint hash = DungeonTerrainTile.HashPosition(cell, 197);
                Obstacle("Crag" + hash % 5, floor.GetCellCenterWorld(cell), hash % 360, .87f + (hash >> 9) % 36 * .01f);
            }
        }

        private void DressCrypt()
        {
            var props = new GameObject("Ossuary").transform;
            props.SetParent(transform, false);
            void Prop(string part, float x, float y, float yaw = 0)
            {
                Transform model = Place(part, props);
                model.SetPositionAndRotation(new Vector3(x, y, 0), Quaternion.AngleAxis(yaw, Vector3.forward) * Upright);
            }
            void Candles(float x, float y)
            {
                Prop("Candles", x, y);
                Point("Votive", x, y, .26f, 1.42f, .58f, new Color(1f, .59f, .27f));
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
                Point("Fissure", shaft.x, shaft.y, 1.95f, 3.27f, 8.9f * shaft.w, ice);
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
            var bloom = volume.profile.Add<Bloom>();
            bloom.threshold.Override(.69f);
            bloom.intensity.Override(.54f);
            bloom.scatter.Override(.73f);
            var vignette = volume.profile.Add<Vignette>();
            vignette.intensity.Override(.33f);
            vignette.smoothness.Override(.53f);
            volume.profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grain = volume.profile.Add<FilmGrain>();
            grain.intensity.Override(.45f);
            grain.response.Override(.5f);
        }

        private void Point(string label, float x, float y, float height, float range, float intensity, Color color)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = new Vector3(x, y, -height);
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
        }

        private void LateUpdate()
        {
            Shader.SetGlobalVector(Focus, delver.position);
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
