using UnityEngine;
using UnityEngine.Serialization;

namespace OsrDungeon
{
    public sealed class TimedDoor : MonoBehaviour
    {
        public enum TimingResult
        {
            Early,
            Success,
            Late
        }

        [SerializeField] private GameObject closedDoor;
        [SerializeField] private GameObject openDoor;
        [SerializeField, Min(0.1f)] private float interactionRange = 1.45f;
        [SerializeField, Min(0.1f), FormerlySerializedAs("earliestRelease")] private float earliestConfirm = 0.8f;
        [SerializeField, Min(0.1f), FormerlySerializedAs("latestRelease")] private float latestConfirm = 1.2f;
        [SerializeField, Min(0.1f)] private float cueDuration = 1.6f;

        public bool IsOpen { get; private set; }
        public float InteractionRange => interactionRange;
        public Collider2D Target { get; private set; }

        public float WindowStart => earliestConfirm / CueDuration;
        public float WindowEnd => latestConfirm / CueDuration;
        public float CueDuration => Mathf.Max(cueDuration, latestConfirm + 0.1f);

        private void Awake()
        {
            Target = closedDoor.GetComponent<Collider2D>();
        }

        public bool IsInRange(Vector2 position)
        {
            return ((Vector2)transform.position - position).sqrMagnitude <= interactionRange * interactionRange;
        }

        public float GetProgress(double elapsed)
        {
            return Mathf.Clamp01((float)(elapsed / CueDuration));
        }

        public TimingResult Confirm(double elapsed)
        {
            if (elapsed < earliestConfirm)
                return TimingResult.Early;

            if (elapsed > latestConfirm)
                return TimingResult.Late;

            IsOpen = true;
            closedDoor.SetActive(false);
            openDoor.SetActive(true);
            return TimingResult.Success;
        }

        private void OnValidate()
        {
            latestConfirm = Mathf.Max(earliestConfirm, latestConfirm);
            cueDuration = Mathf.Max(latestConfirm + 0.1f, cueDuration);
        }
    }
}
