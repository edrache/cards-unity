using UnityEngine;

namespace OsrDungeon
{
    /// <summary>A key lying on the floor; walking over it puts it in the delver's pocket.</summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class KeyPickup : MonoBehaviour
    {
        private bool collected;

        private void OnTriggerEnter2D(Collider2D other)
        {
            // Several colliders on the delver can enter in the same step; count the key once.
            if (collected || other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out KeyRing keys))
                return;

            collected = true;
            keys.Add(1);
            Destroy(gameObject);
        }
    }
}
