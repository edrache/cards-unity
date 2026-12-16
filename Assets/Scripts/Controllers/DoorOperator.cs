using UnityEngine;
using UnityEngine.InputSystem;

namespace OsrDungeon
{
    /// <summary>
    /// Lets the delver work any door in reach: a closed door takes a short timed action, a locked door
    /// opens with a pocket key of its lock type (never used up) or is picked through its <see cref="LockAttempt"/>.
    /// A tap opens or shuts a door. Holding on secures it while the reticle fills: a door with a lock is locked
    /// with its key type, any other door is barred from the delver's side.
    /// With a pointer, the door under the <see cref="PointerReticle"/> is worked and the hint sits beside it;
    /// without one (gamepad), the nearest door is worked and the hint sits on the door.
    /// World time keeps running throughout; leaving the door pauses picking without losing progress.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(DelverAim), typeof(KeyRing))]
    public sealed class DoorOperator : MonoBehaviour
    {
        private const double FeedbackDuration = 0.9;

        private enum Action
        {
            None,
            Timed,
            Picking,
            Securing
        }

        [SerializeField] private InputActionAsset actions;
        [SerializeField] private PrototypeHud hud;
        [SerializeField] private PointerReticle reticle;
        [SerializeField] private DelverProfile profile;

        private readonly Collider2D[] nearby = new Collider2D[16];
        private Rigidbody2D body;
        private DelverAim aim;
        private KeyRing keys;
        private string pointerBinding;
        private string padBinding;

        private Door focused;
        private bool focusedInReach;
        private Door shown;
        private Door active;
        private Action action;
        private bool timedUsesKey;
        private bool securingFromOpen;
        private double timedStartedAt;
        private double timedEndsAt;
        private string status;
        private string feedback;
        private double feedbackUntil;
        private string panelText;
        private bool panelShowsLock;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            aim = GetComponent<DelverAim>();
            keys = GetComponent<KeyRing>();
            InputAction interact = actions.FindAction("Player/Interact", throwIfNotFound: true);
            pointerBinding = ReadBindings(interact, "Keyboard&Mouse");
            padBinding = ReadBindings(interact, "Gamepad");
        }

        private void OnDisable()
        {
            Interrupt();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                Interrupt();
        }

        /// <summary>Chooses the door to work on. Returns true when the pointer rests on a door.</summary>
        public bool UpdateFocus(bool requireAim)
        {
            bool aimedInReach = false;
            Door aimed = requireAim ? FindDoorUnderPointer(out aimedInReach) : null;
            // A running action keeps the hands on its door; lock picking also ends when the pointer leaves it.
            bool keepActive = action != Action.None && active != null && !active.IsOpen
                && active.IsInRange(body.position) && !(requireAim && action == Action.Picking && aimed != active);
            if (keepActive)
            {
                focused = active;
                focusedInReach = true;
            }
            else
            {
                focused = requireAim ? aimed : FindNearestDoor();
                focusedInReach = requireAim ? aimedInReach : focused != null;
            }

            return requireAim && focused != null;
        }

        /// <summary>
        /// Runs door actions and hints. <paramref name="held"/> is whether the press is still down.
        /// Returns true when the press was used on a door.
        /// </summary>
        public bool Handle(bool pressed, bool held, bool requireAim)
        {
            double now = Time.timeAsDouble;
            if (focused != shown)
            {
                if (action != Action.None && focused != active)
                    Interrupt();

                shown = focused;
                if (focused != null)
                    hud.SetAnchor(focused.transform);
            }

            // While an action runs the hands are already on the door: any press belongs to it.
            bool hit = pressed && focused != null && (focusedInReach || action != Action.None);
            float fill = -1f;
            switch (action)
            {
                case Action.Timed:
                    if (now >= timedEndsAt)
                        CompleteTimed(now);
                    else
                        fill = Progress(timedStartedAt, timedEndsAt, now);
                    break;

                case Action.Picking:
                    UpdatePicking(hit, now);
                    break;

                case Action.Securing:
                    fill = UpdateSecuring(held, now);
                    break;

                default:
                    if (hit)
                        Begin(focused, now);
                    break;
            }

            Present(now, fill, requireAim ? pointerBinding : padBinding, requireAim);
            return hit;
        }

        /// <summary>The door whose doorway is under the pointer; <paramref name="inReach"/> says if the hands get there.</summary>
        private Door FindDoorUnderPointer(out bool inReach)
        {
            inReach = false;
            Door door = AtPoint(aim.PointerWorld, out inReach);
            if (door != null || !aim.Uses3DView) return door;
            // Sample the lock and upper leaf while keeping the same reach and occlusion checks.
            return AtPoint(aim.PointerOnControl(1.05f), out inReach)
                ?? AtPoint(aim.PointerOnControl(1.95f), out inReach);
        }

        private Door AtPoint(Vector2 point, out bool inReach)
        {
            inReach = false;
            int count = Physics2D.OverlapPoint(point, new ContactFilter2D { useTriggers = true }, nearby);
            for (int i = 0; i < count; i++)
            {
                Door door = nearby[i].GetComponentInParent<Door>();
                if (door == null || !door.Owns(nearby[i]))
                    continue;

                Vector2 nearest = door.Doorway.ClosestPoint(body.position);
                inReach = aim.CanReach(nearest, door.InteractionRange, door.Target);
                if (!inReach && aim.Uses3DView && !aim.HasClearPath(nearest, door.Target))
                    continue;
                return door;
            }

            return null;
        }

        /// <summary>The nearest reachable door, for input without a pointer (gamepad).</summary>
        private Door FindNearestDoor()
        {
            Vector2 position = body.position;
            int count = Physics2D.OverlapCircle(position, profile.SearchRadius, new ContactFilter2D { useTriggers = true }, nearby);
            Door best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Door door = nearby[i].GetComponentInParent<Door>();
                if (door == null || door.Doorway != nearby[i] || !door.IsInRange(position))
                    continue;

                Vector2 nearest = door.Doorway.ClosestPoint(position);
                float distance = (nearest - position).sqrMagnitude;
                if (distance < bestDistance && aim.CanReach(nearest, door.InteractionRange, door.Target))
                {
                    best = door;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private bool UsesKey(Door door)
        {
            return !door.IsBarred && door.State == DoorState.Locked && HasKeyFor(door);
        }

        /// <summary>A key fits the door's lock and there is one in the pocket.</summary>
        private bool CanLock(Door door)
        {
            return door.HasLock && HasKeyFor(door);
        }

        private bool HasKeyFor(Door door)
        {
            return door.HasLock && keys.Has(door.Lock);
        }

        private void Begin(Door door, double now)
        {
            if (door.IsOpen)
            {
                if (!door.IsDoorwayClear())
                {
                    Feedback("Something is in the doorway.", now);
                    return;
                }

                active = door;
                aim.Reach(0.13f);
                door.Close();
                SoundEffects.PlayRandom(this, profile.DoorCloseSounds, profile.DoorMixerGroup);
                StartSecuring(true, now);
                return;
            }

            if (!door.CanUnbarFrom(body.position))
            {
                Rattle(door);
                Feedback("It does not budge.", now);
                return;
            }

            active = door;
            if (!door.IsBarred && door.State == DoorState.Closed)
            {
                // A tap opens the door, a hold secures it: decided when the press ends or runs long.
                StartSecuring(false, now);
                return;
            }

            if (door.IsBarred || UsesKey(door))
            {
                BeginTimed(door, now);
                return;
            }

            aim.Reach(0.13f);
            action = Action.Picking;
            door.Picking.Start(now);
            UpdatePicking(false, now);
        }

        private void StartSecuring(bool fromOpen, double now)
        {
            action = Action.Securing;
            securingFromOpen = fromOpen;
            timedStartedAt = now;
        }

        private void BeginTimed(Door door, double now)
        {
            aim.Reach(0.13f);
            action = Action.Timed;
            timedUsesKey = UsesKey(door);
            timedStartedAt = now;
            timedEndsAt = now + door.OpenDuration;
            status = door.IsBarred ? "Lifting the bar..." : timedUsesKey ? "Turning the key..." : "Opening...";
        }

        private void CompleteTimed(double now)
        {
            action = Action.None;
            if (timedUsesKey)
                PlayLock(active, active.Lock.BoltSounds);
            OpenDoor();
            Feedback("Door open", now);
        }

        private void OpenDoor()
        {
            active.Open();
            SoundEffects.PlayRandom(this, profile.DoorOpenSounds, profile.DoorMixerGroup);
        }

        private void Rattle(Door door)
        {
            PlayLock(door, door.Lock != null ? door.Lock.RattleSounds : null);
        }

        private void PlayLock(Door door, AudioClip[] clips)
        {
            if (door.Lock != null)
                SoundEffects.PlayRandom(this, clips, door.Lock.MixerGroup);
        }

        private float UpdateSecuring(bool held, double now)
        {
            bool tapping = !securingFromOpen && now - timedStartedAt < profile.TapDuration;
            if (!held)
            {
                action = Action.None;
                if (securingFromOpen)
                    Feedback("Door closed", now);
                else if (tapping)
                    BeginTimed(active, now);
                return -1f;
            }

            if (tapping)
                return -1f;

            bool locking = CanLock(active);
            float duration = locking ? active.KeyTurnDuration : profile.BarHoldDuration;
            float progress = Progress(timedStartedAt, timedStartedAt + duration, now);
            if (progress < 1f)
                return progress;

            action = Action.None;
            aim.Reach(0.13f);
            if (locking)
            {
                active.LockWithKey();
                PlayLock(active, active.Lock.BoltSounds);
                Feedback("Door locked", now);
            }
            else
            {
                active.Bar(body.position);
                Feedback("Door barred", now);
            }

            return -1f;
        }

        private static float Progress(double start, double end, double now)
        {
            return end > start ? Mathf.Clamp01((float)((now - start) / (end - start))) : 1f;
        }

        private void UpdatePicking(bool hit, double now)
        {
            LockAttempt picking = active.Picking;
            if (hit)
            {
                aim.Reach(0.13f);
                Report(picking.Confirm(now), now);
            }

            Report(picking.Update(now), now);
        }

        private void Report(LockStep step, double now)
        {
            bool single = active.Picking.TumblerCount == 1;
            switch (step)
            {
                case LockStep.Opened:
                    action = Action.None;
                    PlayLock(active, active.Lock.BoltSounds);
                    OpenDoor();
                    Feedback("Door open", now);
                    break;
                case LockStep.Early:
                    Rattle(active);
                    Feedback(single ? "Too early." : "Too early - a tumbler slipped.", now);
                    break;
                case LockStep.Late:
                    Rattle(active);
                    Feedback(single ? "Too late." : "Too late - a tumbler slipped.", now);
                    break;
            }
        }

        private void Interrupt()
        {
            if (action == Action.None)
                return;

            if (action == Action.Picking)
                active.Picking.Cancel();

            Action interrupted = action;
            action = Action.None;
            if (interrupted == Action.Securing && !securingFromOpen)
                return;

            Feedback(interrupted == Action.Securing ? "Door closed"
                : active.State == DoorState.Locked && active.Picking.Reached > 0
                ? "Attempt paused. Come back to continue."
                : "Interrupted.", Time.timeAsDouble);
        }

        /// <summary>Shows what the hands can do: beside the reticle with a pointer, on the door without one.</summary>
        private void Present(double now, float fill, string binding, bool pointer)
        {
            bool feedbackShown = now < feedbackUntil;
            string message;
            bool actionable = true;
            switch (action)
            {
                case Action.Timed:
                    message = status;
                    break;
                case Action.Securing:
                    if (!securingFromOpen && now - timedStartedAt < profile.TapDuration)
                        message = Describe(active, binding, out actionable);
                    else
                        message = CanLock(active) ? "Turning the key...\nKeep holding to lock"
                            : securingFromOpen ? "Door closed\nKeep holding to bar it" : "Keep holding to bar the door";
                    break;
                case Action.Picking:
                    message = feedbackShown ? feedback : $"{active.Lock.DisplayName} lock\n{binding}  when the needle is in gold";
                    break;
                default:
                    message = feedbackShown ? feedback : focused != null ? Describe(focused, binding, out actionable) : null;
                    if (feedbackShown)
                        actionable = false;
                    break;
            }

            if (pointer)
            {
                if (message != null)
                    reticle.Offer(message, actionable, action != Action.None || feedbackShown
                        ? PointerReticle.PriorityAction : PointerReticle.PriorityTarget);
                if (fill >= 0f)
                    reticle.OfferFill(fill);
            }

            if (action == Action.Picking)
            {
                LockAttempt picking = active.Picking;
                string label = pointer ? $"{active.Lock.DisplayName} lock" : message;
                hud.ShowLock(label, picking.WindowStart, picking.WindowEnd, picking.Progress(now),
                    picking.Reached, picking.TumblerCount);
                panelShowsLock = true;
                return;
            }

            // The panel on the door only carries hints when there is no pointer to put them beside.
            string panel = pointer ? null : message;
            if (panel == panelText && !panelShowsLock)
                return;

            panelText = panel;
            panelShowsLock = false;
            if (panel == null)
                hud.HideInteraction();
            else
                hud.ShowMessage(panel);
        }

        private string Describe(Door door, string binding, out bool actionable)
        {
            string name = door.HasLock ? $"{door.Lock.DisplayName} lock" : "Door";
            actionable = false;
            if (!focusedInReach)
                return $"{name}\nToo far to reach";
            if (!door.CanUnbarFrom(body.position))
                return "Door\nBarred from the other side";

            actionable = true;
            string title = door.HasLock ? name + "\n" : string.Empty;
            string secure = CanLock(door) ? $"Hold  Lock it with the {door.Lock.DisplayName} key"
                : door.HasLock ? $"Hold  Bar it (no {door.Lock.DisplayName} key)" : "Hold  Bar it";
            if (door.IsOpen)
                return $"{title}{binding}  Close the door\n{secure}";
            if (door.IsBarred)
                return $"Barred door\n{binding}  Lift the bar";
            if (door.State == DoorState.Closed)
                return $"{title}{binding}  Open the door\n{secure}";
            if (UsesKey(door))
                return $"{name}\n{binding}  Unlock with the {door.Lock.DisplayName} key";
            return door.Picking.Reached > 0
                ? $"{name}\n{binding}  Keep picking the lock"
                : $"{name}\n{binding}  Pick the lock";
        }

        private void Feedback(string message, double now)
        {
            feedback = message;
            feedbackUntil = now + FeedbackDuration;
        }

        private static string ReadBindings(InputAction action, string group)
        {
            return action.GetBindingDisplayString(InputBinding.MaskByGroup(group),
                    InputBinding.DisplayStringOptions.DontIncludeInteractions)
                .Replace("Left Button", "LMB")
                .Replace("Right Button", "RMB")
                .Replace(" | ", " / ");
        }
    }
}
