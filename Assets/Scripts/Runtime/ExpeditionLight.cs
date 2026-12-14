using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace OsrDungeon
{
    public sealed class ExpeditionLight : MonoBehaviour
    {
        [SerializeField] private Light2D playerLight;
        [SerializeField] private RectTransform remainingBar;
        [SerializeField] private Text remainingLabel;
        [SerializeField] private LanternProfile profile;
        [Tooltip("Trapdoors whose draft makes the flame flicker near them.")]
        [SerializeField] private Trapdoor[] drafts = new Trapdoor[0];

        private double startedAt;
        private float fullRadius;
        private float fullIntensity;
        private int displayedSeconds = -1;
        private bool burntOut;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(LanternProfile)}", this);
                enabled = false;
            }
        }

        private void Start()
        {
            fullRadius = playerLight.pointLightOuterRadius;
            fullIntensity = playerLight.intensity;
            startedAt = Time.timeAsDouble;
            ShowRemaining(profile.BurnDuration);
        }

        private void Update()
        {
            ShowRemaining(Mathf.Max(0f, profile.BurnDuration - (float)(Time.timeAsDouble - startedAt)));
        }

        /// <summary>Intensity multiplier from the strongest draft at the lantern's own position.</summary>
        private float DraftFlicker()
        {
            if (drafts == null || drafts.Length == 0)
                return 1f;

            Vector2 flame = playerLight.transform.position;
            double strength = 0;
            foreach (Trapdoor trapdoor in drafts)
            {
                if (trapdoor != null && trapdoor.isActiveAndEnabled)
                    strength = System.Math.Max(strength, Draft.Strength(Vector2.Distance(flame, trapdoor.Centre), trapdoor.DraftRadius));
            }

            return (float)Draft.Flicker(strength, Time.timeAsDouble);
        }

        private void ShowRemaining(float seconds)
        {
            float remaining = seconds / profile.BurnDuration;
            remainingBar.anchorMax = new Vector2(remaining, 1f);

            playerLight.enabled = seconds > 0f;
            if (seconds <= 0f && !burntOut)
            {
                burntOut = true;
                SoundEffects.PlayRandom(playerLight, profile.BurnOutSounds, profile.MixerGroup);
            }
            playerLight.pointLightOuterRadius = Mathf.Lerp(fullRadius * 0.45f, fullRadius, remaining);
            // Gentle flame motion leaves the burn timer, reach and draft response unchanged.
            float flame = 1f + .055f * (Mathf.PerlinNoise(Time.time * 3.7f, .35f) - .5f);
            playerLight.intensity = fullIntensity * Mathf.Clamp01(remaining * 5f) * DraftFlicker() * flame;

            int wholeSeconds = Mathf.CeilToInt(seconds);
            if (wholeSeconds != displayedSeconds)
            {
                displayedSeconds = wholeSeconds;
                remainingLabel.text = wholeSeconds > 0 ? $"{wholeSeconds}s" : "Spent";
            }
        }
    }
}
