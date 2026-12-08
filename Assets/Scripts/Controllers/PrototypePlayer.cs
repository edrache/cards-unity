using UnityEngine;
using UnityEngine.InputSystem;

namespace OsrDungeon
{
    [RequireComponent(typeof(Rigidbody2D), typeof(DelverHands), typeof(DelverAim))]
    public sealed class PrototypePlayer : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private TimedDoor door;
        [SerializeField] private PrototypeHud hud;
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.2f;

        private Rigidbody2D body;
        private DelverHands hands;
        private DelverAim aim;
        private InputAction move;
        private InputAction interact;
        private Vector2 movement;
        private bool wasInRange;
        private bool attemptActive;
        private double attemptStartedAt;
        private double gateFeedbackUntil;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hands = GetComponent<DelverHands>();
            aim = GetComponent<DelverAim>();
            move = actions.FindAction("Player/Move", throwIfNotFound: true).Clone();
            interact = actions.FindAction("Player/Interact", throwIfNotFound: true).Clone();
        }

        private void OnEnable()
        {
            move.Enable();
            interact.Enable();
        }

        private void OnDisable()
        {
            move.Disable();
            interact.Disable();
            movement = Vector2.zero;
            attemptActive = false;
            wasInRange = false;
        }

        private void OnDestroy()
        {
            move.Dispose();
            interact.Dispose();
        }

        private void Update()
        {
            movement = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);

            bool pressed = interact.WasPressedThisFrame();
            bool pointerInput = interact.activeControl?.device is Mouse;
            bool overInterface = aim.HasPointer && (hands.HoldsPole || pressed && pointerInput)
                && aim.IsPointerOverInterface();
            if (overInterface && pointerInput)
                pressed = false;

            bool requireAim = aim.HasPointer && !(interact.activeControl?.device is Gamepad);
            // The door is optional: generated dungeons have no timed gate yet.
            bool inGateRange = door != null && door.IsInRange(body.position);
            bool aimedAtGate = aim.HasPointer && inGateRange && !door.IsOpen && CanUseGate(true);
            hands.PreviewPole(!overInterface && !aimedAtGate);
            if (UpdateDoor(pressed, requireAim, inGateRange, aimedAtGate) || !pressed)
                return;

            if (!hands.TryPickUpPole(pointerInput) && pointerInput)
                hands.UsePoleAtPointer();
        }

        private bool UpdateDoor(bool pressed, bool requireAim, bool inRange, bool aimedAtGate)
        {
            if (inRange != wasInRange)
            {
                if (inRange && !door.IsOpen)
                    hud.ShowMessage("Aim at the gate and click or press E / Y");
                else
                    hud.HideInteraction();

                wasInRange = inRange;
            }

            if (!inRange)
            {
                attemptActive = false;
                return false;
            }

            if (door.IsOpen)
            {
                if (gateFeedbackUntil > 0 && Time.timeAsDouble >= gateFeedbackUntil)
                {
                    gateFeedbackUntil = 0;
                    hud.HideInteraction();
                }

                return false;
            }

            bool gatePressed = pressed && (requireAim ? aimedAtGate : CanUseGate(false));
            if (!attemptActive)
            {
                if (gatePressed)
                {
                    attemptStartedAt = Time.timeAsDouble;
                    attemptActive = true;
                    aim.Reach(0.13f);
                    hud.ShowTiming(0);
                }

                return gatePressed;
            }

            double elapsed = Time.timeAsDouble - attemptStartedAt;
            if (gatePressed || elapsed >= door.CueDuration)
            {
                attemptActive = false;
                TimedDoor.TimingResult result = door.Confirm(elapsed);
                if (result == TimedDoor.TimingResult.Success)
                {
                    gateFeedbackUntil = Time.timeAsDouble + 0.8;
                    aim.Reach(0.13f);
                }

                hud.ShowMessage(result switch
                {
                    TimedDoor.TimingResult.Early => "Too early. Click the gate to retry.",
                    TimedDoor.TimingResult.Late => "Too late. Click the gate to retry.",
                    _ => "Gate open"
                });
            }
            else
            {
                hud.ShowTiming(elapsed);
            }

            return gatePressed;
        }

        private bool CanUseGate(bool requireAim)
        {
            Vector2 nearest = door.Target.ClosestPoint(body.position);
            if (!requireAim || attemptActive && hud.IsOverTimingDial(aim.PointerScreen))
                return aim.CanReach(nearest, door.InteractionRange, door.Target);

            return door.Target.OverlapPoint(aim.PointerWorld)
                && aim.CanReach(aim.PointerWorld, door.InteractionRange, door.Target);
        }

        private void FixedUpdate()
        {
            body.linearVelocity = movement * moveSpeed;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && attemptActive)
            {
                attemptActive = false;
                hud.ShowMessage("Attempt canceled. Aim at the gate to retry.");
            }
        }
    }
}
