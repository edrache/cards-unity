using System.Collections.Generic;

namespace OsrDungeon
{
    /// <summary>
    /// Who stands on a plate. A body may touch it with several colliders; it counts once. The plate is pressed
    /// from the first body's first collider until the last body's last collider leaves.
    /// </summary>
    public sealed class PlateOccupancy
    {
        private readonly Dictionary<int, int> collidersByBody = new Dictionary<int, int>();

        public bool IsPressed => collidersByBody.Count > 0;

        /// <summary>Returns true only when the plate goes from empty to pressed.</summary>
        public bool Enter(int bodyId)
        {
            bool wasPressed = IsPressed;
            collidersByBody.TryGetValue(bodyId, out int count);
            collidersByBody[bodyId] = count + 1;
            return !wasPressed;
        }

        /// <summary>Returns true only when the last collider of the last body leaves.</summary>
        public bool Exit(int bodyId)
        {
            if (!collidersByBody.TryGetValue(bodyId, out int count))
                return false;

            if (count > 1)
            {
                collidersByBody[bodyId] = count - 1;
                return false;
            }

            collidersByBody.Remove(bodyId);
            return !IsPressed;
        }

        /// <summary>Forgets everyone without a release (the plate was disabled).</summary>
        public void Clear()
        {
            collidersByBody.Clear();
        }
    }
}
