using System.Collections.Generic;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Solid space around the shaft, independent of the camera cutaway.</summary>
    internal sealed class PoleClearance
    {
        private readonly List<Bounds> props = new();
        private readonly List<Vector3> vertices = new();
        private int firstProp;
        private readonly List<Bounds> solids = new();
        private readonly List<Renderer> gates = new();
        private readonly List<Bounds> nearby = new();
        private readonly List<Door> doors = new();
        private const float Radius = .036f; // 27 mm metal bands plus a little play.

        // Registration happens after placing each static prop. Measure the rotated
        // mesh once so turning a round barrel does not inflate its footprint.
        public void AddProp(Transform model)
        {
            Mesh mesh = model.GetComponent<MeshFilter>().sharedMesh;
            Bounds box = model.GetComponent<Renderer>().bounds;
            if (mesh.isReadable && mesh.vertexCount > 0)
            {
                mesh.GetVertices(vertices);
                Matrix4x4 world = model.localToWorldMatrix;
                box = new Bounds(world.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                foreach (Vector3 vertex in vertices)
                    box.Encapsulate(world.MultiplyPoint3x4(vertex));
            }
            box.Expand(2 * Radius);
            props.Add(box);
        }

        public void AddWall(Vector3 min, Vector3 max)
        {
            // Reserve room for the irregular surface of the Blender rock.
            Bounds wall = new();
            wall.SetMinMax(min + new Vector3(-.15f, -.15f, -5), max + new Vector3(.15f, .15f, .1f));
            solids.Add(wall);
        }

        public void AddGate(Renderer gate) => gates.Add(gate);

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
            foreach (Renderer gate in gates)
            {
                // Movement colliders cover the full threshold. The shaft only
                // needs to clear the actual bars or leaf and their fittings.
                if (!gate || !gate.enabled || !gate.gameObject.activeInHierarchy) continue;
                Bounds box = gate.bounds;
                if (box.SqrDistance(origin) > range * range) continue;
                box.Expand(2 * Radius);
                nearby.Add(box);
            }

            firstProp = nearby.Count;
            foreach (Bounds box in props)
                if (box.SqrDistance(origin) <= range * range)
                    nearby.Add(box);
        }

        // A low object can catch the sloping shaft even if its tip is past
        // the object. Preserve the requested XY and lift just enough to clear
        // the far edge. Height on this board points along negative Z.
        public Vector3 Surface(Vector3 pivot, Vector3 tip)
        {
            Vector3 offset = tip - pivot;
            offset.z = 0;
            float distance = offset.magnitude;
            Ray back = new(tip, -offset);
            for (int i = firstProp; i < nearby.Count; i++)
            {
                Bounds box = nearby[i];
                float top = box.min.z - .003f;
                if (tip.z <= top || pivot.z >= top) continue;
                // Intersect the footprint in the horizontal plane of the tip.
                Vector3 center = box.center;
                center.z = back.origin.z;
                box.center = center;
                if (box.Contains(back.origin))
                    tip.z = top;
                else if (box.IntersectRay(back, out float gap) && gap < distance)
                    tip.z = Mathf.Min(tip.z, pivot.z + (top - pivot.z) * distance / (distance - gap));
            }
            return tip;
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
