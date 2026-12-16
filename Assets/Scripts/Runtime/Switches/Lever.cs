using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// A lever that keeps its position. Pulling it holds the delver for a moment (world time passes), then flips
    /// it and sends the new state to its targets, with the delver as the activator.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class Lever : MonoBehaviour
    {
        [SerializeField] private LeverProfile profile;
        [SerializeField] private SpriteRenderer handle;
        [SerializeField] private bool startsOn;
        [Tooltip("Components implementing ISwitchTarget (station reset, later doors and gates).")]
        [SerializeField] private MonoBehaviour[] targets = new MonoBehaviour[0];

        internal Renderer HandleModel { get; set; }
        internal bool PointsAtHandle(Vector2 point)
        {
            if (HandleModel == null) return false;
            Bounds bounds = HandleModel.bounds;
            bounds.Expand(.09f);
            return bounds.Contains(new Vector3(point.x, point.y, bounds.center.z));
        }

        private Collider2D area;
        private GameObject puller;
        private double flipsAt;

        public bool IsOn { get; private set; }
        public bool IsPulling { get; private set; }

        private void OnValidate()
        {
            SwitchTargets.Validate<ISwitchTarget>(this, targets);
        }

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(LeverProfile)}", this);
                enabled = false;
                return;
            }
            SwitchTargets.Validate<ISwitchTarget>(this, targets);
            area = GetComponent<Collider2D>();
            IsOn = startsOn;
            Show();
        }

        public bool IsInReach(Vector2 position)
        {
            return Vector2.Distance(area.ClosestPoint(position), position) <= profile.Reach;
        }

        public bool IsUnderPointer(Vector2 world)
        {
            return area.OverlapPoint(world);
        }

        /// <summary>Starts a pull; refused while one is under way or when the delver cannot be held.</summary>
        public bool Pull(GameObject activator, DelverHold hold)
        {
            if (IsPulling || (hold != null && !hold.Stumble(profile.PullDuration)))
                return false;

            IsPulling = true;
            puller = activator;
            flipsAt = Time.timeAsDouble + profile.PullDuration;
            return true;
        }

        private void Update()
        {
            if (!IsPulling || Time.timeAsDouble < flipsAt)
                return;

            IsPulling = false;
            IsOn = !IsOn;
            Show();
            SoundEffects.PlayRandom(this, profile.PullSounds, profile.MixerGroup);
            GameObject activator = puller;
            puller = null;
            SwitchTargets.Send(targets, new SwitchSignal(IsOn, activator));
        }

        private void Show()
        {
            if (handle != null)
                handle.sprite = IsOn ? profile.OnSprite : profile.OffSprite;
        }
    }
}
