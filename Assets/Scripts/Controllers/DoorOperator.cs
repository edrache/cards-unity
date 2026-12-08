using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Lets the delver open any door in reach: a closed door takes a short timed action, a locked door
    /// uses a pocket key (consumed when the door opens) or is picked through its <see cref="LockAttempt"/>.
    /// World time keeps running throughout; leaving the door pauses picking without losing progress.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(DelverAim), typeof(KeyRing))]
    public sealed class DoorOperator : MonoBehaviour
    {
        private const string PromptPrefix = "Click or press E / Y: ";
        private const double FeedbackDuration = 0.8;

        private enum Action
        {
            None,
            Timed,
            Picking
        }

        [SerializeField] private PrototypeHud hud;
        [SerializeField, Min(0.5f)] private float searchRadius = 2f;

        private readonly Collider2D[] nearby = new Collider2D[16];
        private Rigidbody2D body;
        private DelverAim aim;
        private KeyRing keys;

        private Door focused;
        private bool aimedAtFocused;
        private Door shown;
        private Door active;
        private Action action;
        private bool timedUsesKey;
        private double timedEndsAt;
        private string feedback;
        private double feedbackUntil;
        private string lastPrompt;
        private bool panelVisible;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            aim = GetComponent<DelverAim>();
            keys = GetComponent<KeyRing>();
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

        /// <summary>Chooses the door to work on. Returns true when the pointer aims at a usable door.</summary>
        public bool UpdateFocus(bool requireAim)
        {
            if (action != Action.None && active != null && !active.IsOpen && active.IsInRange(body.position))
            {
                focused = active;
                aimedAtFocused = requireAim && active.Target.OverlapPoint(aim.PointerWorld);
            }
            else
            {
                focused = FindDoor(requireAim, out aimedAtFocused);
            }

            return requireAim && aimedAtFocused;
        }

        /// <summary>Runs prompts and door actions. Returns true when the press was used on a door.</summary>
        public bool Handle(bool pressed, bool requireAim)
        {
            double now = Time.timeAsDouble;
            if (focused != shown)
            {
                if (action != Action.None && focused != active)
                    Interrupt();

                shown = focused;
                lastPrompt = null;
                if (focused != null)
                    hud.SetAnchor(focused.transform);
            }

            bool hit = pressed && focused != null
                && (!requireAim || aimedAtFocused || action != Action.None && hud.IsOverTimingDial(aim.PointerScreen));

            switch (action)
            {
                case Action.Timed:
                    if (now >= timedEndsAt)
                        CompleteTimed(now);
                    return hit;

                case Action.Picking:
                    UpdatePicking(hit, now);
                    return hit;
            }

            if (focused == null)
            {
                if (panelVisible && now >= feedbackUntil)
                    Hide();
                return false;
            }

            if (hit)
            {
                Begin(focused, now);
                return true;
            }

            if (now >= feedbackUntil)
                ShowPrompt();

            return false;
        }

        private Door FindDoor(bool requireAim, out bool aimed)
        {
            aimed = false;
            Vector2 position = body.position;
            int count = Physics2D.OverlapCircle(position, searchRadius, new ContactFilter2D { useTriggers = false }, nearby);
            Door best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Door door = nearby[i].GetComponentInParent<Door>();
                if (door == null || door.IsOpen || door.Target != nearby[i] || !door.IsInRange(position))
                    continue;

                if (requireAim)
                {
                    if (door.Target.OverlapPoint(aim.PointerWorld)
                        && aim.CanReach(aim.PointerWorld, door.InteractionRange, door.Target))
                    {
                        aimed = true;
                        return door;
                    }

                    continue;
                }

                Vector2 nearest = door.Target.ClosestPoint(position);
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
            return door.State == DoorState.Locked && keys.Count > 0 && door.Picking.Reached == 0;
        }

        private void Begin(Door door, double now)
        {
            active = door;
            aim.Reach(0.13f);
            if (door.State == DoorState.Closed || UsesKey(door))
            {
                action = Action.Timed;
                timedUsesKey = door.State == DoorState.Locked;
                timedEndsAt = now + door.OpenDuration;
                Show(timedUsesKey ? "Turning the key..." : "Opening...");
                return;
            }

            action = Action.Picking;
            door.Picking.Start(now);
            UpdatePicking(false, now);
        }

        private void CompleteTimed(double now)
        {
            action = Action.None;
            if (timedUsesKey && !keys.TryUse())
            {
                Feedback("No key left.", now);
                return;
            }

            active.Open();
            Feedback("Door open", now);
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
            if (action != Action.Picking)
                return;

            string message = now < feedbackUntil ? feedback : $"{active.Lock.DisplayName} lock: press in the gold sector";
            hud.ShowLock(message, picking.WindowStart, picking.WindowEnd, picking.Progress(now),
                picking.Reached, picking.TumblerCount);
            panelVisible = true;
        }

        private void Report(LockStep step, double now)
        {
            bool single = active.Picking.TumblerCount == 1;
            switch (step)
            {
                case LockStep.Opened:
                    action = Action.None;
                    active.Open();
                    Feedback("Door open", now);
                    break;
                case LockStep.Early:
                    SetFeedback(single ? "Too early." : "Too early - a tumbler slipped.", now);
                    break;
                case LockStep.Late:
                    SetFeedback(single ? "Too late." : "Too late - a tumbler slipped.", now);
                    break;
            }
        }

        private void Interrupt()
        {
            if (action == Action.None)
                return;

            if (action == Action.Picking)
                active.Picking.Cancel();

            action = Action.None;
            if (hud != null)
                Feedback(active.State == DoorState.Locked && active.Picking.Reached > 0
                    ? "Attempt paused. Come back to continue."
                    : "Interrupted.", Time.timeAsDouble);
        }

        private void ShowPrompt()
        {
            string prompt = focused.State == DoorState.Closed ? "open the door"
                : UsesKey(focused) ? $"use a key ({keys.Count} left)"
                : focused.Picking.Reached > 0 ? $"keep picking the {focused.Lock.DisplayName} lock"
                : $"pick the {focused.Lock.DisplayName} lock";
            if (prompt == lastPrompt && panelVisible)
                return;

            lastPrompt = prompt;
            Show(PromptPrefix + prompt);
        }

        private void SetFeedback(string message, double now)
        {
            feedback = message;
            feedbackUntil = now + FeedbackDuration;
        }

        private void Feedback(string message, double now)
        {
            SetFeedback(message, now);
            lastPrompt = null;
            Show(message);
        }

        private void Show(string message)
        {
            hud.ShowMessage(message);
            panelVisible = true;
        }

        private void Hide()
        {
            hud.HideInteraction();
            panelVisible = false;
            lastPrompt = null;
        }
    }
}
