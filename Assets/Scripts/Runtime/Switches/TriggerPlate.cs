using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// A plate in the floor: pressed while a delver stands on it, released when they leave. Sends "on" to its
    /// targets when pressed and "off" when released, with the delver as the activator.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class TriggerPlate : MonoBehaviour
    {
        [SerializeField] private TriggerPlateProfile profile;
        [SerializeField] private SpriteRenderer plate;
        [Tooltip("Components implementing ISwitchTarget (teleporter, reset, later doors and gates).")]
        [SerializeField] private MonoBehaviour[] targets = new MonoBehaviour[0];

        private readonly PlateOccupancy occupancy = new PlateOccupancy();

        public bool IsPressed => occupancy.IsPressed;

        private void OnValidate()
        {
            SwitchTargets.Validate<ISwitchTarget>(this, targets);
        }

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(TriggerPlateProfile)}", this);
                enabled = false;
                return;
            }
            SwitchTargets.Validate<ISwitchTarget>(this, targets);
            Show(false);
        }

        private void OnDisable()
        {
            occupancy.Clear();
            if (profile != null)
                Show(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!enabled || !IsDelver(other, out Rigidbody2D body))
                return;

            if (!occupancy.Enter(body.GetInstanceID()))
                return;

            Show(true);
            SoundEffects.PlayRandom(this, profile.PressSounds, profile.MixerGroup);
            SwitchTargets.Send(targets, new SwitchSignal(true, body.gameObject));
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!enabled || !IsDelver(other, out Rigidbody2D body))
                return;

            if (!occupancy.Exit(body.GetInstanceID()))
                return;

            Show(false);
            SoundEffects.PlayRandom(this, profile.ReleaseSounds, profile.MixerGroup);
            SwitchTargets.Send(targets, new SwitchSignal(false, body.gameObject));
        }

        private static bool IsDelver(Collider2D other, out Rigidbody2D body)
        {
            body = other.attachedRigidbody;
            return body != null && body.TryGetComponent<DelverHands>(out _);
        }

        private void Show(bool pressed)
        {
            if (plate != null)
                plate.sprite = pressed ? profile.PressedSprite : profile.ReleasedSprite;
        }
    }
}
