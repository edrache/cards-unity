using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>Presentation for the Gym's existing XY stations. Station scripts remain the source of state.</summary>
    [DefaultExecutionOrder(130)]
    public sealed class Gym3D : MonoBehaviour
    {
        [SerializeField] private Transform kit;
        private readonly List<Mesh> paving = new();
        private readonly List<System.Action> updates = new();
        private readonly List<(Light light, Collider2D owner)> lights = new();
        private MaterialPropertyBlock paint;
        private MaterialPropertyBlock dust;
        private readonly Vector4[] shafts = new Vector4[3];
        private Renderer air;
        private DelverAim observer;
        private GymEffects effects;

        internal Mesh MeshFor(string part) => kit.Find(part).GetComponent<MeshFilter>().sharedMesh;

        internal Transform Place(string part, Transform parent)
        {
            Transform model = Instantiate(kit.Find(part), parent, false);
            model.SetLocalPositionAndRotation(Vector3.zero, Dungeon3D.Upright);
            return model;
        }

        // Combine only occupied cells, in independently culled 5 m sections. Leave real voids under the lids.
        internal void Pave(Tilemap floor, Transform field, Transform stone)
        {
            var holes = GetComponentsInChildren<Trapdoor>();
            var chunks = new Dictionary<Vector2Int, List<CombineInstance>>();
            var rng = new System.Random(287);
            var slabs = new Mesh[6];
            for (int i = 0; i < slabs.Length; i++)
                slabs[i] = stone.Find("Floor" + i).GetComponent<MeshFilter>().sharedMesh;

            foreach (var cell in floor.cellBounds.allPositionsWithin)
            {
                if (!floor.HasTile(cell)) continue;
                Vector3 p = floor.GetCellCenterWorld(cell);
                bool skip = false;
                foreach (var hole in holes)
                    if (hole.Lid.OverlapPoint(p)) skip = true;
                if (skip) continue;
                var chunk = Vector2Int.FloorToInt((Vector2)p / 5);
                if (!chunks.TryGetValue(chunk, out var pieces))
                    chunks.Add(chunk, pieces = new List<CombineInstance>());
                pieces.Add(new CombineInstance
                {
                    mesh = slabs[rng.Next(slabs.Length)],
                    transform = Matrix4x4.TRS(p, Dungeon3D.Upright, Vector3.one)
                });
            }

            var material = stone.Find("Floor0").GetComponent<Renderer>().sharedMaterial;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_Paving", 1f);
            foreach (var pieces in chunks.Values)
            {
                var chunk = new GameObject("Flagstones", typeof(MeshFilter), typeof(MeshRenderer));
                chunk.transform.SetParent(field, false);
                var mesh = new Mesh { name = "Flagstones" };
                mesh.CombineMeshes(pieces.ToArray());
                mesh.UploadMeshData(true);
                paving.Add(mesh);
                chunk.GetComponent<MeshFilter>().sharedMesh = mesh;
                var surface = chunk.GetComponent<Renderer>();
                surface.sharedMaterial = material;
                surface.SetPropertyBlock(properties);
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in paving) Destroy(mesh);
        }

        internal void Build(Dungeon3D dungeon, Delver3D player, DelverAim aim)
        {
            paint = new MaterialPropertyBlock();
            dust = new MaterialPropertyBlock();
            observer = aim;
            var clearance = player.Clearance;
            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>(true))
                sprite.forceRenderingOff = true;

            foreach (var item in GetComponentsInChildren<Furniture>())
            {
                Transform piece = Place(item.name, item.transform);
                // Track the current bounds, including translation and rotation after a shove.
                clearance.AddGate(piece.GetComponent<Renderer>());
                switch (item.name)
                {
                    case "TorchSconce": Warm(piece, new Vector3(0, -.19f, -1.78f), 3f, 3f); break;
                    case "CookingHearth": Warm(piece, new Vector3(0, -.21f, -.47f), 1.65f, .8f); break;
                    case "StoneAltar": Warm(piece, new Vector3(.35f, -.08f, -1.07f), 2f, .94f); break;
                    case "DiningTable": Warm(piece, new Vector3(-.11f, -.14f, -.86f), 1.75f, .68f); break;
                    case "GuardTable": Warm(piece, new Vector3(-.18f, .16f, -.86f), 1.75f, .68f); break;
                }
            }

            foreach (var key in GetComponentsInChildren<KeyPickup>())
            {
                // Older station layouts include empty key slots at the two unkeyed doors.
                if (key.Lock == null)
                {
                    key.gameObject.SetActive(false);
                    continue;
                }
                var model = Place("Key", key.transform);
                model.localRotation = Quaternion.AngleAxis(-32, Vector3.forward) * Dungeon3D.Upright;
                Tint(model, key.Lock.PlateColor * 2f);
            }
            foreach (var pad in GetComponentsInChildren<TriggerPlate>())
            {
                Transform stone = Place("Waystone", pad.transform);
                updates.Add(() => stone.localPosition = pad.IsPressed ? Vector3.forward * .046f : Vector3.zero);
            }
            foreach (var lever in GetComponentsInChildren<Lever>())
            {
                clearance.AddProp(Place("Plinth", lever.transform));
                var handle = Place("Handle", lever.transform);
                handle.localPosition = Vector3.back * .269f;
                lever.HandleModel = handle.GetComponent<Renderer>();
                clearance.AddGate(lever.HandleModel);
                updates.Add(() => handle.localRotation = Quaternion.RotateTowards(handle.localRotation,
                    Quaternion.Euler(-90, lever.IsOn ? 38 : -38, 0), 365 * Time.deltaTime));
            }
            foreach (var lid in GetComponentsInChildren<Trapdoor>())
            {
                // The rim stays at floor level even when the lid swings away. A floor contact
                // lets DelverHands distinguish the hinge and the hollow lid from a solid gate.
                clearance.AddProp(Place("Well", lid.transform));
                var hatch = Place("Hatch", lid.transform);
                // Lay the long pole along the passage, resting on the hinge above the planks.
                lid.PoleSocket.SetLocalPositionAndRotation(new Vector3(0, .64f, -.10f),
                    Quaternion.AngleAxis(90, Vector3.forward));
                updates.Add(() => hatch.gameObject.SetActive(lid.State == LidState.Closed || lid.IsJammed));
            }
            foreach (var slope in GetComponentsInChildren<RubbleClimb>())
                clearance.AddProp(Place("Scree", slope.transform));
            foreach (var wire in GetComponentsInChildren<Tripwire>())
            foreach (var sprite in wire.GetComponentsInChildren<SpriteRenderer>())
            {
                string part = sprite.name switch { "Wire" => "Thread", "Cut Wire" => "Snapped", "Bolt" => "Dart", _ => null };
                if (part == null) continue;
                var model = Place(part, sprite.transform).GetComponent<Renderer>();
                updates.Add(() => model.enabled = sprite.enabled);
            }
            foreach (var patch in GetComponentsInChildren<SubstancePatch>())
            {
                Vector2 size = patch.GetComponent<BoxCollider2D>().size;
                var model = Place(patch.Definition.Kind.ToString(), patch.transform);
                model.localScale = new Vector3(size.x / .9f, 1, size.y / .68f);
                updates.Add(() => model.gameObject.SetActive(patch.enabled));
            }
            foreach (var sign in GetComponentsInChildren<TextMesh>())
            {
                sign.characterSize = .033f;
                // Keep instructions clear of the spawn vignette and the middle of the hub.
                if (sign.name == "Label START") sign.transform.position += new Vector3(1.81f, -.07f);
                if (sign.name == "Label TELEPORT HUB") sign.transform.position += new Vector3(0, 2.92f, -1.32f);
                if (sign.name == "Label CHAPEL AND CRYPT") sign.transform.position += Vector3.up * .74f;
                if (sign.name == "Label RESET") sign.transform.position += Vector3.up * .25f;
                if (sign.name == "Label PRESSURE PLATE") sign.transform.position += Vector3.up * .48f;
                sign.transform.position += Vector3.back * .06f;
                sign.transform.rotation = Quaternion.Euler(-24, 0, 0);
                var surface = sign.GetComponent<Renderer>();
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                updates.Add(() =>
                {
                    float d = Vector2.Distance(observer.transform.position, sign.transform.position);
                    Vector2 toSign = sign.transform.position - observer.transform.position;
                    float clear = Mathf.InverseLerp(.21f, .73f, (toSign - Vector2.up * .38f).magnitude);
                    surface.enabled = d < 5.3f && observer.HasClearPath(sign.transform.position);
                    if (surface.enabled)
                        sign.color = new Color(.93f, .82f, .59f, .89f * clear * Mathf.InverseLerp(5.3f, 3.2f, d));
                });
            }
            DressHall(dungeon, clearance);
            effects = new GymEffects(this, player, aim);
        }

        private void Tint(Transform part, Color color)
        {
            paint.SetColor("_BaseColor", color);
            part.GetComponent<Renderer>().SetPropertyBlock(paint);
        }

        internal void DressDoor(Door door)
        {
            if (!door.HasLock) return;
            Transform lockPlate = Place("Escutcheon", door.Target.transform);
            lockPlate.localPosition = new Vector3(-.21f, -.118f, -1.08f);
            Tint(lockPlate, door.Lock.PlateColor * 1.7f);
            updates.Add(() => lockPlate.gameObject.SetActive(door.State == DoorState.Locked));
        }

        private void Warm(Transform parent, Vector3 offset, float range, float intensity)
        {
            var glow = new GameObject("Ember").AddComponent<Light>();
            glow.transform.SetParent(parent, false);
            glow.transform.position = parent.position + offset;
            glow.type = LightType.Point;
            glow.range = range;
            glow.intensity = intensity;
            glow.color = new Color(1f, .68f, .36f);
            lights.Add((glow, parent.GetComponentInParent<Collider2D>()));
        }

        private void DressHall(Dungeon3D dungeon, PoleClearance clearance)
        {
            void Prop(string name, float x, float y, float angle = 0)
            {
                Transform piece = dungeon.Place(name, transform);
                piece.SetPositionAndRotation(new Vector3(x, y), Quaternion.AngleAxis(angle, Vector3.forward) * Dungeon3D.Upright);
                clearance.AddProp(piece);
                if (name == "Candles") Warm(piece, Vector3.back * .36f, 1.68f, .68f);
            }

            Prop("Shutter", 2.56f, 10.96f);
            Prop("Crate", 2.06f, 10.68f, 5);
            Prop("Barrel0", 2.51f, 10.68f);
            Prop("Barrel1", 2.89f, 10.71f);
            Prop("Bones1", 2.04f, 10.21f, -16);
            Prop("Candles", 1.61f, 10.62f);
            Prop("Bones0", 4.07f, 7.24f, 11);
            Prop("Candles", 4.59f, 7.19f);
            Prop("Ladder", 5.94f, 10.92f);
            Prop("Crate", -6.68f, 11.68f, 9);
            Prop("Barrel1", -6.22f, 11.71f);
            Prop("Candles", -6.74f, 9.18f);
            Prop("Bones2", -5.3f, 6.32f, -10);
            Prop("Candles", -.3f, 11.74f);
            Prop("Candles", -.26f, 6.22f);
            for (int i = 0; i < 5; i++)
            {
                Prop("Candles", 7.18f + i * 2.5f, 12.77f);
                Prop("Bones" + i % 3, 8.42f + i * 2.5f, 15.58f, 35 * i);
            }
            foreach (var x in new[] { 6, 13 })
            {
                Prop("Bones1", x + 1.34f, -7.58f, 55);
                Prop("Candles", x + 1.72f, -7.64f);
                Prop("Ladder", x, -4.58f);
            }
            Prop("Bones0", 23.22f, 3.17f);
            Prop("Candles", 25.72f, 7.22f);
            Prop("Shutter", 29.94f, 14.95f);
            Prop("Barrel0", 30.72f, 14.66f);
            Prop("Candles", 29.33f, 14.72f);
            Prop("Bones2", 28.88f, 12.76f);
            Prop("Candles", 21.97f, 14.78f);
            Prop("Candles", 34.93f, 10.78f);
            Prop("Ladder", 38.44f, 10.94f);
            Prop("Candles", 42.63f, 10.78f);
            Prop("Barrel0", 47.09f, 10.69f);
            Prop("Bones2", 49.61f, 11.61f);
            Prop("Crate", 55.65f, 11.68f, -8);
            Prop("Barrel1", 56.06f, 11.7f);
            Prop("Shutter", 58.16f, 11.96f);
            Prop("Bones0", 63.53f, 7.32f);
            Prop("Bones1", 68.88f, 8.4f, -28);
            Prop("Candles", 66.64f, 7.27f);
            Prop("Rubble", 67.54f, 7.3f);
            Prop("Bones2", 70.06f, 7.37f, 31);
            Prop("Candles", 63.91f, 11.77f);
            Prop("Ladder", 64.34f, 11.96f);
            Prop("Bones0", 73.62f, 7.38f, 47);
            Prop("Shutter", 75.14f, 11.95f);
            Prop("Barrel0", 78.17f, 11.65f);
            Prop("Candles", 78.55f, 11.71f);
            Prop("Bones1", 55.74f, 7.38f, 12);
            Prop("Rubble", 56.07f, 7.24f);
            Prop("Candles", 56.44f, 7.21f);
            Prop("Candles", 73.24f, 11.66f);
            Prop("Ladder", 76.16f, 11.96f);
            Prop("Crate", 85.63f, 11.67f);
            Prop("Barrel0", 86.12f, 11.67f);
            Prop("Barrel1", 86.51f, 11.68f);
            Prop("Candles", 87.68f, 11.74f);
            Prop("Bones1", 94.53f, 11.39f, -24);

            foreach (var p in new Vector2[] { new(-4.9f, 9), new(.54f, 7.42f), new(6.7f, 9.21f),
                new(10.3f, 12.6f), new(16.87f, 12.93f), new(6.61f, 2.5f), new(12.37f, 4.72f),
                new(5.56f, -5.46f), new(12.56f, -5.46f), new(23.23f, 3.9f), new(22.25f, 8.41f),
                new(26.63f, 13.49f), new(31.3f, 9.47f), new(36.82f, 7.84f), new(45.03f, 9.65f),
                new(50.34f, 9.33f), new(53.42f, 10.74f), new(55.2f, 7.69f), new(61.72f, 9.92f), new(68.22f, 9.53f), new(70.37f, 8.15f),
                new(75.16f, 8.12f), new(79.4f, 9.7f), new(84.59f, 9.25f), new(91.64f, 10.16f) })
            {
                var light = dungeon.AddSpot("Fissure", p.x + .35f, p.y + .63f, 3.5f, 5.3f, 18f, new Color(.62f,.9f,1));
                light.transform.rotation = Quaternion.LookRotation(new Vector3(-.1f, -.18f, 1));
                light.spotAngle = 78;
                light.innerSpotAngle = 29;
                lights.Add((light, null));
            }
            air = dungeon.SetAtmosphere(shafts);
            air.GetPropertyBlock(dust);
        }

        private void LateUpdate()
        {
            if (effects == null) return;
            foreach (var update in updates) update();
            effects.Update();
            int count = 0;
            foreach (var (light, owner) in lights)
            {
                Vector2 point = light.transform.position;
                bool shaft = light.type == LightType.Spot;
                if (shaft) point -= new Vector2(.35f, .63f);
                light.enabled = Vector2.Distance(observer.transform.position, point) < 6.7f && observer.HasClearPath(point, owner);
                if (shaft && light.enabled && count < shafts.Length)
                    shafts[count++] = new Vector4(point.x, point.y, 1f, .95f);
            }
            while (count < shafts.Length) shafts[count++] = Vector4.zero;
            dust.SetVectorArray("_Shafts", shafts);
            air.SetPropertyBlock(dust);
        }
    }
}
