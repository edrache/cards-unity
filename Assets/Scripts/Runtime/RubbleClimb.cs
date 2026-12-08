using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// The way out of a pit: a rubble slope climbed handhold by handhold with the lock-picking gesture.
    /// A miss slips one handhold back; walking away keeps the handholds already reached.
    /// </summary>
    public sealed class RubbleClimb : MonoBehaviour
    {
        [SerializeField] private PrototypeHud hud;
        [Tooltip("Where the delver comes out, beside the trapdoor above.")]
        [SerializeField] private Transform exitPoint;
        [SerializeField, Min(1)] private int handholds = 5;
        [SerializeField, Min(0f)] private float earliest = 1.6f;
        [SerializeField, Min(0f)] private float latest = 2.3f;
        [SerializeField, Min(0.1f)] private float cue = 3.0f;
        [SerializeField, Min(0.1f)] private float range = 1.0f;

        private LockAttempt attempt;
        private bool shown;

        private void Awake()
        {
            attempt = NewAttempt();
        }

        public bool IsInRange(Vector2 position)
        {
            return ((Vector2)transform.position - position).sqrMagnitude <= range * range;
        }

        /// <summary>
        /// Call every frame. Returns true while the delver is at the rubble: the press belongs to the climb.
        /// </summary>
        public bool Handle(bool pressed, Vector2 delverPosition, DelverFall fall)
        {
            if (!IsInRange(delverPosition) || (fall != null && fall.IsBusy))
            {
                attempt.Cancel();
                Hide();
                return false;
            }

            double now = Time.timeAsDouble;
            attempt.Update(now);
            if (pressed)
            {
                if (!attempt.IsRunning)
                    attempt.Start(now);
                else if (attempt.Confirm(now) == LockStep.Opened)
                {
                    attempt = NewAttempt();
                    Hide();
                    if (fall != null)
                        fall.ClimbOut(exitPoint);

                    return true;
                }
            }

            if (!shown)
            {
                hud.SetAnchor(transform);
                shown = true;
            }

            if (attempt.IsRunning)
                hud.ShowLock("Climbing\nPress when the needle is in gold", attempt.WindowStart, attempt.WindowEnd,
                    attempt.Progress(now), attempt.Reached, attempt.TumblerCount);
            else
                hud.ShowMessage(attempt.Reached > 0 ? "Keep climbing (Interact)" : "Rubble slope\nInteract  Climb out");

            return true;
        }

        private void Hide()
        {
            if (!shown)
                return;

            shown = false;
            hud.HideInteraction();
        }

        private LockAttempt NewAttempt()
        {
            var windows = new LockWindow[handholds];
            for (int i = 0; i < handholds; i++)
                windows[i] = new LockWindow(earliest, latest, cue);

            return new LockAttempt(windows);
        }
    }
}
