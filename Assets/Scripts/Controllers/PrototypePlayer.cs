using UnityEngine;
using UnityEngine.InputSystem;

namespace OsrDungeon
{
    [RequireComponent(typeof(Rigidbody2D), typeof(DelverHands), typeof(DelverAim))]
    [RequireComponent(typeof(DoorOperator))]
    public sealed class PrototypePlayer : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private PointerReticle reticle;
        [SerializeField] private DelverProfile profile;
        [Tooltip("Rubble slopes out of trapdoor pits.")]
        [SerializeField] private RubbleClimb[] climbs = new RubbleClimb[0];
        [Tooltip("Tripwires the delver can step over with Interact.")]
        [SerializeField] private Tripwire[] tripwires = new Tripwire[0];

        private Rigidbody2D body;
        private DelverHands hands;
        private DelverAim aim;
        private DoorOperator doors;
        private DelverFall fall;
        private DelverHold hold;
        private InputAction move;
        private InputAction interact;
        private Vector2 movement;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            hands = GetComponent<DelverHands>();
            aim = GetComponent<DelverAim>();
            doors = GetComponent<DoorOperator>();
            TryGetComponent(out fall);
            TryGetComponent(out hold);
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
            // Awake stopped early for a missing profile: nothing was set up to undo.
            if (profile == null)
                return;

            move.Disable();
            interact.Disable();
            movement = Vector2.zero;
        }

        private void OnDestroy()
        {
            // Null when Awake stopped early for a missing profile.
            move?.Dispose();
            interact?.Dispose();
        }

        private void Update()
        {
            if (IsHeld)
            {
                movement = Vector2.zero;
                hands.PreviewPole(false);
                reticle.SetHidden(true);
                return;
            }

            movement = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);

            bool pressed = interact.WasPressedThisFrame();
            bool pointerInput = interact.activeControl?.device is Mouse;
            // The reticle is the cursor in the world. While the system cursor is free (after Escape) mouse
            // clicks belong to the interface, and the click that captures the mouse again does nothing else.
            bool pointerFree = aim.HasPointer && !aim.Captured;
            reticle.SetHidden(pointerFree);
            bool ignoreMouse = pointerInput && (pointerFree || aim.CapturedThisFrame);
            if (ignoreMouse)
                pressed = false;
            bool held = interact.IsPressed() && !ignoreMouse;

            // At the bottom of a pit the only thing to do with the hands is climb.
            bool climbing = false;
            foreach (RubbleClimb climb in climbs)
                climbing |= climb != null && climb.isActiveAndEnabled && climb.Handle(pressed, body.position, fall);

            if (climbing)
            {
                hands.PreviewPole(false);
                return;
            }

            // Stepping over a lit wire takes precedence over doors and the pole. A mouse click must be aimed
            // at the wire, so clicks meant for a door or the pole nearby are not taken.
            if (pressed && TryStepOverWire(pointerInput))
            {
                movement = Vector2.zero;
                hands.PreviewPole(false);
                return;
            }

            bool requireAim = aim.HasPointer && !(interact.activeControl?.device is Gamepad);
            bool aimedAtDoor = doors.UpdateFocus(requireAim);
            hands.PreviewPole(!pointerFree && !aimedAtDoor);
            if (doors.Handle(pressed, held, requireAim) || !pressed)
                return;

            if (!hands.TryPickUpPole(pointerInput) && pointerInput)
                hands.UsePoleAtPointer();
        }

        private bool IsHeld => (fall != null && fall.IsBusy) || (hold != null && hold.IsBusy);

        private bool TryStepOverWire(bool pointerInput)
        {
            if (hold == null || IsHeld)
                return false;

            foreach (Tripwire tripwire in tripwires)
            {
                if (tripwire != null && tripwire.isActiveAndEnabled && (!pointerInput || tripwire.IsStruckAt(aim.PointerWorld)) && tripwire.TryStepOver(body, hold))
                    return true;
            }

            return false;
        }

        private void FixedUpdate()
        {
            // Busy states may begin between Update and FixedUpdate; never let last frame's input move a held delver.
            body.linearVelocity = IsHeld ? Vector2.zero : movement * profile.MoveSpeed;
        }
    }
}
