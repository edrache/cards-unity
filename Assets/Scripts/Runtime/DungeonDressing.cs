using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>Paints small, non-interactive details on the existing floor without touching layout or physics.</summary>
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(Tilemap), typeof(TilemapRenderer))]
    public sealed class DungeonDressing : MonoBehaviour
    {
        [SerializeField] private Transform delver;
        [SerializeField] private Tilemap walls;
        [SerializeField] private int seed;
        [SerializeField] private Material detailMaterial;
        [SerializeField] private Sprite wallShade;
        [SerializeField] private Sprite cornerShade;
        [SerializeField] private Sprite ring;
        [SerializeField] private Sprite web;
        [SerializeField] private Sprite contactShade;
        [SerializeField] private Sprite compass;
        [SerializeField] private Sprite chain;
        [SerializeField] private Sprite rubble;
        [SerializeField] private Sprite[] remains;

        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        private readonly List<(Transform shadow, Vector3 origin, float height)> shadows = new List<(Transform, Vector3, float)>();
        private WallVisibility visibility;
        private int count;
        private static readonly Vector3Int[] Faces = { Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left };
        private static readonly Color Umber = new Color(.095f, .032f, .125f, .92f);
        private Tilemap floor;
        private Vector3Int previous;
        private readonly List<(Vector3 position, float width)> placed = new List<(Vector3, float)>();

        private void Start()
        {
            floor = GetComponent<Tilemap>();
            visibility = walls.GetComponent<WallVisibility>();
            if (detailMaterial == null)
                detailMaterial = GetComponent<TilemapRenderer>().sharedMaterial;
            var generator = GetComponentInParent<GeneratedDungeon>();
            if (generator != null)
                seed = generator.Seed;
            // Authored maps can still have sprites cached from the previous atlas.
            floor.RefreshAllTiles();
            if (!walls.TryGetComponent(out DungeonTileSeed masonry))
                masonry = walls.gameObject.AddComponent<DungeonTileSeed>();
            masonry.Set(seed, floor);
            Refresh(floor.WorldToCell(delver.position));
        }

        private void LateUpdate()
        {
            Vector3Int cell = floor.WorldToCell(delver.position);
            if ((cell - previous).sqrMagnitude >= 16)
                Refresh(cell);

            var lamp = visibility != null ? visibility.Source : null;
            bool lit = lamp != null && lamp.isActiveAndEnabled && lamp.intensity > 0f;
            Vector3 flame = lit ? lamp.transform.position : Vector3.zero;
            foreach (var (shadow, origin, height) in shadows)
            {
                Vector3 away = origin - flame;
                away.z = 0f;
                shadow.position = lit ? origin + Vector3.ClampMagnitude(away, 1f) * height : origin;
            }
        }

        private void Refresh(Vector3Int center)
        {
            previous = center;
            count = 0;
            placed.Clear();
            shadows.Clear();
            // The pool covers the lantern's throw and illumination radii, plus the refresh margin.
            for (int y = center.y - 20; y <= center.y + 20; y++)
            for (int x = center.x - 20; x <= center.x + 20; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (!IsFloor(cell))
                    continue;

                uint key = DungeonTerrainTile.HashPosition(cell, seed);
                Vector3 point = floor.GetCellCenterWorld(cell);
                int edges = 0;
                for (int i = 0; i < Faces.Length; i++)
                {
                    if (!walls.HasTile(cell + Faces[i]))
                        continue;
                    edges |= 1 << i;
                    ShadeEdge(cell, point, i);
                }
                if (edges != 0)
                    DressEdge(cell, point, edges, key);
                else if (key % 79 == 0 && ClearAround(cell))
                    Stamp(compass, point, 1.23f, 0, .63f);
                else if (key % 42 == 0 && remains.Length > 0)
                    Stamp(remains[(key >> 12) % remains.Length], point, .59f, (key >> 8) % 360, .94f);
            }

            for (int i = count; i < pool.Count; i++)
                pool[i].enabled = false;
        }

        private void ShadeEdge(Vector3Int cell, Vector3 point, int side)
        {
            // A strip on every exposed edge and one radial quarter at each convex corner.
            // Only the clockwise end owns the quarter so adjacent faces never double it.
            const float depth = .42f;
            float width = floor.layoutGrid.cellSize.x;
            Vector3Int normal = Faces[side];
            Vector3Int tangent = Faces[(side + 1) % Faces.Length];
            Vector3 center = point + (Vector3)normal * ((width - depth) * .5f);
            Draw(wallShade, center, new Vector2(width, depth), -90 * side, Umber);
            if (IsFloor(cell + tangent) && IsFloor(cell + tangent + normal))
                Draw(cornerShade, center + (Vector3)tangent * ((width + depth) * .5f),
                    Vector2.one * depth, -90 * side, Umber);
        }

        private void DressEdge(Vector3Int cell, Vector3 point, int edges, uint key)
        {
            for (int i = 0; i < Faces.Length; i++)
            {
                Vector3Int face = Faces[i];
                Vector3Int next = Faces[(i + 1) % Faces.Length];
                if (edges == ((1 << i) | (1 << ((i + 1) % 4))) && (key >> 12) % 3 != 1)
                {
                    Draw(web, point + (Vector3)(face + next) * .028f, Vector2.one * .47f,
                        -90 * i, new Color(1f, .94f, .86f, .92f));
                    return;
                }
                if (edges != 1 << i)
                    continue;

                if (key % 13 == 0 && (key >> 8) % 2 == 0 && IsFloor(cell - face) && IsFloor(cell - next))
                {
                    Stamp(chain, point - (Vector3)face * .086f - (Vector3)next * .18f,
                        .85f, -90 * i, 1f, 2);
                    return;
                }
                if (key % 9 == 0 && walls.HasTile(cell + face + next))
                {
                    Draw(ring, point + (Vector3)face * .235f, new Vector2(.189f, .218f),
                        -90 * i, Color.white, 2);
                    return;
                }
            }

            if (key % 6 == 0 || (edges & (edges - 1)) != 0)
            {
                Vector3 edge = Vector3.zero;
                for (int i = 0; i < Faces.Length; i++)
                    if ((edges & (1 << i)) != 0)
                        edge += (Vector3)Faces[i];
                float width = .15f + (key >> 8) % 19 * .009f;
                Stamp(rubble, point + edge * (.24f - width * .51f), width, key % 360, .9f);
            }
        }

        private bool IsFloor(Vector3Int cell) => floor.HasTile(cell) && !walls.HasTile(cell);

        private bool ClearAround(Vector3Int cell)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (!IsFloor(cell + new Vector3Int(x, y, 0)))
                        return false;
            return true;
        }

        private void Stamp(Sprite sprite, Vector3 position, float width, float angle, float opacity, int order = -1)
        {
            if (sprite == null)
                return;

            foreach (var other in placed)
            {
                float spacing = .61f * (width + other.width);
                if ((other.position - position).sqrMagnitude < spacing * spacing)
                    return;
            }

            placed.Add((position, width));
            var size = new Vector2(width, width * sprite.rect.height / sprite.rect.width);
            if (sprite != compass)
            {
                Draw(contactShade, position, Vector2.one * (width * 1.36f), angle, Umber);
                Transform shadow = Draw(sprite, position, size, angle, new Color(.065f, .018f, .105f, .58f));
                shadows.Add((shadow, position, Mathf.Min(width * .112f, .056f)));
            }
            Draw(sprite, position, size, angle, new Color(1f, 1f, 1f, opacity), order);
        }

        private Transform Draw(Sprite sprite, Vector3 position, Vector2 size, float angle, Color tint, int order = -2)
        {
            if (sprite == null)
                return null;
            if (count == pool.Count)
            {
                var added = new GameObject("Masonry detail").AddComponent<SpriteRenderer>();
                added.transform.SetParent(transform, false);
                added.sharedMaterial = detailMaterial;
                pool.Add(added);
            }

            var detail = pool[count++];
            detail.enabled = true;
            detail.sprite = sprite;
            detail.sortingOrder = order;
            detail.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, angle));
            detail.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
            detail.color = tint;
            return detail.transform;
        }
    }
}
