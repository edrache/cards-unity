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
