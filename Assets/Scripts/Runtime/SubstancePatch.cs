using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// A patch of a substance on the floor. Any <see cref="TrackMaker"/> walking through it soaks its feet
    /// and leaves prints afterwards. Patches never run out.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class SubstancePatch : MonoBehaviour
    {
        [SerializeField] private SubstanceDefinition definition;
        [SerializeField] private SpriteRenderer sprite;

        public SubstanceDefinition Definition => definition;

        private void Awake()
        {
            if (sprite != null && definition != null)
                sprite.color = definition.Color;
        }

        /// <summary>The substance is used up (burned): the patch stops soaking feet and disappears.</summary>
        public void BurnOut()
        {
            if (sprite != null)
                sprite.enabled = false;
            if (TryGetComponent(out Collider2D area))
                area.enabled = false;
            enabled = false;
        }

        /// <summary>Undoes <see cref="BurnOut"/>: the patch shows and soaks feet again.</summary>
        public void Restore()
        {
            if (sprite != null)
                sprite.enabled = true;
            if (TryGetComponent(out Collider2D area))
                area.enabled = true;
            enabled = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (definition != null && other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent(out TrackMaker maker))
                maker.EnterPatch(this);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.attachedRigidbody != null && other.attachedRigidbody.TryGetComponent(out TrackMaker maker))
                maker.ExitPatch(this);
        }
    }
}
