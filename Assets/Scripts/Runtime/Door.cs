using UnityEngine;

namespace OsrDungeon
{
    public enum DoorState
    {
        Open,
        Closed,
        Locked
    }

    /// <summary>
    /// A door that fills a doorway. While not open, the closed visual's collider and shadow caster block
    /// movement, the pole and the lantern light like a wall. The prefab is authored for a door in a wall
    /// running east-west (it spans the X axis); rotate it 90 degrees for north-south walls.
    /// </summary>
    public sealed class Door : MonoBehaviour
    {
        [SerializeField] private DoorState initialState = DoorState.Closed;
        [SerializeField] private LockProfile lockProfile;
        [Tooltip("Blocks while the door is not open: SpriteRenderer (Tiled), BoxCollider2D and ShadowCaster2D.")]
        [SerializeField] private GameObject closedVisual;
        [SerializeField] private GameObject openVisual;
        [SerializeField] private SpriteRenderer lockPlate;
        [SerializeField, Range(1, 4)] private int widthInTiles = 2;
        [Tooltip("World size of one dungeon tile (the Dungeon Grid cell size).")]
        [SerializeField, Min(0.05f)] private float tileSize = 0.5f;
        [SerializeField, Min(0.1f)] private float interactionRange = 1.45f;
        [Tooltip("Seconds it takes to open an unlocked closed door.")]
        [SerializeField, Min(0f)] private float openDuration = 0.5f;

        public DoorState State { get; private set; }
        public bool IsOpen => State == DoorState.Open;
        public LockProfile Lock => lockProfile;

        /// <summary>Lock-picking progress; kept for the door's lifetime so walking away never resets it.</summary>
        public LockAttempt Picking { get; private set; }

        public Collider2D Target { get; private set; }
        public float InteractionRange => interactionRange;
        public float OpenDuration => State == DoorState.Locked ? lockProfile.KeyOpenDuration : openDuration;

        private void Awake()
        {
            Target = closedVisual.GetComponent<Collider2D>();
            State = initialState;
            if (State == DoorState.Locked && (lockProfile == null || !lockProfile.HasTumblers))
            {
                Debug.LogError($"Locked door '{name}' has no lock profile with tumblers; it behaves as a closed door.", this);
                State = DoorState.Closed;
            }

            if (State == DoorState.Locked)
                Picking = new LockAttempt(lockProfile.CreateWindows());

            ApplyWidth();
            ApplyState();
        }

        public bool IsInRange(Vector2 position)
        {
            Vector2 nearest = Target != null ? Target.ClosestPoint(position) : (Vector2)transform.position;
            return (nearest - position).sqrMagnitude <= interactionRange * interactionRange;
        }

        public void Open()
        {
            State = DoorState.Open;
            ApplyState();
        }

        public void SetWidth(int tiles)
        {
            widthInTiles = Mathf.Clamp(tiles, 1, 4);
            ApplyWidth();
        }

        private void ApplyState()
        {
            closedVisual.SetActive(State != DoorState.Open);
            if (openVisual != null)
                openVisual.SetActive(State == DoorState.Open);

            if (lockPlate != null)
            {
                lockPlate.enabled = true;
                lockPlate.gameObject.SetActive(State == DoorState.Locked);
                if (lockProfile != null)
                    lockPlate.color = lockProfile.PlateColor;
            }
        }

        private void ApplyWidth()
        {
            var size = new Vector2(widthInTiles * tileSize, tileSize);
            Resize(closedVisual, size);
            Resize(openVisual, size);
        }

        private static void Resize(GameObject visual, Vector2 size)
        {
            if (visual == null)
                return;

            if (visual.TryGetComponent(out SpriteRenderer sprite) && sprite.drawMode != SpriteDrawMode.Simple)
                sprite.size = size;
            if (visual.TryGetComponent(out BoxCollider2D box))
                box.size = size;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Renderer and collider changes send messages, which Unity forbids inside OnValidate.
            UnityEditor.EditorApplication.delayCall -= PreviewInEditor;
            UnityEditor.EditorApplication.delayCall += PreviewInEditor;
        }

        /// <summary>Edit-time preview of width and lock plate; at runtime Awake and ApplyState drive them.</summary>
        private void PreviewInEditor()
        {
            if (this == null || closedVisual == null || Application.isPlaying)
                return;

            ApplyWidth();
            if (lockPlate != null)
            {
                lockPlate.enabled = initialState == DoorState.Locked;
                if (lockProfile != null)
                    lockPlate.color = lockProfile.PlateColor;
            }
        }
#endif
    }
}
