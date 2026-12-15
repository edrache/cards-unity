using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>Opaque footprints on the prototype's XY board, independent of the camera cutaway.</summary>
    internal sealed class CryptSight
    {
        private static readonly int Footprints = Shader.PropertyToID("_SightRects");
        private static readonly int Count = Shader.PropertyToID("_SightCount");
        private readonly Vector4[] rects = new Vector4[32]; // Matches Crypt.shader
        private readonly List<Collider2D> gates = new();
        private readonly int wallCount;

        public System.ReadOnlySpan<Vector4> Walls => new(rects, 0, wallCount);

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
                rects[wallCount++] = new Vector4(min.x, min.y, max.x, max.y);
            }
        }

        public void AddGate(Collider2D gate) => gates.Add(gate);

        public void Publish()
        {
            int count = wallCount;
            foreach (var gate in gates)
            {
                if (!gate || !gate.isActiveAndEnabled)
                    continue;

                // The collider covers the threshold. Sight stops at the actual leaf or bars.
                Bounds bounds = gate.bounds;
                // Overlap the jambs slightly to close floating-point gaps at tile corners.
                Vector3 half = bounds.extents + Vector3.one * .001f;
                if (half.x < half.y) half.x = .01f;
                else half.y = .01f;
                Vector3 p = bounds.center;
                rects[count++] = new Vector4(p.x - half.x, p.y - half.y, p.x + half.x, p.y + half.y);
            }
            Shader.SetGlobalVectorArray(Footprints, rects);
            Shader.SetGlobalInteger(Count, count);
        }
    }
}
