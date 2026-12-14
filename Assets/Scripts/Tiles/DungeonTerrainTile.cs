using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    public sealed class DungeonTerrainTile : Tile
    {
        private enum WallShape
        {
            Isolated,
            End,
            Straight,
            Corner,
            Junction,
            Cross
        }

        // Neighbor bits run clockwise from north. Artwork starts with its north-facing orientation.
        private static readonly (WallShape shape, int turns)[] WallForms =
        {
            (WallShape.Isolated, 0), (WallShape.End, 0), (WallShape.End, 1), (WallShape.Corner, 0),
            (WallShape.End, 2), (WallShape.Straight, 0), (WallShape.Corner, 1), (WallShape.Junction, 1),
            (WallShape.End, 3), (WallShape.Corner, 3), (WallShape.Straight, 1), (WallShape.Junction, 0),
            (WallShape.Corner, 2), (WallShape.Junction, 3), (WallShape.Junction, 2), (WallShape.Cross, 0)
        };

        private static readonly Vector3Int[] Neighbors =
        {
            Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left
        };

        [SerializeField] private bool connectWalls;
        [SerializeField, Min(0)] private int patternWidth;
        [SerializeField] private Sprite[] variants;
        [SerializeField] private Sprite[] ends;
        [SerializeField] private Sprite[] arcades;
        [SerializeField] private Sprite[] courses;
        [SerializeField] private Sprite[] straights;
        [SerializeField] private Sprite[] corners;
        [SerializeField] private Sprite[] junctions;
        [SerializeField] private Sprite[] crossings;

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            base.GetTileData(position, tilemap, ref tileData);
            var sprites = variants;

            // Adjacent cells sample adjacent pieces of the painting, including at negative coordinates.
            if (!connectWalls && patternWidth > 0 && sprites != null && sprites.Length == patternWidth * patternWidth)
            {
                int x = (position.x % patternWidth + patternWidth) % patternWidth;
                int y = (position.y % patternWidth + patternWidth) % patternWidth;
                tileData.sprite = sprites[y * patternWidth + x];
                return;
            }

            var seed = tilemap.GetComponent<DungeonTileSeed>();
            uint hash = HashPosition(position, seed != null ? seed.Value : 0);
            if (connectWalls)
            {
                int mask = GetWallMask(position, tilemap);
                var (shape, turns) = WallForms[mask];
                sprites = shape switch
                {
                    WallShape.End => ends,
                    WallShape.Straight => straights,
                    WallShape.Corner => corners,
                    WallShape.Junction => junctions,
                    WallShape.Cross => crossings,
                    _ => variants
                };

                if (shape == WallShape.Straight && arcades != null && arcades.Length > 0 && courses != null && courses.Length > 0)
                {
                    // Show two carved sides on free-standing partitions. Along the outer rim,
                    // the north wall has a deep arcade and the other edges show the coping.
                    bool horizontal = turns == 1;
                    Vector3Int across = horizontal ? Vector3Int.up : Vector3Int.right;
                    Tilemap floor = seed != null ? seed.Floor : null;
                    if (floor != null && floor.HasTile(position + across) != floor.HasTile(position - across))
                        sprites = horizontal && floor.HasTile(position - across) ? arcades : courses;
                    turns = horizontal ? 0 : -1;
                }
                if (turns != 0)
                    tileData.transform *= Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f * turns));
            }

            if (sprites != null && sprites.Length > 0)
            {
                Sprite variant = sprites[(int)(hash % (uint)sprites.Length)];
                if (variant != null)
                {
                    tileData.sprite = variant;
                    if (sprites == arcades || sprites == courses)
                    {
                        // These sprites have a rectangular physics outline matching the unscaled
                        // artwork. A grid collider would expand past the wall with the scale.
                        tileData.colliderType = ColliderType.Sprite;
                        tileData.transform *= Matrix4x4.Scale(new Vector3(1f, variant.rect.width / variant.rect.height, 1f));
                    }
                }
            }
        }

        public override void RefreshTile(Vector3Int position, ITilemap tilemap)
        {
            base.RefreshTile(position, tilemap);
            if (!connectWalls)
                return;

            foreach (Vector3Int direction in Neighbors)
            {
                Vector3Int neighbor = position + direction;
                if (tilemap.GetTile(neighbor) == this)
                    tilemap.RefreshTile(neighbor);
            }
        }

        private int GetWallMask(Vector3Int position, ITilemap tilemap)
        {
            int mask = 0;
            for (int index = 0; index < Neighbors.Length; index++)
            {
                if (tilemap.GetTile(position + Neighbors[index]) == this)
                    mask |= 1 << index;
            }

            return mask;
        }

        internal static uint HashPosition(Vector3Int position, int seed)
        {
            // Mix the coordinates and the visual seed without advancing the layout generator.
            unchecked
            {
                uint value = (uint)(seed ^ position.x * 73856093 ^ position.y * 19349663 ^ position.z * 83492791);
                value = (value ^ (value >> 16)) * 0x7feb352dU;
                value = (value ^ (value >> 15)) * 0x846ca68bU;
                return value ^ (value >> 16);
            }
        }
    }
}
