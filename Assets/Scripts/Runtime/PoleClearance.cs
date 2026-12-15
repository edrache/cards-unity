using System.Collections.Generic;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Solid space around the shaft, independent of the camera cutaway.</summary>
    internal sealed class PoleClearance
    {
        private readonly List<Bounds> solids = new();
        private readonly List<Collider2D> gates = new();
        private readonly List<Bounds> nearby = new();
        private readonly List<Door> doors = new();
        private const float Radius = .036f; // 27 mm metal bands plus a little play.

        public void AddWall(Vector3 min, Vector3 max)
        {
            // Reserve room for the irregular surface of the Blender rock.
            Bounds wall = new();
            wall.SetMinMax(min + new Vector3(-.15f, -.15f, -5), max + new Vector3(.15f, .15f, .1f));
            solids.Add(wall);
        }

        public void AddGate(Collider2D gate) => gates.Add(gate);

        public void AddFrame(Door door, float heightScale)
        {
            doors.Add(door);
            // Dimensions follow Frame in build_catacombs.py. The clear opening is
            // narrower than the movement trigger, and an upright pole hits the lintel.
            Transform frame = door.transform;
            float width = door.Doorway.size.x / 1.5f;
            void Block(float x, float bottom, float w, float depth)
            {
                Vector3 centre = frame.position + frame.right * (x * width) + Vector3.back * (bottom + 4) * .5f;
                Vector3 size = frame.right * (w * width) + frame.up * depth;
                solids.Add(new Bounds(centre, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 4 - bottom)
                    + Vector3.one * (2 * Radius)));
            }
            Block(-.69f, -.1f, .30f, .54f);
            Block(.69f, -.1f, .30f, .54f);
            Block(0, 1.29f * heightScale, 1.7f, .56f);
        }

        public void Gather(Vector3 origin, float range)
        {
            nearby.Clear();
            foreach (Bounds box in solids)
                if (box.SqrDistance(origin) <= range * range)
                    nearby.Add(box);
            foreach (Collider2D gate in gates)
            {
                if (!gate || !gate.isActiveAndEnabled) continue;
                Bounds box = gate.bounds;
                if (box.SqrDistance(origin) > range * range) continue;
                box.center += Vector3.back * 2;
                box.size = new Vector3(box.size.x, box.size.y, 4.2f) + Vector3.one * (2 * Radius);
                nearby.Add(box);
            }
        }

        // Guide the hands towards the centre of the passage before either end catches.
        public float Passage(Vector3 origin, out Vector3 centre, out Vector3 normal)
        {
            float strength = 0;
            centre = normal = default;
            foreach (Door door in doors)
            {
                if (!door.IsOpen) continue;
                Transform frame = door.transform;
                Vector3 offset = origin - frame.position;
                float across = Vector3.Dot(frame.right, offset);
                float depth = Vector3.Dot(frame.up, offset);
                float blend = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.36f, 1.48f, Mathf.Abs(depth)))
                    * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.48f, .95f, Mathf.Abs(across)));
                if (blend <= strength) continue;
                strength = blend;
                centre = frame.position + frame.up * depth;
                normal = frame.up;
            }
            return strength;
        }

        // Clip the line in BOTH directions. The hands may slide along the shaft
        // only within the interval that leaves the full rigid length unobstructed.
        public bool Fit(Vector3 pivot, Vector3 axis, float length, float grip, ref float front)
        {
            float lower = grip, upper = length - grip;
            if (axis.z > 0) upper = Mathf.Min(upper, (-pivot.z - .006f) / axis.z);
            if (axis.z < 0) lower = Mathf.Max(lower, length - (-pivot.z - .03f) / -axis.z);
            Ray forwards = new(pivot, axis), backwards = new(pivot, -axis);
            foreach (Bounds box in nearby)
            {
                if (box.Contains(pivot)) return false;
                if (box.IntersectRay(forwards, out float distance))
                    upper = Mathf.Min(upper, distance);
                else if (box.IntersectRay(backwards, out distance))
                    lower = Mathf.Max(lower, length - distance);
                if (upper < lower) return false;
            }
            if (upper < lower) return false;
            front = Mathf.Clamp(front, lower, upper);
            return true;
        }
    }
}
