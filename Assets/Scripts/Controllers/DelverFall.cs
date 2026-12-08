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
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.6f;

        private Rigidbody2D body;
        private Transform target;
        private double startedAt;
        private bool moved;

        /// <summary>True from the start of a fade until the screen is clear again.</summary>
        public bool IsBusy { get; private set; }
        public bool CanFall => !IsBusy;

        private void Awake()
        {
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
            if (!moved && (fade == null || elapsed >= fadeDuration))
            {
                body.position = target.position;
                transform.position = target.position;
                body.linearVelocity = Vector2.zero;
                moved = true;
            }

            if (fade == null || elapsed >= fadeDuration * 2f)
            {
                SetFade(0f);
                IsBusy = false;
                return;
            }

            SetFade(elapsed < fadeDuration ? elapsed / fadeDuration : 2f - elapsed / fadeDuration);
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
