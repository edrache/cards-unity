using System.Collections.Generic;

namespace OsrDungeon
{
    /// <summary>Something a bolt meets along its lane: a target it can hit, or a wall that stops it.</summary>
    public readonly struct LaneContact
    {
        public readonly double Distance;
        public readonly bool IsTarget;

        public LaneContact(double distance, bool isTarget)
        {
            Distance = distance;
            IsTarget = isTarget;
        }
    }

    /// <summary>A bolt flies along its lane from the hole and stops on the first thing it meets.</summary>
    public static class BoltLane
    {
        /// <summary>Index of the nearest contact if it is a target; -1 if a wall comes first or the lane is empty.</summary>
        public static int FirstHit(IReadOnlyList<LaneContact> contacts)
        {
            int nearest = -1;
            for (int i = 0; i < contacts.Count; i++)
            {
                if (nearest < 0 || contacts[i].Distance < contacts[nearest].Distance)
                    nearest = i;
            }

            return nearest >= 0 && contacts[nearest].IsTarget ? nearest : -1;
        }
    }
}
