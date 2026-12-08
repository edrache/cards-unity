using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Procedural, purely visual walk for the top-down delver: the shoulders sway from foot to foot,
    /// the torso turns a beat behind the gaze, the head rides on a loose spring and the hands swing.
    /// Gameplay transforms (the body and the aim rig) are never moved; only the sprites under the rig are.
    /// </summary>
    // Runs after DelverAim so the right-hand swing layers over the reach animation.
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverGait : MonoBehaviour
    {
        [SerializeField] private Transform rig;
        [SerializeField] private Transform torso;
        [SerializeField] private Transform head;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;

        [Header("Stride")]
        [Tooltip("Distance covered by one step (world units).")]
        [SerializeField, Min(0.05f)] private float stepLength = 0.36f;
        [Tooltip("Speed at which the sway reaches full strength.")]
        [SerializeField, Min(0.1f)] private float fullSwaySpeed = 3.2f;
        [Tooltip("How quickly the sway fades in and out when starting and stopping (per second).")]
        [SerializeField, Min(0.1f)] private float swayResponse = 7f;

        [Header("Torso")]
        [SerializeField, Range(0f, 20f)] private float shoulderRoll = 3f;
        [SerializeField, Range(0f, 0.1f)] private float sideShift = 0.01f;
        [SerializeField, Range(0f, 0.1f)] private float stepBob = 0.015f;
        [Tooltip("Lean into the direction of travel (world units at full speed).")]
        [SerializeField, Range(0f, 0.1f)] private float lean = 0.015f;
        [Tooltip("Seconds the shoulders need to catch up with a turn of the gaze.")]
        [SerializeField, Range(0.01f, 0.5f)] private float turnLag = 0.09f;
        [SerializeField, Range(0f, 60f)] private float maxTurnLag = 15f;

        [Header("Head")]
        [Tooltip("Wobble frequency of the head on its neck (Hz).")]
        [SerializeField, Range(1f, 15f)] private float headFrequency = 6.5f;
        [Tooltip("1 settles without overshoot; lower values wobble longer.")]
        [SerializeField, Range(0.05f, 1f)] private float headDamping = 0.5f;
        [Tooltip("How far the head is thrown back by acceleration (world units per unit/s²).")]
        [SerializeField, Range(0f, 0.02f)] private float headInertia = 0.003f;
        [SerializeField, Range(0f, 0.1f)] private float maxHeadOffset = 0.03f;
        [Tooltip("Share of the shoulder roll the head turns back against, to keep looking ahead.")]
        [SerializeField, Range(0f, 1f)] private float headCounterRoll = 0.6f;

        [Header("Hands")]
        [SerializeField, Range(0f, 0.15f)] private float handSwing = 0.025f;

        [Header("Idle")]
        [SerializeField, Range(0f, 0.05f)] private float breathing = 0.01f;
        [SerializeField, Range(0.05f, 1f)] private float breathsPerSecond = 0.28f;

        private Rigidbody2D body;
        private Vector3 torsoRest;
        private Vector3 torsoScale;
        private Vector3 headRest;
        private Vector3 headScale;
        private Vector3 leftHandRest;
        private Vector2 headOffset;
        private Vector2 headVelocity;
        private Vector2 lastVelocity;
        private float torsoAngle;
        private float phase;
        private float sway;
        private bool started;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            torsoRest = torso.localPosition;
            torsoScale = torso.localScale;
            headRest = head.localPosition;
            headScale = head.localScale;
            if (leftHand != null)
                leftHandRest = leftHand.localPosition;
        }

        private void OnDisable()
        {
            torso.localPosition = torsoRest;
            torso.localRotation = Quaternion.identity;
            torso.localScale = torsoScale;
            head.localPosition = headRest;
            head.localRotation = Quaternion.identity;
            head.localScale = headScale;
            if (leftHand != null)
                leftHand.localPosition = leftHandRest;
            started = false;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            Vector2 velocity = body.linearVelocity;
            float rigAngle = rig.eulerAngles.z;
            if (!started)
            {
                torsoAngle = rigAngle;
                lastVelocity = velocity;
                started = true;
            }

            float speed = velocity.magnitude;
            float target = Mathf.Clamp01(speed / fullSwaySpeed);
            sway = Mathf.Lerp(sway, target, 1f - Mathf.Exp(-swayResponse * dt));
            // One full cycle is two steps.
            phase = Mathf.Repeat(phase + (speed / stepLength) * Mathf.PI * dt, Mathf.PI * 2f);

            float step = Mathf.Sin(phase);
            float stride = Mathf.Abs(Mathf.Cos(phase));
            Vector2 localVelocity = rig.InverseTransformDirection(velocity);
            Vector2 leanOffset = Vector2.ClampMagnitude(localVelocity / fullSwaySpeed, 1f) * lean;

            // Shoulders follow the gaze a beat late.
            torsoAngle = Mathf.LerpAngle(torsoAngle, rigAngle, 1f - Mathf.Exp(-dt / turnLag));
            float lag = Mathf.Clamp(Mathf.DeltaAngle(rigAngle, torsoAngle), -maxTurnLag, maxTurnLag);
            torsoAngle = rigAngle + lag;

            float roll = step * shoulderRoll * sway;
            Vector2 torsoOffset = new Vector2(step * sideShift * sway, 0f) + leanOffset;
            float breath = Mathf.Sin(Time.time * Mathf.PI * 2f * breathsPerSecond) * breathing * (1f - sway);
            float bob = 1f + stride * stepBob * sway + breath;

            torso.localPosition = torsoRest + (Vector3)torsoOffset;
            torso.localRotation = Quaternion.Euler(0f, 0f, lag + roll);
            torso.localScale = new Vector3(torsoScale.x * (1f + breath * 0.5f), torsoScale.y * bob, torsoScale.z);

            // The head hangs on a spring: it trails the shoulders and is thrown back when the body speeds up.
            Vector2 acceleration = (velocity - lastVelocity) / dt;
            lastVelocity = velocity;
            Vector2 localAcceleration = rig.InverseTransformDirection(acceleration);
            Vector2 headTarget = Vector2.ClampMagnitude(torsoOffset * 0.8f - localAcceleration * headInertia, maxHeadOffset);
            StepSpring(ref headOffset, ref headVelocity, headTarget, dt);
            headOffset = Vector2.ClampMagnitude(headOffset, maxHeadOffset);

            head.localPosition = headRest + (Vector3)headOffset;
            head.localRotation = Quaternion.Euler(0f, 0f, roll * (1f - headCounterRoll) + headVelocity.x * 40f);
            head.localScale = headScale * (1f + stride * stepBob * 0.5f * sway + breath * 0.5f);

            // Hands swing opposite to each other and ride along with the shoulders.
            float swing = step * handSwing * sway;
            Quaternion shoulders = Quaternion.Euler(0f, 0f, roll);
            if (leftHand != null)
                leftHand.localPosition = SwingHand(leftHandRest, -swing, shoulders, torsoOffset);
            if (rightHand != null)
                rightHand.localPosition = SwingHand(rightHand.localPosition, swing, shoulders, torsoOffset);
        }

        private static Vector3 SwingHand(Vector3 position, float swing, Quaternion shoulders, Vector2 torsoOffset)
        {
            return shoulders * position + new Vector3(torsoOffset.x, torsoOffset.y + swing, 0f);
        }

        /// <summary>Semi-implicit damped spring, stable for the frame times a game sees.</summary>
        private void StepSpring(ref Vector2 value, ref Vector2 velocity, Vector2 target, float dt)
        {
            const float maxStep = 1f / 120f;
            float omega = headFrequency * Mathf.PI * 2f;
            int steps = Mathf.CeilToInt(dt / maxStep);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity += (-2f * headDamping * omega * velocity - omega * omega * (value - target)) * h;
                value += velocity * h;
            }
        }
    }
}
