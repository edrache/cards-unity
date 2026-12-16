using UnityEngine;

namespace OsrDungeon
{
    /// <summary>What a pole strike met: decides the tap sound and the impact ring colour.</summary>
    public enum PoleTone
    {
        Floor,
        Wall,
        Hollow,
        Jammed
    }

    [DefaultExecutionOrder(50)]
    public sealed class PoleContactFeedback : MonoBehaviour
    {
        private const float ThrustTime = 0.055f;
        private const float ContactTime = 0.055f;
        private const float ReturnTime = 0.11f;
        private const float PulseTime = 0.24f;

        [SerializeField] private SpriteRenderer previewRing;
        [SerializeField] private SpriteRenderer impactRing;
        [SerializeField] private SpriteRenderer pole;
        [SerializeField] private AudioSource sound;
        [SerializeField] private AudioClip floorTap;
        [SerializeField] private AudioClip wallTap;
        [Tooltip("A floor with a void beneath it. Falls back to the floor tap when empty.")]
        [SerializeField] private AudioClip hollowTap;
        [SerializeField] private Color floorColor = new Color32(238, 222, 186, 150);
        [SerializeField] private Color wallColor = new Color32(245, 175, 101, 175);
        [SerializeField] private Color trapColor = new Color32(146, 221, 175, 220);
        [SerializeField] private Color hollowColor = new Color32(150, 170, 230, 200);

        private Vector3 restPosition;
        private Quaternion restRotation;
        private Vector2 restSize;
        private Vector3 impactPoint;
        private float elapsed = PulseTime;
        private Color pulseColor;
        private bool movingPole;

        private void Awake()
        {
            restPosition = pole.transform.localPosition;
            restRotation = pole.transform.localRotation;
            restSize = pole.size;
        }

        private static void PlaceRing(Transform ring, DelverAim.PoleContact hit)
        {
            Vector3 normal = hit.Normal;
            Quaternion rotation = hit.Position.z < 0 && hit.HitSolid && normal.sqrMagnitude > .5f
                ? Quaternion.FromToRotation(Vector3.back, normal)
                : Quaternion.identity;
            ring.SetPositionAndRotation(hit.Position + normal * .012f, rotation);
        }

        public void Preview(DelverAim.PoleContact hit, bool pressing)
        {
            PlaceRing(previewRing.transform, hit);
            previewRing.color = pressing ? trapColor : hit.HitSolid ? wallColor : floorColor;
            previewRing.enabled = true;
        }

        public void HidePreview()
        {
            previewRing.enabled = false;
        }

        public void Strike(DelverAim.PoleContact hit, PoleTone tone)
        {
            impactPoint = hit.Point;
            PlaceRing(impactRing.transform, hit);
            switch (tone)
            {
                case PoleTone.Wall:
                    pulseColor = wallColor;
                    sound.PlayOneShot(wallTap);
                    break;

                case PoleTone.Hollow:
                    pulseColor = hollowColor;
                    sound.PlayOneShot(hollowTap != null ? hollowTap : floorTap);
                    break;

                default:
                    pulseColor = tone == PoleTone.Jammed ? trapColor : floorColor;
                    sound.PlayOneShot(floorTap);
                    break;
            }

            elapsed = 0f;
        }

        private void LateUpdate()
        {
            if (elapsed < ThrustTime + ContactTime + ReturnTime)
            {
                float thrust = elapsed < ThrustTime
                    ? elapsed / ThrustTime
                    : 1f - Mathf.Max(0f, elapsed - ThrustTime - ContactTime) / ReturnTime;
                AnimatePole(Mathf.SmoothStep(0f, 1f, thrust));
                movingPole = true;
            }
            else if (movingPole)
            {
                ResetPole();
                movingPole = false;
            }

            float pulse = Mathf.Clamp01(elapsed / PulseTime);
            impactRing.enabled = pulse < 1f;
            if (impactRing.enabled)
            {
                impactRing.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.65f, pulse);
                Color color = pulseColor;
                color.a *= 1f - pulse;
                impactRing.color = color;
            }

            if (elapsed < PulseTime)
                elapsed += Mathf.Min(Time.deltaTime, ContactTime);
        }

        private void AnimatePole(float amount)
        {
            ResetPole();
            Transform shaft = pole.transform;
            Vector3 restTip = shaft.TransformPoint(Vector3.right * (restSize.x * 0.5f));
            Vector3 tip = Vector3.Lerp(restTip, impactPoint, amount);
            Vector3 grip = shaft.parent.position;
            Vector3 towardContact = tip - grip;
            if (towardContact.sqrMagnitude < 0.0001f)
                return;

            Vector3 direction = towardContact.normalized;
            float length = Mathf.Max(restSize.x, towardContact.magnitude + 0.12f);
            shaft.position = tip - direction * (length * 0.5f);
            shaft.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            pole.size = new Vector2(length, restSize.y);
        }

        private void ResetPole()
        {
            pole.transform.localPosition = restPosition;
            pole.transform.localRotation = restRotation;
            pole.size = restSize;
        }
    }
}
