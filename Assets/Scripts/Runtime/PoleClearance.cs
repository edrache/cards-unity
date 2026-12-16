using System.Collections.Generic;
using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Solid space around the shaft.</summary>
    internal sealed class PoleClearance
    {
        private readonly List<Bounds> props = new();
        private readonly List<Vector3> vertices = new();
        private int firstProp;
        private readonly List<MeshCollider> surfaces = new();
        private readonly List<MeshCollider> nearbySurfaces = new();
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

        // A single box around a ladder would also cover the gaps between rungs.
        // Query these static meshes directly, without changing 2D movement.
        public void AddSurface(Transform model)
        {
            var surface = model.gameObject.AddComponent<MeshCollider>();
            surface.sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
            surfaces.Add(surface);
        }

        public void AddGate(Renderer gate) => gates.Add(gate);

        public void AddFrame(Door door, Transform frame)
        {
            doors.Add(door);
            AddSurface(frame);
        }

        public void Gather(Vector3 origin, float range)
        {
            nearbySurfaces.Clear();
            foreach (MeshCollider surface in surfaces)
                if (surface.bounds.SqrDistance(origin) <= range * range)
                    nearbySurfaces.Add(surface);

            nearby.Clear();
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

        // A floor projection can be well behind the wall under the cursor.
        // Select the nearest visible surface first, then test reach in 3D.
        public DelverAim.PoleContact Contact(Vector3 shoulder, Ray cursor, float length,
            float armReach, out bool reaches)
        {
            Gather(shoulder, length + armReach + 1);
            const float floor = .025f;
            float depth = -cursor.origin.z / cursor.direction.z;
            Vector3 point = cursor.GetPoint(depth);
            point.z = -floor;
            Vector3 normal = Vector3.zero;
            bool solid = false;
            foreach (MeshCollider surface in nearbySurfaces)
            {
                if (!surface.Raycast(cursor, out RaycastHit wall, depth)) continue;
                depth = wall.distance;
                point = wall.point + wall.normal * Radius;
                normal = wall.normal;
                solid = true;
            }

            for (int i = 0; i < nearby.Count; i++)
            {
                Bounds box = nearby[i];
                if (!box.IntersectRay(cursor, out float distance) || distance >= depth) continue;
                depth = distance;
                point = cursor.GetPoint(distance - .004f);
                normal = (point - box.ClosestPoint(point)).normalized;
                solid = i < firstProp;
            }

            // Leave room for both hands behind the ferrule even at full extension.
            Vector3 forward = Vector3.ProjectOnPlane(point - shoulder, Vector3.forward).normalized;
            float horizontal = ((Vector2)(point - shoulder)).magnitude;
            Vector3 grip = shoulder + forward * Mathf.Min(armReach, horizontal);
            float maxFront = DelverRig.MaxExtension(length);
            reaches = (point - grip).sqrMagnitude <= maxFront * maxFront;
            Vector3 tip = point;
            if (!reaches)
            {
                // Keep the tip on the floor when pointing past maximum range.
                float height = Mathf.Clamp(point.z - grip.z, -maxFront, maxFront);
                float projection = Mathf.Sqrt(Mathf.Max(0, maxFront * maxFront - height * height));
                tip = grip + forward * projection + Vector3.forward * height;
                solid = false;
                normal = Vector3.zero;
            }

            // A raised surface may be visible above another object. Check the
            // approach independently of the camera ray, including closed doors.
            Ray shaft = new(shoulder, tip - shoulder);
            float limit = Vector3.Distance(shoulder, tip);
            foreach (MeshCollider surface in nearbySurfaces)
            {
                if (!surface.Raycast(shaft, out RaycastHit hit, limit)) continue;
                limit = hit.distance;
                tip = shaft.GetPoint(Mathf.Max(0, limit - Radius));
                normal = hit.normal;
                solid = true;
            }
            for (int i = 0; i < nearby.Count; i++)
            {
                Bounds box = nearby[i];
                if (box.Contains(shoulder) || !box.IntersectRay(shaft, out float distance) || distance >= limit) continue;
                limit = distance;
                tip = shaft.GetPoint(Mathf.Max(0, distance - .004f));
                solid = i < firstProp;
                normal = (tip - box.ClosestPoint(tip)).normalized;
            }
            // Reject obstructions beyond the width of the contact patch.
            reaches &= (tip - point).sqrMagnitude <= Radius * Radius;
            return new DelverAim.PoleContact(tip, normal, solid);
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
            foreach (MeshCollider surface in nearbySurfaces)
            {
                if (surface.Raycast(forwards, out RaycastHit hit, upper + Radius))
                    upper = Mathf.Min(upper, hit.distance - Radius);
                if (surface.Raycast(backwards, out hit, length - lower + Radius))
                    lower = Mathf.Max(lower, length - hit.distance + Radius);
                if (upper < lower) return false;
            }
            front = Mathf.Clamp(front, lower, upper);
            return true;
        }
    }
}
