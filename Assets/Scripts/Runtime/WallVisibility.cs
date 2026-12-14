using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>
    /// Darkens wall tiles the lantern cannot see. The wall tilemap's shadow caster keeps floor behind walls dark,
    /// but never shadows the walls themselves, so walls around a corner would still be lit. This checks every
    /// wall tile within the light's radius: a tile stays lit when a straight line from the light reaches one of
    /// its exposed faces without crossing anything that casts a shadow (walls, closed doors); otherwise its tile
    /// colour fades to black.
    /// </summary>
    [DefaultExecutionOrder(110)] // Read the flame position after the hand animation.
    [RequireComponent(typeof(Tilemap))]
    public sealed class WallVisibility : MonoBehaviour
    {
        [Tooltip("The lantern light; walls are tested from its position, within its outer radius.")]
        [SerializeField] private Light2D lightSource;
        [Tooltip("Seconds between visibility checks.")]
        [SerializeField, Min(0.02f)] private float refreshInterval = 0.1f;
        [Tooltip("Colour multiplier of a wall the light cannot see.")]
        [SerializeField] private Color hiddenColor = Color.black;
        [Tooltip("How fast a wall fades between lit and hidden, in full fades per second.")]
        [SerializeField, Min(0.1f)] private float fadeSpeed = 6f;

        private const float FaceOffset = 0.02f;
        private const float FaceInset = 0.06f;

        private static readonly Vector3Int[] Faces = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
        private static readonly Vector3Int[] Corners =
        {
            new Vector3Int(1, 1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, -1, 0)
        };

        private readonly Dictionary<Vector3Int, float> brightness = new Dictionary<Vector3Int, float>();
        private readonly HashSet<Vector3Int> visible = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> fading = new List<Vector3Int>();
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private readonly Dictionary<Collider2D, ShadowCaster2D> casters = new Dictionary<Collider2D, ShadowCaster2D>();

        private static readonly int Lantern = Shader.PropertyToID("_Lantern");
        private MaterialPropertyBlock lighting;
        private TilemapRenderer wallRenderer;
        private Tilemap walls;
        private ContactFilter2D filter;
        private double nextRefreshAt;

        private void Awake()
        {
            walls = GetComponent<Tilemap>();
            wallRenderer = GetComponent<TilemapRenderer>();
            lighting = new MaterialPropertyBlock();
            filter = ContactFilter2D.noFilter;
            filter.useTriggers = false;
        }

        internal Light2D Source => lightSource;

        private void OnDisable()
        {
            SetLantern(Vector4.zero);
            foreach (Vector3Int cell in brightness.Keys)
                walls.SetColor(cell, Color.white);
            brightness.Clear();
            visible.Clear();
        }

        private void LateUpdate()
        {
            Vector4 flame = Vector4.zero;
            if (lightSource != null && lightSource.isActiveAndEnabled)
            {
                Vector3 p = lightSource.transform.position;
                flame = new Vector4(p.x, p.y, lightSource.pointLightOuterRadius, lightSource.intensity);
            }
            SetLantern(flame);
        }

        private void SetLantern(Vector4 flame)
        {
            if (wallRenderer == null)
                return;
            wallRenderer.GetPropertyBlock(lighting);
            lighting.SetVector(Lantern, flame);
            wallRenderer.SetPropertyBlock(lighting);
        }

        private void Update()
        {
            if (Time.timeAsDouble >= nextRefreshAt)
            {
                nextRefreshAt = Time.timeAsDouble + refreshInterval;
                Refresh();
            }

            Fade(Time.deltaTime);
        }

        private void Refresh()
        {
            visible.Clear();
            if (lightSource == null || !lightSource.isActiveAndEnabled)
                return;

            Vector2 eye = lightSource.transform.position;
            float radius = lightSource.pointLightOuterRadius;
            Vector3Int min = walls.WorldToCell(eye - new Vector2(radius, radius));
            Vector3Int max = walls.WorldToCell(eye + new Vector2(radius, radius));

            for (int y = min.y; y <= max.y; y++)
            for (int x = min.x; x <= max.x; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (!walls.HasTile(cell))
                    continue;

                bool seen = CanSee(eye, cell);
                if (seen)
                    visible.Add(cell);
                if (!brightness.ContainsKey(cell))
                    Track(cell, seen ? 1f : 0f);
            }
        }

        /// <summary>True when an unobstructed line from the eye reaches an exposed face of the wall cell.</summary>
        private bool CanSee(Vector2 eye, Vector3Int cell)
        {
            Vector3 size = walls.layoutGrid.cellSize;
            Vector2 centre = walls.GetCellCenterWorld(cell);
            float halfX = size.x * 0.5f;
            float halfY = size.y * 0.5f;

            foreach (Vector3Int face in Faces)
            {
                if (walls.HasTile(cell + face))
                    continue;

                var normal = new Vector2(face.x, face.y);
                Vector2 faceCentre = centre + new Vector2(normal.x * halfX, normal.y * halfY);
                if (Vector2.Dot(eye - faceCentre, normal) <= 0f)
                    continue;

                // Three points just outside the face: its middle and near both ends.
                var along = new Vector2(Mathf.Abs(normal.y) * (halfX - FaceInset), Mathf.Abs(normal.x) * (halfY - FaceInset));
                Vector2 outside = faceCentre + normal * FaceOffset;
                if (IsClear(eye, outside) || IsClear(eye, outside + along) || IsClear(eye, outside - along))
                    return true;
            }

            // A room's inner corner tile has no exposed face; only its corner touches the floor diagonally.
            foreach (Vector3Int corner in Corners)
            {
                if (walls.HasTile(cell + corner))
                    continue;

                var diagonal = new Vector2(corner.x, corner.y);
                Vector2 point = centre + new Vector2(diagonal.x * halfX, diagonal.y * halfY);
                if (Vector2.Dot(eye - point, diagonal) > 0f && IsClear(eye, point + diagonal * FaceOffset))
                    return true;
            }

            return false;
        }

        private bool IsClear(Vector2 from, Vector2 to)
        {
            Physics2D.Linecast(from, to, filter, hits);
            foreach (RaycastHit2D hit in hits)
            {
                if (CastsShadow(hit.collider))
                    return false;
            }

            return true;
        }

        /// <summary>Only what blocks the light blocks sight: colliders with an active shadow caster.</summary>
        private bool CastsShadow(Collider2D collider)
        {
            if (!casters.TryGetValue(collider, out ShadowCaster2D caster))
            {
                caster = collider.GetComponent<ShadowCaster2D>();
                casters[collider] = caster;
            }

            return caster != null && caster.isActiveAndEnabled && caster.castsShadows;
        }

        private void Track(Vector3Int cell, float value)
        {
            walls.SetTileFlags(cell, TileFlags.None);
            brightness[cell] = value;
            walls.SetColor(cell, Color.Lerp(hiddenColor, Color.white, value));
        }

        private void Fade(float deltaTime)
        {
            fading.Clear();
            foreach (KeyValuePair<Vector3Int, float> entry in brightness)
            {
                float target = visible.Contains(entry.Key) ? 1f : 0f;
                if (!Mathf.Approximately(entry.Value, target))
                    fading.Add(entry.Key);
            }

            foreach (Vector3Int cell in fading)
            {
                float target = visible.Contains(cell) ? 1f : 0f;
                float value = Mathf.MoveTowards(brightness[cell], target, fadeSpeed * deltaTime);
                brightness[cell] = value;
                walls.SetColor(cell, Color.Lerp(hiddenColor, Color.white, value));
            }
        }
    }
}
