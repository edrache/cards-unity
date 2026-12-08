using System;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Marks a body that bolts can hit and that trips wires by walking into them: the delver now, enemies later.
    /// What a hit does is up to whoever listens to <see cref="Hit"/>.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class BoltTarget : MonoBehaviour
    {
        [Tooltip("Whether walking into a tripwire springs it.")]
        [SerializeField] private bool tripsWires = true;

        /// <summary>Raised with the direction the bolt was flying.</summary>
        public event Action<BoltTarget, Vector2> Hit;

        /// <summary>Raised when this body catches a wire: it is held in place for the given seconds.</summary>
        public event Action<BoltTarget, float> Tripped;

        public bool TripsWires => tripsWires;

        public void TakeBolt(Vector2 direction)
        {
            Hit?.Invoke(this, direction);
        }

        public void TripOver(float seconds)
        {
            Tripped?.Invoke(this, seconds);
        }
    }
}
