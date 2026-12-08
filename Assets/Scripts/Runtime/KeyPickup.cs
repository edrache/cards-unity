using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// A key lying on the floor; walking over it puts it in the delver's pocket. The key fits every lock of
    /// its <see cref="LockProfile"/> and takes that lock's plate colour.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class KeyPickup : MonoBehaviour
    {
        [SerializeField] private LockProfile lockProfile;
        [SerializeField] private SpriteRenderer sprite;

        private bool collected;

        public LockProfile Lock => lockProfile;

        private void Awake()
        {
            Tint();
        }

        /// <summary>Sets the lock type of a key spawned at runtime.</summary>
        public void Configure(LockProfile type)
        {
            lockProfile = type;
            Tint();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // Several colliders on the delver can enter in the same step; count the key once.
            if (collected || other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out KeyRing keys))
                return;

            collected = true;
            keys.Add(lockProfile);
            if (lockProfile != null)
                SoundEffects.PlayRandom(keys, lockProfile.KeyPickUpSounds, lockProfile.MixerGroup);
            Destroy(gameObject);
        }

        private void Tint()
        {
            if (sprite != null && lockProfile != null)
                sprite.color = lockProfile.PlateColor;
        }
    }
}
