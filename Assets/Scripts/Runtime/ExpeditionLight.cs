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
        [SerializeField, Min(1f)] private float burnDuration = 60f;

        private double startedAt;
        private float fullRadius;
        private float fullIntensity;
        private int displayedSeconds = -1;

        private void Start()
        {
            fullRadius = playerLight.pointLightOuterRadius;
            fullIntensity = playerLight.intensity;
            startedAt = Time.timeAsDouble;
            ShowRemaining(burnDuration);
        }

        private void Update()
        {
            ShowRemaining(Mathf.Max(0f, burnDuration - (float)(Time.timeAsDouble - startedAt)));
        }

        private void ShowRemaining(float seconds)
        {
            float remaining = seconds / burnDuration;
            remainingBar.anchorMax = new Vector2(remaining, 1f);

            playerLight.enabled = seconds > 0f;
            playerLight.pointLightOuterRadius = Mathf.Lerp(fullRadius * 0.45f, fullRadius, remaining);
            playerLight.intensity = fullIntensity * Mathf.Clamp01(remaining * 5f);

            int wholeSeconds = Mathf.CeilToInt(seconds);
            if (wholeSeconds != displayedSeconds)
            {
                displayedSeconds = wholeSeconds;
                remainingLabel.text = wholeSeconds > 0 ? $"{wholeSeconds}s" : "Spent";
            }
        }
    }
}
