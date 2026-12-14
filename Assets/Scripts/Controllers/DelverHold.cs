using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Keeps the delver busy in place for a while: caught on a wire, knocked down by a bolt, or carefully
    /// stepping over a wire.
    /// Movement and hands are blocked while busy; world time and the lantern keep running.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverHold : MonoBehaviour
    {
        private const float FlashDuration = 0.25f;

        [SerializeField] private BoltTarget target;
        [SerializeField] private DelverHands hands;
        [SerializeField] private DelverProfile profile;
        [Tooltip("Delver sprites tinted while knocked down.")]
        [SerializeField] private SpriteRenderer[] tinted = new SpriteRenderer[0];

        private Rigidbody2D body;
        private Color[] restColors;
        private double startedAt;
        private double endsAt;
        private enum Mode
        {
            Free,
            Stumbling,
            Down,
            Stepping
        }

        private Vector2 destination;
        private Mode mode;

        public bool IsBusy => mode != Mode.Free;
        public bool IsDown => mode == Mode.Down;

        public KnockdownPose Pose => IsDown
            ? KnockdownPose.Sample(Time.timeAsDouble - startedAt, endsAt - startedAt) : default;
        public float StumbleAmount => mode == Mode.Stumbling
            ? Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0, (float)(endsAt - startedAt), (float)(Time.timeAsDouble - startedAt))) : 0f;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            restColors = new Color[tinted.Length];
            for (int i = 0; i < tinted.Length; i++)
                restColors[i] = tinted[i] != null ? tinted[i].color : Color.white;
        }

        private void OnEnable()
        {
            if (target != null)
            {
                target.Hit += OnBolt;
                target.Tripped += OnTripped;
            }
        }

        private void OnDisable()
        {
            if (restColors != null)
                Tint(false, false);
            mode = Mode.Free;
            if (target != null)
            {
                target.Hit -= OnBolt;
                target.Tripped -= OnTripped;
            }
        }

        /// <summary>Knocks the delver down; a stumble turns into a knockdown, anything else refuses it.</summary>
        public bool KnockDown()
        {
            if (mode != Mode.Free && mode != Mode.Stumbling)
                return false;

            Begin(Mode.Down, profile.KnockdownDuration);
            return true;
        }

        /// <summary>Holds the delver in place for <paramref name="duration"/>, as when a foot catches a wire.</summary>
        public bool Stumble(float duration)
        {
            if (IsBusy)
                return false;

            Begin(Mode.Stumbling, duration);
            return true;
        }

        /// <summary>Holds the delver still for <paramref name="duration"/>, then moves them to <paramref name="to"/>.</summary>
        public bool StepTo(Vector2 to, float duration)
        {
            if (IsBusy)
                return false;

            Begin(Mode.Stepping, duration);
            destination = to;
            return true;
        }

        private void Begin(Mode next, float duration)
        {
            mode = next;
            startedAt = Time.timeAsDouble;
            endsAt = startedAt + duration;
            body.linearVelocity = Vector2.zero;
        }

        private void OnBolt(BoltTarget hit, Vector2 direction)
        {
            if (KnockDown() && hands != null)
                hands.Notify("A bolt knocks you down.");
        }

        private void OnTripped(BoltTarget tripped, float seconds)
        {
            Stumble(seconds);
        }

        private void Update()
        {
            if (!IsBusy)
                return;

            double now = Time.timeAsDouble;
            if (now >= endsAt)
            {
                if (mode == Mode.Stepping)
                {
                    body.position = destination;
                    transform.position = destination;
                }

                mode = Mode.Free;
                Tint(false, false);
                return;
            }

            body.linearVelocity = Vector2.zero;
            if (mode == Mode.Down)
                Tint(true, now - startedAt < FlashDuration);
        }

        private void Tint(bool down, bool flash)
        {
            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] != null)
                    tinted[i].color = !down ? restColors[i] : restColors[i] * (flash ? profile.HitFlash : profile.DownTint);
            }
        }
    }
}
