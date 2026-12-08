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
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.2f;

        private Rigidbody2D body;
        private DelverHands hands;
        private DelverAim aim;
        private DoorOperator doors;
        private InputAction move;
        private InputAction interact;
        private Vector2 movement;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            hands = GetComponent<DelverHands>();
            aim = GetComponent<DelverAim>();
            doors = GetComponent<DoorOperator>();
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
            Cursor.visible = true;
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
            // The reticle is the cursor in the world; the system cursor only shows over the interface.
            bool overInterface = aim.HasPointer && aim.IsPointerOverInterface();
            Cursor.visible = overInterface;
            reticle.SetHidden(overInterface);
            if (overInterface && pointerInput)
                pressed = false;
            bool held = interact.IsPressed() && !(overInterface && pointerInput);

            bool requireAim = aim.HasPointer && !(interact.activeControl?.device is Gamepad);
            bool aimedAtDoor = doors.UpdateFocus(requireAim);
            hands.PreviewPole(!overInterface && !aimedAtDoor);
            if (doors.Handle(pressed, held, requireAim) || !pressed)
                return;

            if (!hands.TryPickUpPole(pointerInput) && pointerInput)
                hands.UsePoleAtPointer();
        }

        private void FixedUpdate()
        {
            body.linearVelocity = movement * moveSpeed;
        }
    }
}
