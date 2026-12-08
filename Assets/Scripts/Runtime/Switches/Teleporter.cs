using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Switch target that sends whoever switched it on to <see cref="destination"/> (a delver with
    /// <see cref="DelverTeleport"/>). "Off" does nothing. The destination must not lie on a plate.
    /// </summary>
    public sealed class Teleporter : MonoBehaviour, ISwitchTarget
    {
        [SerializeField] private Transform destination;
        [Tooltip("Put the pole and the lantern back in the delver's hands, wherever they were left.")]
        [SerializeField] private bool recallTools;

        public Transform Destination => destination;

        public void Switch(SwitchSignal signal)
        {
            if (signal.On && signal.Activator != null && signal.Activator.TryGetComponent(out DelverTeleport teleport))
                teleport.TeleportTo(destination, recallTools);
        }
    }
}
