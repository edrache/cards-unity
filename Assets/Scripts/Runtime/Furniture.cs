using UnityEngine;

namespace OsrDungeon
{
    /// <summary>A solid prop that the delver can push by walking into it.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Furniture : MonoBehaviour
    {
        [SerializeField] private FurnitureProfile profile;

        private Rigidbody2D body;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(FurnitureProfile)}", this);
                enabled = false;
                return;
            }

            body = GetComponent<Rigidbody2D>();
            ApplyProfile();
        }

        private void FixedUpdate()
        {
            // Profile assets can be tuned during Play without respawning existing props.
            ApplyProfile();
        }

        private void ApplyProfile()
        {
            RigidbodyType2D type = profile.Movable ? RigidbodyType2D.Dynamic : RigidbodyType2D.Static;
            if (body.bodyType != type)
                body.bodyType = type;

            if (type == RigidbodyType2D.Static)
                return;

            RigidbodyConstraints2D constraints = profile.CanPivot
                ? RigidbodyConstraints2D.None
                : RigidbodyConstraints2D.FreezeRotation;
            if (body.constraints != constraints)
                body.constraints = constraints;
            if (body.mass != profile.Mass)
                body.mass = profile.Mass;
            if (body.linearDamping != profile.SlideDamping)
                body.linearDamping = profile.SlideDamping;
            if (body.angularDamping != profile.TurnDamping)
                body.angularDamping = profile.TurnDamping;
        }
    }
}
