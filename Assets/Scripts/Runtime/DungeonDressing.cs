using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>Paints small, non-interactive details on the existing floor without touching layout or physics.</summary>
    [RequireComponent(typeof(Tilemap), typeof(TilemapRenderer))]
    public sealed class DungeonDressing : MonoBehaviour
    {
        [SerializeField] private Transform delver;
        [SerializeField] private Tilemap walls;
        [SerializeField] private Sprite compass;
        [SerializeField] private Sprite chain;
        [SerializeField] private Sprite rubble;
        [SerializeField] private Sprite[] remains;

        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        private Tilemap floor;
        private Material material;
        private Vector3Int previous;
        private int seed;
        private readonly List<(Vector3 position, float width)> placed = new List<(Vector3, float)>();

        private void Start()
        {
            floor = GetComponent<Tilemap>();
            material = GetComponent<TilemapRenderer>().sharedMaterial;
            var generator = GetComponentInParent<GeneratedDungeon>();
            seed = generator != null ? generator.Seed : 0;
            // Authored maps can still have sprites cached from the previous atlas.
            floor.RefreshAllTiles();
            walls.RefreshAllTiles();
            Refresh(floor.WorldToCell(delver.position));
        }

        private void LateUpdate()
        {
            Vector3Int cell = floor.WorldToCell(delver.position);
            if ((cell - previous).sqrMagnitude >= 16)
                Refresh(cell);
        }

        private void Refresh(Vector3Int center)
        {
            previous = center;
            placed.Clear();
            // Reuse a bounded set even in a hundred-room dungeon. No Unity random state is consumed.
            for (int y = center.y - 20; y <= center.y + 20; y++)
            {
                for (int x = center.x - 20; x <= center.x + 20; x++)
                {
                    uint key = DungeonTerrainTile.HashPosition(new Vector3Int(x, y, 0), seed);
                    if (key % 7 != 0)
                        continue;
                    var cell = new Vector3Int(x, y, 0);
                    if (!floor.HasTile(cell))
                        continue;
                    bool north = walls.HasTile(cell + Vector3Int.up);
                    bool edge = north || walls.HasTile(cell + Vector3Int.left) ||
                        walls.HasTile(cell + Vector3Int.down) || walls.HasTile(cell + Vector3Int.right);
                    Vector3 point = floor.GetCellCenterWorld(cell);
                    if (north && key % 3 == 0 && floor.HasTile(cell + Vector3Int.down))
                        Stamp(chain, point + Vector3.down * .09f, .73f, 0, .9f);
                    else if (edge)
                        Stamp(rubble, point, .19f + key % 17 * .01f, key % 360, .77f);
                    else if (key % 19 == 0 && ClearAround(cell))
                        Stamp(compass, point, 1.21f, 0, .55f);
                    else if (key % 5 == 0 && remains.Length > 0)
                        Stamp(remains[key % remains.Length], point, .48f, key % 360, .88f);
                }
            }
            for (int i = placed.Count; i < pool.Count; i++)
                pool[i].enabled = false;
        }

        private bool ClearAround(Vector3Int cell)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (!floor.HasTile(cell + new Vector3Int(x, y, 0)))
                        return false;
            return true;
        }

        private void Stamp(Sprite sprite, Vector3 position, float width, float angle, float opacity)
        {
            foreach (var other in placed)
            {
                float spacing = .61f * (width + other.width);
                if ((other.position - position).sqrMagnitude < spacing * spacing)
                    return;
            }

            if (placed.Count == pool.Count)
            {
                var added = new GameObject("Floor detail").AddComponent<SpriteRenderer>();
                added.transform.SetParent(transform, false);
                added.sharedMaterial = material;
                added.sortingOrder = -2;
                pool.Add(added);
            }

            var detail = pool[placed.Count];
            placed.Add((position, width));
            detail.enabled = true;
            detail.sprite = sprite;
            detail.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, angle));
            detail.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
            detail.color = new Color(1, 1, 1, opacity);
        }
    }
}
