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
        [SerializeField] private RubbleClimbProfile profile;

        private LockAttempt attempt;
        private bool shown;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(RubbleClimbProfile)}", this);
                enabled = false;
                return;
            }
            attempt = NewAttempt();
        }

        public bool IsInRange(Vector2 position)
        {
            return ((Vector2)transform.position - position).sqrMagnitude <= profile.Range * profile.Range;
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
                {
                    attempt.Start(now);
                    SoundEffects.PlayRandom(this, profile.ClimbSounds, profile.MixerGroup);
                }
                else if (Climbed(attempt.Confirm(now)))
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

        /// <summary>Sounds every handhold reached; true once the top is reached.</summary>
        private bool Climbed(LockStep step)
        {
            if (step == LockStep.Advanced || step == LockStep.Opened)
                SoundEffects.PlayRandom(this, profile.ClimbSounds, profile.MixerGroup);
            return step == LockStep.Opened;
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
            var windows = new LockWindow[profile.Handholds];
            for (int i = 0; i < profile.Handholds; i++)
                windows[i] = new LockWindow(profile.Earliest, profile.Latest, profile.Cue);

            return new LockAttempt(windows);
        }
    }
}
