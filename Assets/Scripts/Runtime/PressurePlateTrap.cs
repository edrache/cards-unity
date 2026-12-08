using UnityEngine;

namespace OsrDungeon
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class PressurePlateTrap : MonoBehaviour
    {
        public enum TrapState
        {
            Armed,
            Wedged,
            Sprung
        }

        [SerializeField] private GameObject barrier;
        [SerializeField] private SpriteRenderer plate;
        [SerializeField] private Color wedgedColor = new Color32(149, 206, 163, 255);
        [SerializeField] private Color sprungColor = new Color32(225, 133, 107, 255);
        [SerializeField, Min(0.1f)] private float probeRange = 2.5f;

        public TrapState State { get; private set; }
        public float TwoHandedRange => probeRange;
        public Collider2D Target { get; private set; }

        private void Awake()
        {
            Target = GetComponent<Collider2D>();
        }

        public bool IsWithinProbeRange(Vector2 position)
        {
            return ((Vector2)transform.position - position).sqrMagnitude <= probeRange * probeRange;
        }

        public bool Wedge()
        {
            if (State != TrapState.Armed)
                return false;

            State = TrapState.Wedged;
            plate.color = wedgedColor;
            return true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (State != TrapState.Armed || !other.TryGetComponent<DelverHands>(out _))
                return;

            State = TrapState.Sprung;
            plate.color = sprungColor;
            barrier.SetActive(true);
        }
    }
}
