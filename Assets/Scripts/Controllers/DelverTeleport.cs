using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OsrDungeon
{
    /// <summary>
    /// Moves the delver somewhere else in a blink: the body shrinks into a tall thin streak with a burst of sparks
    /// and a flash, jumps, and grows back the same way at the destination. Input is held while it runs; world
    /// time keeps running. Whatever the hands hold comes along because it is parented to them.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class DelverTeleport : MonoBehaviour
    {
        [SerializeField] private DelverProfile profile;
        [Tooltip("Scaled into the streak. Use the delver's root so the streak stays upright whatever the facing.")]
        [SerializeField] private Transform visual;
        [Tooltip("Tools are recalled through these when a teleporter asks for it. Optional.")]
        [SerializeField] private DelverHands hands;
        [Tooltip("Snapped to the destination instead of panning. Optional.")]
        [SerializeField] private CameraFollow cameraFollow;

        private sealed class Spark
        {
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public double BornAt;
        }

        private readonly List<Spark> sparks = new List<Spark>();
        private Rigidbody2D body;
        private DelverFall fall;
        private DelverHold hold;
        private Transform effects;
        private Light2D flash;
        internal Light2D Flash => flash;
        private Vector3 restScale;
        private Transform destination;
        private bool recallTools;
        private bool moved;
        private double startedAt;
        private double flashAt = double.NegativeInfinity;

        public bool IsBusy { get; private set; }

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(DelverProfile)}", this);
                enabled = false;
                return;
            }
            body = GetComponent<Rigidbody2D>();
            TryGetComponent(out fall);
            TryGetComponent(out hold);
            if (visual == null)
                visual = transform;
            restScale = visual.localScale;

            // Effects live outside the delver so the streak scale does not squash them.
            effects = new GameObject($"{name} Teleport Effects").transform;
            flash = FireField.NewFireLight(effects);
            flash.name = "Teleport Flash";
            flash.enabled = false;
        }

        private void OnDestroy()
        {
            if (effects != null)
                Destroy(effects.gameObject);
        }

        private void OnDisable()
        {
            if (profile == null)
                return;

            if (IsBusy)
            {
                // Finish the jump at once rather than leave the delver half-gone.
                // While the scene unloads (leaving Play) the tools and camera may already be gone.
                if (!moved && gameObject.scene.isLoaded)
                    Move();
                body.simulated = true;
                IsBusy = false;
            }
            if (visual != null)
                visual.localScale = restScale;
            // Leaving Play destroys the effects root first.
            if (flash != null)
                flash.enabled = false;
            foreach (Spark spark in sparks)
            {
                if (spark.Renderer != null)
                    spark.Renderer.enabled = false;
            }
        }

        /// <summary>Starts a teleport; refused while busy, falling or held.</summary>
        public bool TeleportTo(Transform target, bool recall)
        {
            if (!isActiveAndEnabled || IsBusy || target == null || (fall != null && fall.IsBusy) || (hold != null && hold.IsBusy))
                return false;

            IsBusy = true;
            moved = false;
            destination = target;
            recallTools = recall;
            startedAt = Time.timeAsDouble;
            body.linearVelocity = Vector2.zero;
            // Out of physics while scaled: no shove from walls, no plate churn; the plate it left gets its exit.
            body.simulated = false;
            Burst(body.position);
            SoundEffects.PlayRandom(this, profile.TeleportSounds, profile.MixerGroup);
            return true;
        }

        private void Update()
        {
            double now = Time.timeAsDouble;
            if (IsBusy)
            {
                body.linearVelocity = Vector2.zero;
                float elapsed = (float)(now - startedAt);
                float vanish = profile.TeleportVanish;
                if (!moved && elapsed >= vanish)
                {
                    Move();
                    Burst(body.position);
                }

                if (elapsed < vanish)
                {
                    Squash(elapsed / vanish);
                }
                else if (elapsed < vanish + profile.TeleportAppear)
                {
                    Squash(1f - (elapsed - vanish) / profile.TeleportAppear);
                }
                else
                {
                    visual.localScale = restScale;
                    body.simulated = true;
                    IsBusy = false;
                }
            }

            AnimateEffects(now);
        }

        private void Move()
        {
            Vector2 to = destination.position;
            body.position = to;
            transform.position = new Vector3(to.x, to.y, transform.position.z);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
            moved = true;
            if (recallTools && hands != null)
            {
                hands.RecallPole();
                hands.RecallLantern();
            }

            if (cameraFollow != null)
                cameraFollow.Snap();
        }

        /// <summary>0 = normal body, 1 = full streak. Eased so the snap reads as quick, not linear.</summary>
        private void Squash(float amount)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount));
            visual.localScale = new Vector3(
                restScale.x * Mathf.Lerp(1f, profile.TeleportStreakWidth, t),
                restScale.y * Mathf.Lerp(1f, profile.TeleportStreakHeight, t),
                restScale.z);
        }

        private void Burst(Vector2 at)
        {
            flash.transform.position = at;
            flashAt = Time.timeAsDouble;
            if (profile.TeleportSpark == null)
                return;

            int count = profile.TeleportSparks;
            for (int i = 0; i < count; i++)
            {
                Spark spark = FreeSpark();
                float angle = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
                spark.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * profile.TeleportSparkSpeed * Random.Range(0.6f, 1.2f);
                spark.BornAt = Time.timeAsDouble;
                spark.Renderer.transform.position = at;
                spark.Renderer.enabled = true;
            }
        }

        private Spark FreeSpark()
        {
            foreach (Spark spark in sparks)
            {
                if (!spark.Renderer.enabled)
                    return spark;
            }

            var renderer = new GameObject("Teleport Spark").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(effects, false);
            renderer.sprite = profile.TeleportSpark;
            if (profile.TeleportFlashMaterial != null)
                renderer.sharedMaterial = profile.TeleportFlashMaterial;
            renderer.sortingOrder = 20;
            var created = new Spark { Renderer = renderer };
            sparks.Add(created);
            return created;
        }

        private void AnimateEffects(double now)
        {
            float life = profile.TeleportSparkLife;
            float dt = Time.deltaTime;
            foreach (Spark spark in sparks)
            {
                if (!spark.Renderer.enabled)
                    continue;

                float age = (float)(now - spark.BornAt) / life;
                if (age >= 1f)
                {
                    spark.Renderer.enabled = false;
                    continue;
                }

                Transform piece = spark.Renderer.transform;
                piece.position += (Vector3)(spark.Velocity * dt);
                spark.Velocity *= 1f - Mathf.Clamp01(4f * dt);
                piece.localScale = Vector3.one * Mathf.Lerp(1f, 0.3f, age);
                Color color = profile.TeleportFlashColor;
                color.a = 1f - age;
                spark.Renderer.color = color;
            }

            // The flash peaks at the burst and dies over one phase.
            float flashAge = (float)(now - flashAt) / Mathf.Max(profile.TeleportVanish, profile.TeleportAppear);
            flash.enabled = flashAge < 1f;
            if (!flash.enabled)
                return;

            flash.color = profile.TeleportFlashColor;
            flash.pointLightOuterRadius = profile.TeleportFlashRadius;
            flash.pointLightInnerRadius = 0f;
            flash.intensity = profile.TeleportFlashIntensity * (1f - flashAge);
        }
    }
}
