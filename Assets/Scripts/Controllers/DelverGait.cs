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
        private Delver3D traveller;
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
        private DelverHold hold;
        private DelverHands hands;
        private Vector2 travel = Vector2.up;
        private DelverLimbs left, right;
        private SpriteRenderer contact, cast, torsoRenderer;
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

            TryGetComponent(out traveller);
            TryGetComponent(out hold);
            TryGetComponent(out hands);
            if (profile.Limbs?.sleeve != null)
            {
                torsoRenderer = torso.GetComponent<SpriteRenderer>();
                Material material = torsoRenderer.sharedMaterial;
                contact = DelverLimbs.Make(rig, material, "Contact shade", profile.Limbs.shadow, 0);
                contact.color = new Color(.07f, .022f, .095f, .89f);
                cast = DelverLimbs.Make(rig, material, "Hood shade", head.GetComponent<SpriteRenderer>().sprite, 1);
                cast.color = new Color(.065f, .018f, .095f, .52f);
                left = new DelverLimbs(rig, leftHand, -1, material, profile.Limbs);
                right = new DelverLimbs(rig, rightHand, 1, material, profile.Limbs);
            }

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
            if ((!traveller || !traveller.isActiveAndEnabled)
                && Mathf.FloorToInt(phase / Mathf.PI) != stepBefore && speed > MinFootstepSpeed)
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
            float swing = Mathf.Sin(phase - .35f) * profile.HandSwing * sway;
            Quaternion shoulders = Quaternion.Euler(0f, 0f, roll);
            if (leftHand != null)
                leftHand.localPosition = SwingHand(leftHandRest, -swing, shoulders, torsoOffset);
            if (rightHand != null)
                rightHand.localPosition = SwingHand(rightHand.localPosition, swing, shoulders, torsoOffset);

            if (left != null)
            {
                KnockdownPose fall = hold != null ? hold.Pose : default;
                float down = fall.Prone;
                float stumble = hold != null ? hold.StumbleAmount : 0f;
                torso.localPosition += Vector3.up * (.045f * stumble - .028f * down);
                torso.localRotation *= Quaternion.Euler(0, 0, -13 * down + 6 * fall.Impact);
                torso.localScale = Vector3.Scale(torso.localScale,
                    new Vector3(1 + .11f * fall.Impact, 1 + .48f * down, 1));
                head.localPosition += Vector3.up * (.16f * down + .055f * stumble);
                head.localScale *= 1f - .12f * down + .08f * fall.Impact;
                head.localRotation *= Quaternion.Euler(0, 0, 26 * down + 12 * stumble);
                leftHand.localPosition += new Vector3(-.045f, .074f) * (fall.Brace + stumble)
                    + new Vector3(-.052f * down, breath - .146f * down, 0);
                if (hands != null && hands.HoldsLantern)
                {
                    // Keep the flame within the body collider, even at full extension by a wall.
                    Vector2 grip = rig.InverseTransformPoint(hands.LanternPosition);
                    leftHand.localPosition += (Vector3)(Vector2.ClampMagnitude(grip, .20f) - grip);
                }
                rightHand.localPosition += new Vector3(.052f, .134f) * (fall.Brace + stumble) + Vector3.right * (.041f * down);
                contact.size = new Vector2(1.17f + .15f * fall.Impact, .98f + down * .54f);
                Vector2 away = hands == null ? Vector2.down :
                    -(Vector2)rig.InverseTransformPoint(hands.LanternPosition).normalized;
                contact.transform.localPosition = (Vector3)(away * .127f) + Vector3.down * (.044f + .07f * down);
                cast.transform.localPosition = head.localPosition + (Vector3)(away * Mathf.Lerp(.22f, .057f, down));
                cast.transform.localRotation = head.localRotation;
                cast.size = Vector2.one * (.48f - .145f * down);
                if (speed > .01f)
                    travel = localVelocity.normalized;
                if (hands != null && hands.HoldsPole)
                    hands.AlignPole(down);
                left.Pose(torso, leftHand, travel, phase, sway, fall, torsoRenderer.color);
                right.Pose(torso, rightHand, travel, phase, sway, fall, torsoRenderer.color);
            }
        }

        private static Vector3 SwingHand(Vector3 position, float swing, Quaternion shoulders, Vector2 torsoOffset)
        {
            return shoulders * position + new Vector3(torsoOffset.x, torsoOffset.y + swing, 0f);
        }

        internal void PlayFootstep(float volume = 1)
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
            source.volume = volume * profile.FootstepVolume * (1f - Random.Range(0f, profile.FootstepVolumeVariation));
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
