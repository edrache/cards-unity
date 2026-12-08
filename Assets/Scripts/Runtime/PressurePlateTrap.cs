using UnityEngine;

namespace OsrDungeon
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class PressurePlateTrap : MonoBehaviour, IResettable
    {
        public enum TrapState
        {
            Armed,
            Wedged,
            Sprung
        }

        [SerializeField] private GameObject barrier;
        [SerializeField] private SpriteRenderer plate;
        [SerializeField] private PressurePlateProfile profile;

        private Color restColor;
        private bool barrierStartsActive;

        public TrapState State { get; private set; }
        public float ProbeRange => profile.ProbeRange;
        public Collider2D Target { get; private set; }

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(PressurePlateProfile)}", this);
                enabled = false;
                return;
            }
            Target = GetComponent<Collider2D>();
            restColor = plate.color;
            barrierStartsActive = barrier.activeSelf;
        }

        public void ResetToStart()
        {
            State = TrapState.Armed;
            plate.color = restColor;
            barrier.SetActive(barrierStartsActive);
        }

        public bool IsWithinProbeRange(Vector2 position)
        {
            return ((Vector2)transform.position - position).sqrMagnitude <= profile.ProbeRange * profile.ProbeRange;
        }

        public bool Wedge()
        {
            if (State != TrapState.Armed)
                return false;

            State = TrapState.Wedged;
            plate.color = profile.WedgedColor;
            return true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!enabled)
                return;

            if (State != TrapState.Armed || !other.TryGetComponent<DelverHands>(out _))
                return;

            State = TrapState.Sprung;
            plate.color = profile.SprungColor;
            barrier.SetActive(true);
            SoundEffects.PlayRandom(this, profile.PressSounds, profile.MixerGroup);
        }
    }
}
