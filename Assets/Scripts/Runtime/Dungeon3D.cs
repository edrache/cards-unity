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
        private Renderer plateModel;
        private PressurePlateTrap.TrapState lastState;
        private MaterialPropertyBlock tint;

        private void Awake()
        {
            var cameraData = view.GetUniversalAdditionalCameraData();
            cameraData.SetRenderer(0);
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            view.transform.rotation = Quaternion.AngleAxis(27f, Vector3.forward) * Quaternion.Euler(-44f, 0, 0);
            view.GetComponent<CameraFollow>().BoardBounds = floor.GetComponent<TilemapRenderer>().bounds;
            view.backgroundColor = new Color(.035f, .04f, .065f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.19f, .22f, .31f);
            RenderSettings.reflectionIntensity = 0f;
            var fill = new GameObject("Cool fill").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.LookRotation(new Vector3(-.32f, .75f, 1));
            fill.intensity = .33f;
            fill.color = new Color(.58f, .72f, 1f);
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
            var tiles = new GameObject("Masonry");
            tiles.transform.SetParent(transform, false);
            var floors = new[] { kit.Find("Floor0"), kit.Find("Floor1"), kit.Find("Floor2") };
            var blocks = new[] { kit.Find("Wall0"), kit.Find("Wall1") };
            foreach (var cell in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(cell))
                    continue;

                var variants = walls.HasTile(cell) ? blocks : floors;
                uint hash = DungeonTerrainTile.HashPosition(cell, 42);
                var tile = variants[hash % variants.Length];
                Instantiate(tile, floor.GetCellCenterWorld(cell), Upright, tiles.transform);
            }
            StaticBatchingUtility.Combine(tiles);
        }

        private void LateUpdate()
        {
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
