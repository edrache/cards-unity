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
        [Tooltip("Levers the delver can pull with Interact.")]
        [SerializeField] private Lever[] levers = new Lever[0];

        private Rigidbody2D body;
        private Delver3D traveller;
        private DelverHands hands;
        private DelverAim aim;
        private DoorOperator doors;
        private DelverFall fall;
        private DelverHold hold;
        private DelverTeleport teleport;
        private string pullPrompt;
        private InputAction move;
        private InputAction interact;
        private bool mouseInteraction;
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
            TryGetComponent(out traveller);
            TryGetComponent(out fall);
            TryGetComponent(out hold);
            TryGetComponent(out teleport);
            move = actions.FindAction("Player/Move", throwIfNotFound: true).Clone();
            interact = actions.FindAction("Player/Interact", throwIfNotFound: true).Clone();
            // A complete tap can land in one frame. Remember its device before
            // the release clears activeControl, even on the first click.
            interact.performed += context => mouseInteraction = context.control.device is Mouse;
            pullPrompt = $"{interact.GetBindingDisplayString()}  Pull the lever";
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

            aim.EndPolePress();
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
                aim.EndPolePress();
                hands.PreviewPole(false);
                reticle.SetHidden(true);
                return;
            }

            movement = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);

            bool pressed = interact.WasPressedThisFrame();
            bool pointerInput = mouseInteraction && (pressed || interact.IsPressed());
            bool ignoreMouse = pointerInput && !aim.PointerInWorld;
            reticle.SetHidden(false);
            if (ignoreMouse)
                pressed = false;
            bool held = interact.IsPressed() && !ignoreMouse;

            // At the bottom of a pit the only thing to do with the hands is climb.
            bool climbing = false;
            foreach (RubbleClimb climb in climbs)
                climbing |= climb != null && climb.isActiveAndEnabled && climb.Handle(pressed, body.position, fall);

            if (climbing)
            {
                aim.EndPolePress();
                hands.PreviewPole(false);
                return;
            }

            // Stepping over a lit wire takes precedence over doors and the pole. A mouse click must be aimed
            // at the wire, so clicks meant for a door or the pole nearby are not taken.
            if (pressed && TryStepOverWire(pointerInput))
            {
                movement = Vector2.zero;
                aim.EndPolePress();
                hands.PreviewPole(false);
                return;
            }

            // A lever in reach takes the press before doors and the pole.
            Lever lever = LeverInReach(pointerInput && pressed);
            if (lever != null)
            {
                reticle.Offer(pullPrompt, true, PointerReticle.PriorityAction);
                if (pressed && lever.Pull(gameObject, hold))
                {
                    movement = Vector2.zero;
                    aim.EndPolePress();
                    hands.PreviewPole(false);
                    return;
                }
            }

            bool requireAim = aim.HasPointer && !(interact.activeControl?.device is Gamepad);
            bool aimedAtDoor = doors.UpdateFocus(requireAim);
            hands.PreviewPole(aim.PointerInWorld && !aimedAtDoor);
            if (doors.Handle(pressed, held, requireAim) || !pressed)
                return;

            if (pointerInput && hands.HoldsPole)
                hands.UsePoleAtPointer(press: true);
            else
                hands.TryPickUpPole(pointerInput);
        }

        private bool IsHeld => (fall != null && fall.IsBusy) || (hold != null && hold.IsBusy) || (teleport != null && teleport.IsBusy);

        /// <summary>The nearest lever in reach that is not being pulled; a mouse press must be aimed at it.</summary>
        private Lever LeverInReach(bool requirePointer)
        {
            Lever nearest = null;
            float best = float.PositiveInfinity;
            foreach (Lever lever in levers)
            {
                if (lever == null || !lever.isActiveAndEnabled || lever.IsPulling || !lever.IsInReach(body.position))
                    continue;
                if (requirePointer && !lever.IsUnderPointer(aim.PointerWorld)
                    && !lever.IsUnderPointer(aim.PointerOnControl(.32f))
                    && !lever.PointsAtHandle(aim.PointerOnControl(.54f)))
                    continue;

                float distance = ((Vector2)lever.transform.position - body.position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = lever;
                }
            }

            return nearest;
        }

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
            float pace = traveller && traveller.isActiveAndEnabled ? traveller.Motion.pace : 1f;
            body.linearVelocity = IsHeld ? Vector2.zero : movement * (profile.MoveSpeed * pace);
        }
    }
}
