using UnityEngine;
using UnityEngine.UI;

namespace OsrDungeon
{
    /// <summary>
    /// Moves the delver somewhere else behind a fade to black: dropping into a pit, climbing back out.
    /// World time keeps running. Whatever the hands hold comes along because it is parented to them.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverFall : MonoBehaviour
    {
        [Tooltip("Full-screen black graphic, transparent when idle. Without one the move is instant.")]
        [SerializeField] private Graphic fade;
        [SerializeField] private DelverProfile profile;

        private Rigidbody2D body;
        private Transform target;
        private double startedAt;
        private bool moved;

        /// <summary>True from the start of a fade until the screen is clear again.</summary>
        public bool IsBusy { get; private set; }
        public bool CanFall => !IsBusy;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            SetFade(0f);
        }

        public void Fall(Transform landing)
        {
            Begin(landing);
        }

        public void ClimbOut(Transform exit)
        {
            Begin(exit);
        }

        private void Begin(Transform destination)
        {
            if (IsBusy || destination == null)
                return;

            IsBusy = true;
            moved = false;
            target = destination;
            startedAt = Time.timeAsDouble;
            body.linearVelocity = Vector2.zero;
        }

        private void Update()
        {
            if (!IsBusy)
                return;

            float elapsed = (float)(Time.timeAsDouble - startedAt);
            if (!moved && (fade == null || elapsed >= profile.FadeDuration))
            {
                body.position = target.position;
                transform.position = target.position;
                body.linearVelocity = Vector2.zero;
                moved = true;
            }

            if (fade == null || elapsed >= profile.FadeDuration * 2f)
            {
                SetFade(0f);
                IsBusy = false;
                return;
            }

            SetFade(elapsed < profile.FadeDuration ? elapsed / profile.FadeDuration : 2f - elapsed / profile.FadeDuration);
        }

        private void SetFade(float alpha)
        {
            if (fade == null)
                return;

            Color color = fade.color;
            color.a = alpha;
            fade.color = color;
            fade.raycastTarget = false;
        }
    }
}
