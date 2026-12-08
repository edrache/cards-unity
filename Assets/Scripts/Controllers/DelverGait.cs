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

        [SerializeField] private DelverProfile profile;

        // Below this speed the gait is shuffling in place: no footfalls.
        private const float MinFootstepSpeed = 0.3f;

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
        // Steps overlap at a run; each plays on its own source so a new pitch never bends the previous tail.
        private const int FootstepVoices = 4;
        private readonly AudioSource[] footstepSources = new AudioSource[FootstepVoices];
        private int nextFootstep;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            torsoRest = torso.localPosition;
            torsoScale = torso.localScale;
            headRest = head.localPosition;
            headScale = head.localScale;
            if (leftHand != null)
                leftHandRest = leftHand.localPosition;

            // Steps change the pitch of their sources, so they get their own: other sounds of the delver keep
            // their natural pitch.
            var footsteps = new GameObject("Footsteps");
            footsteps.transform.SetParent(transform, false);
            for (int i = 0; i < FootstepVoices; i++)
            {
                footstepSources[i] = footsteps.AddComponent<AudioSource>();
                footstepSources[i].playOnAwake = false;
                footstepSources[i].spatialBlend = 0f;
                footstepSources[i].outputAudioMixerGroup = profile.FootstepMixerGroup;
            }
        }

        private void OnDisable()
        {
            // Awake stopped early for a missing profile: nothing was set up to undo.
            if (profile == null)
                return;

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
            float target = Mathf.Clamp01(speed / profile.FullSwaySpeed);
            sway = Mathf.Lerp(sway, target, 1f - Mathf.Exp(-profile.SwayResponse * dt));
            // One full cycle is two steps.
            int stepBefore = Mathf.FloorToInt(phase / Mathf.PI);
            phase = Mathf.Repeat(phase + (speed / profile.StepLength) * Mathf.PI * dt, Mathf.PI * 2f);
            if (Mathf.FloorToInt(phase / Mathf.PI) != stepBefore && speed > MinFootstepSpeed)
                PlayFootstep();

            float step = Mathf.Sin(phase);
            float stride = Mathf.Abs(Mathf.Cos(phase));
            Vector2 localVelocity = rig.InverseTransformDirection(velocity);
            Vector2 leanOffset = Vector2.ClampMagnitude(localVelocity / profile.FullSwaySpeed, 1f) * profile.Lean;

            // Shoulders follow the gaze a beat late.
            torsoAngle = Mathf.LerpAngle(torsoAngle, rigAngle, 1f - Mathf.Exp(-dt / profile.TurnLag));
            float lag = Mathf.Clamp(Mathf.DeltaAngle(rigAngle, torsoAngle), -profile.MaxTurnLag, profile.MaxTurnLag);
            torsoAngle = rigAngle + lag;

            float roll = step * profile.ShoulderRoll * sway;
            Vector2 torsoOffset = new Vector2(step * profile.SideShift * sway, 0f) + leanOffset;
            float breath = Mathf.Sin(Time.time * Mathf.PI * 2f * profile.BreathsPerSecond) * profile.Breathing * (1f - sway);
            float bob = 1f + stride * profile.StepBob * sway + breath;

            torso.localPosition = torsoRest + (Vector3)torsoOffset;
            torso.localRotation = Quaternion.Euler(0f, 0f, lag + roll);
            torso.localScale = new Vector3(torsoScale.x * (1f + breath * 0.5f), torsoScale.y * bob, torsoScale.z);

            // The head hangs on a spring: it trails the shoulders and is thrown back when the body speeds up.
            Vector2 acceleration = (velocity - lastVelocity) / dt;
            lastVelocity = velocity;
            Vector2 localAcceleration = rig.InverseTransformDirection(acceleration);
            Vector2 headTarget = Vector2.ClampMagnitude(torsoOffset * 0.8f - localAcceleration * profile.HeadInertia, profile.MaxHeadOffset);
            StepSpring(ref headOffset, ref headVelocity, headTarget, dt);
            headOffset = Vector2.ClampMagnitude(headOffset, profile.MaxHeadOffset);

            head.localPosition = headRest + (Vector3)headOffset;
            head.localRotation = Quaternion.Euler(0f, 0f, roll * (1f - profile.HeadCounterRoll) + headVelocity.x * 40f);
            head.localScale = headScale * (1f + stride * profile.StepBob * 0.5f * sway + breath * 0.5f);

            // Hands swing opposite to each other and ride along with the shoulders.
            float swing = step * profile.HandSwing * sway;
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
        private void PlayFootstep()
        {
            AudioClip[] clips = profile.Footsteps;
            if (clips == null || clips.Length == 0)
                return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null)
                return;

            AudioSource source = footstepSources[nextFootstep];
            nextFootstep = (nextFootstep + 1) % FootstepVoices;
            float pitchVariation = profile.FootstepPitchVariation;
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.volume = profile.FootstepVolume * (1f - Random.Range(0f, profile.FootstepVolumeVariation));
            source.outputAudioMixerGroup = profile.FootstepMixerGroup;
            source.clip = clip;
            source.Play();
        }

        private void StepSpring(ref Vector2 value, ref Vector2 velocity, Vector2 target, float dt)
        {
            const float maxStep = 1f / 120f;
            float omega = profile.HeadFrequency * Mathf.PI * 2f;
            int steps = Mathf.CeilToInt(dt / maxStep);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity += (-2f * profile.HeadDamping * omega * velocity - omega * omega * (value - target)) * h;
                value += velocity * h;
            }
        }
    }
}
