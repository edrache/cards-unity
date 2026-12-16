using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>Opaque footprints on the prototype's XY board.</summary>
    internal sealed class CryptSight
    {
        private static readonly int Footprints = Shader.PropertyToID("_SightRects");
        private static readonly int WallCount = Shader.PropertyToID("_SightWallCount");
        private static readonly int Count = Shader.PropertyToID("_SightCount");
        private readonly SightSectors<Vector4> masonry = new();
        private readonly SightSectors<Collider2D> gates = new();
        private Texture2D data;
        private int uploadedCount = -1;

        public CryptSight(Tilemap walls)
        {
            // Merge adjacent cells once so the shader tests long stretches of rock in one step.
            var occupied = new HashSet<Vector3Int>();
            foreach (var cell in walls.cellBounds.allPositionsWithin)
                if (walls.HasTile(cell))
                    occupied.Add(cell);

            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                if (!occupied.Contains(cell))
                    continue;

                int width = 1;
                while (occupied.Contains(cell + Vector3Int.right * width))
                    width++;

                int height = 0;
                while (occupied.Contains(cell + Vector3Int.up * height))
                {
                    var row = cell + Vector3Int.up * height;
                    int length = 0;
                    while (length < width && occupied.Contains(row + Vector3Int.right * length))
                        length++;
                    if (length != width)
                        break;
                    for (int i = 0; i < width; i++)
                        occupied.Remove(row + Vector3Int.right * i);
                    height++;
                }

                Vector3 min = walls.CellToWorld(cell);
                Vector3 max = walls.CellToWorld(cell + new Vector3Int(width, height));
                masonry.Add(new Vector4(min.x, min.y, max.x, max.y), min.x, min.y, max.x, max.y);
            }
        }

        public void AddGate(Collider2D gate)
        {
            // Door leaves and the grate have fixed sockets but can start inactive (empty bounds).
            var p = gate.transform.TransformPoint(gate.offset);
            float reach = gate is BoxCollider2D box
                ? Vector2.Scale(box.size, box.transform.lossyScale).magnitude * .5f : 2f;
            gates.Add(gate, p.x - reach, p.y - reach, p.x + reach, p.y + reach);
        }

        public void Publish(Vector2 focus, Camera view)
        {
            // Include the ray origins, the entire visible board and the shader's 1.52 m feather.
            // Recompute even after a camera snap or a change in zoom or aspect.
            var bounds = new Bounds(focus, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                Ray ray = view.ViewportPointToRay(new Vector3(i & 1, i >> 1));
                bounds.Encapsulate(ray.GetPoint((.6f - ray.origin.z) / ray.direction.z));
                bounds.Encapsulate(ray.GetPoint((-3.5f - ray.origin.z) / ray.direction.z));
            }
            bounds.Expand(3.2f);
            Vector2 min = bounds.min, max = bounds.max;
            bool dirty = masonry.Select(min.x, min.y, max.x, max.y);
            gates.Select(min.x, min.y, max.x, max.y);
            int wallCount = masonry.Selected.Count;
            int capacity = wallCount + gates.Selected.Count;
            // A float texel per rectangle keeps shader model 3.5, including mobile.
            if (!data || capacity > data.width * data.height)
            {
                if (data) Object.Destroy(data);
                int rows = Mathf.NextPowerOfTwo(Mathf.Max(1, (capacity + 255) / 256));
                data = new Texture2D(256, rows, TextureFormat.RGBAFloat, false, true)
                    { name = "Local sight footprints", filterMode = FilterMode.Point };
                dirty = true;
            }
            var rects = data.GetRawTextureData<Vector4>();
            if (dirty)
                for (int i = 0; i < wallCount; i++) rects[i] = masonry.Selected[i];
            int count = wallCount;
            for (int i = 0; i < gates.Selected.Count; i++)
            {
                Collider2D gate = gates.Selected[i];
                if (!gate || !gate.isActiveAndEnabled) continue;
                Bounds footprint = gate.bounds;
                Vector3 half = footprint.extents + Vector3.one * .001f;
                if (half.x < half.y) half.x = .01f;
                else half.y = .01f;
                Vector3 p = footprint.center;
                var box = new Vector4(p.x - half.x, p.y - half.y, p.x + half.x, p.y + half.y);
                if (!rects[count].Equals(box)) dirty = true;
                rects[count++] = box;
            }
            if (dirty || count != uploadedCount)
            {
                data.Apply(false, false);
                uploadedCount = count;
            }
            Shader.SetGlobalTexture(Footprints, data);
            Shader.SetGlobalInteger(WallCount, wallCount);
            Shader.SetGlobalInteger(Count, count);
        }

        public void Release()
        {
            if (data) Object.Destroy(data);
        }
    }
}
