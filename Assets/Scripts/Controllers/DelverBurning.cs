using System;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Sets the delver alight when it stands on a burning cell. The fire never takes control away: standing still
    /// it burns for a while, running puts it out sooner. Oil on the feet makes it burn longer and burns off. A
    /// burning delver lights any oil it walks over. <see cref="BurnTicked"/> is where health damage will hook in.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverBurning : MonoBehaviour
    {
        private const string OnFireHint = "You are on fire! Keep moving!";

        [SerializeField] private FireField field;
        [SerializeField] private FireProfile fireProfile;
        [Tooltip("Flame drawn over the delver while it burns; hidden otherwise.")]
        [SerializeField] private SpriteRenderer flame;

        private Rigidbody2D body;
        private TrackMaker maker;
        private DelverHands hands;
        private BurnState state;
        private Vector2 lastPosition;

        /// <summary>Seconds burned this frame; raised every frame while burning.</summary>
        public event Action<float> BurnTicked;

        public bool IsBurning => state != null && state.IsBurning;

        private void Awake()
        {
            if (fireProfile == null)
            {
                Debug.LogError($"{name}: missing {nameof(FireProfile)}", this);
                enabled = false;
                return;
            }

            body = GetComponent<Rigidbody2D>();
            TryGetComponent(out maker);
            TryGetComponent(out hands);
            state = new BurnState(fireProfile.CatchAmount, fireProfile.StandingDrain, fireProfile.MovingDrain);
            if (flame != null)
                flame.enabled = false;
        }

        private void OnEnable()
        {
            if (body != null)
                lastPosition = body.position;
        }

        private void OnDisable()
        {
            if (state != null && state.IsBurning)
                GoOut();
        }

        private void Update()
        {
            if (field == null || !field.isActiveAndEnabled)
                return;

            double now = Time.timeAsDouble;
            Vector2 position = body.position;
            float moved = (position - lastPosition).magnitude;
            lastPosition = position;

            bool wasBurning = state.IsBurning;
            if (field.IsBurningAt(position))
            {
                state.Catch(0f);
                if (!wasBurning)
                    SoundEffects.PlayRandom(this, fireProfile.DelverOnFireSounds, fireProfile.MixerGroup);
            }

            if (!state.IsBurning)
                return;

            // Oil on the feet burns off while the delver burns, also oil soaked up after catching fire (the
            // tracks re-soak the feet every frame inside a pool), and it keeps the fire going longer.
            float oil = maker != null ? maker.FootOil(now) : 0f;
            if (oil > 0f)
            {
                state.Catch(oil * fireProfile.ExtraPerFootOil);
                maker.ClearFeet();
            }

            // A teleport (fall, climb out) is not running: it must not put the fire out.
            state.Tick(Time.deltaTime, moved < 1f ? moved : 0f);
            field.TryIgnite(position);
            BurnTicked?.Invoke(Time.deltaTime);
            if (!state.IsBurning)
            {
                GoOut();
                return;
            }

            if (hands != null)
                hands.SetUrgentHint(OnFireHint);
            AnimateFlame((float)now);
        }

        private void AnimateFlame(float now)
        {
            if (flame == null)
                return;

            Sprite[] frames = fireProfile.FlameFrames;
            flame.enabled = frames != null && frames.Length > 0;
            if (flame.enabled)
                flame.sprite = frames[(int)(now * fireProfile.FlameFps) % frames.Length];
        }

        private void GoOut()
        {
            state.Extinguish();
            if (flame != null)
                flame.enabled = false;
            if (hands != null)
                hands.SetUrgentHint(string.Empty);
        }
    }
}
