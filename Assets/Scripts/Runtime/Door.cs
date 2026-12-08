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
        [Tooltip("Seconds it takes to lift the bar before a barred door opens.")]
        [SerializeField, Min(0f)] private float unbarDuration = 0.6f;

        private readonly Collider2D[] blockers = new Collider2D[8];
        private float barredSide;

        public DoorState State { get; private set; }
        public bool IsOpen => State == DoorState.Open;
        public LockProfile Lock => lockProfile;

        /// <summary>True when the door has a working lock that a key fits (it may be unlocked right now).</summary>
        public bool HasLock => lockProfile != null && lockProfile.HasTumblers;


        /// <summary>Seconds a key takes to turn in this door's lock, either way.</summary>
        public float KeyTurnDuration => HasLock ? lockProfile.KeyOpenDuration : openDuration;

        /// <summary>Lock-picking progress; kept for the door's lifetime so walking away never resets it.</summary>
        public LockAttempt Picking { get; private set; }

        /// <summary>The closed door's blocking collider; inactive while the door is open.</summary>
        public Collider2D Target { get; private set; }

        /// <summary>Trigger covering the doorway in every state, so an open door can still be reached and closed.</summary>
        public BoxCollider2D Doorway { get; private set; }

        /// <summary>Barred from one side: only a delver on that side can lift the bar.</summary>
        public bool IsBarred { get; private set; }

        public float InteractionRange => interactionRange;
        public float OpenDuration => IsBarred ? unbarDuration
            : State == DoorState.Locked ? lockProfile.KeyOpenDuration : openDuration;

        private void Awake()
        {
            Target = closedVisual.GetComponent<Collider2D>();
            Doorway = CreateDoorway();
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
            return (Doorway.ClosestPoint(position) - position).sqrMagnitude <= interactionRange * interactionRange;
        }

        public bool Owns(Collider2D collider)
        {
            return collider == Doorway || collider == Target;
        }

        public void Open()
        {
            IsBarred = false;
            State = DoorState.Open;
            ApplyState();
        }

        /// <summary>Swings an open door shut. A door that was locked stays merely closed: its lock is open.</summary>
        public void Close()
        {
            State = DoorState.Closed;
            ApplyState();
        }

        /// <summary>Turns a key in a closed door's lock. Picking starts over: the tumblers are set anew.</summary>
        public void LockWithKey()
        {
            if (State != DoorState.Closed || IsBarred || !HasLock)
                return;

            State = DoorState.Locked;
            Picking = new LockAttempt(lockProfile.CreateWindows());
            ApplyState();
        }

        /// <summary>True when no solid body (the delver included) stands in the doorway.</summary>
        public bool IsDoorwayClear()
        {
            Transform frame = Doorway.transform;
            Vector2 size = Vector2.Scale(Doorway.size, frame.lossyScale) * 0.8f;
            Vector2 center = frame.TransformPoint(Doorway.offset);
            int count = Physics2D.OverlapBox(center, size, frame.eulerAngles.z,
                new ContactFilter2D { useTriggers = false }, blockers);
            for (int i = 0; i < count; i++)
            {
                if (blockers[i] != Target)
                    return false;
            }

            return true;
        }

        /// <summary>Drops the bar on the side of <paramref name="position"/>; the door must be closed.</summary>
        public void Bar(Vector2 position)
        {
            if (State == DoorState.Open)
                return;

            IsBarred = true;
            barredSide = SideOf(position);
        }

        public bool CanUnbarFrom(Vector2 position)
        {
            return !IsBarred || SideOf(position) == barredSide;
        }

        private float SideOf(Vector2 position)
        {
            return Mathf.Sign(transform.InverseTransformPoint(position).y);
        }

        private BoxCollider2D CreateDoorway()
        {
            var doorway = new GameObject("Doorway");
            doorway.layer = closedVisual.layer;
            Transform frame = doorway.transform;
            frame.SetParent(closedVisual.transform.parent, false);
            frame.localPosition = closedVisual.transform.localPosition;
            frame.localRotation = closedVisual.transform.localRotation;
            frame.localScale = closedVisual.transform.localScale;
            var box = doorway.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            if (closedVisual.TryGetComponent(out BoxCollider2D closedBox))
                box.offset = closedBox.offset;
            return box;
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
            if (Doorway != null)
                Doorway.size = size;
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
