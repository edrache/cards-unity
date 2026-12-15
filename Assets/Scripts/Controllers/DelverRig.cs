using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Poses the rigid Blender joints in world space. Only the rendered traveller moves.</summary>
    internal sealed class DelverRig
    {
        private static readonly Vector3 Up = Vector3.back;
        private readonly Transform root, torso, head, skirt, capeLeft, capeRight;
        private readonly Limb leftLeg, rightLeg, leftArm, rightArm;
        private readonly DelverProfile profile;
        private readonly Animation cloth;
        private readonly AnimationState walk, idle;
        private Vector3 previous, travel;
        private float cycle, weight, swing, drape, drapeSpeed;
        private Vector3 carry, carryAxis;
        private Quaternion basis;

        internal Vector3 Forward => -root.up;
        internal Vector3 Right => root.right;
        internal Transform Candle { get; }
        internal Transform Staff { get; }

        internal DelverRig(Transform avatar, DelverProfile tuning)
        {
            root = avatar;
            profile = tuning;
            previous = root.position;
            torso = root.Find("Body");
            head = torso.Find("Head");
            skirt = torso.Find("Coattails");
            capeLeft = torso.Find("CapeL");
            capeRight = torso.Find("CapeR");
            Candle = head.Find("Candle");
            Staff = root.Find("Staff");
            leftArm = new Limb(torso.Find("ArmL"), "ForearmL", "GripL");
            rightArm = new Limb(torso.Find("ArmR"), "ForearmR", "GripR");
            leftLeg = new Limb(torso.Find("ThighL"), "ShinL", "BootL");
            rightLeg = new Limb(torso.Find("ThighR"), "ShinR", "BootR");

            cloth = root.GetComponent<Animation>();
            cloth.wrapMode = WrapMode.Loop;
            idle = cloth["Idle"];
            walk = cloth["Walk"];
            idle.enabled = walk.enabled = true;
            idle.speed = walk.speed = 0;
        }

        // Key poses are timed by distance. The follow-through of the cloth runs
        // on the same clock, so a change of speed cannot separate the two.
        internal void Step(Vector3 facing, float crouch, float probe, float anticipation, float dt)
        {
            Vector3 delta = root.position - previous;
            previous = root.position;
            float distance = delta.magnitude;
            if (distance > profile.StepLength * 2)
                distance = weight = 0;
            if (distance > .00001f)
            {
                cycle = Mathf.Repeat(cycle + distance / (2 * profile.StepLength), 1);
                travel = delta / distance;
            }
            float speed = distance / Mathf.Max(.0001f, dt);
            float target = Mathf.Clamp01(speed / (profile.FullSwaySpeed * .36f));
            weight = Mathf.MoveTowards(weight, target, dt * profile.SwayResponse);
            float phase = cycle * 2 * Mathf.PI;
            swing = Mathf.Cos(phase) * weight;
            float sway = Mathf.Sin(phase) * weight;

            idle.normalizedTime = Mathf.Repeat(Time.time * profile.BreathsPerSecond, 1);
            walk.normalizedTime = cycle;
            walk.weight = weight;
            idle.weight = 1 - weight;
            cloth.Sample();

            basis = Quaternion.LookRotation(facing, Up) * Dungeon3D.Upright;
            root.rotation = basis;
            // Shift weight, look into the dark, hold, then overshoot slightly
            // on the way back. The gaze leads the shoulders and the pole.
            float rest = (1 - weight) * (1 - crouch) * (1 - probe);
            float t = Mathf.Repeat(Time.time, 9.6f);
            float glance = rest * (Beat(t, .72f, 1.22f, 2.14f, 2.81f) - .18f * Beat(t, 2.67f, 2.92f, 3, 3.54f)
                - .78f * Beat(t, 5.4f, 6.31f, 6.72f, 7.23f));
            float shift = rest * (Beat(t, 1.05f, 1.83f, 3.1f, 4.2f) - Beat(t, 5.67f, 6.5f, 7.32f, 8.56f));
            float breath = Mathf.Sin(idle.normalizedTime * 2 * Mathf.PI) * rest;
            // Compress after heel contact, then rise over the planted foot.
            float stride = Mathf.Repeat(cycle * 2, 1);
            float dip = Beat(stride, 0, .14f, .15f, .46f);
            float rise = Beat(stride, .19f, .6f, .63f, 1);
            float hip = .856f + profile.Breathing * breath - .024f * Mathf.Abs(shift)
                + weight * (-.03f - .026f * dip + profile.StepBob * rise);
            float lean = 7 + weight * 5 + breath * 1.7f + probe * 14 - anticipation * 6;
            float twist = -profile.ShoulderRoll * swing + shift * 9 + probe * 30;
            torso.position = root.position + Up * Mathf.Lerp(hip, .36f, crouch)
                + Right * (profile.SideShift * 2.35f * sway + .052f * shift)
                + Forward * (-.085f * crouch + .042f * probe - .04f * anticipation);
            torso.rotation = basis * Quaternion.Euler(Mathf.Lerp(lean, 67, crouch),
                (sway * 3.1f + shift * 4) * (1 - crouch), twist * (1 - crouch));
            head.rotation = basis * Quaternion.Euler(1 + 31 * crouch + 12 * probe - 6 * Mathf.Abs(glance)
                + 2.7f * weight * Mathf.Sin(2 * phase - .81f) + 2 * breath, -sway * 2 + 5 * glance, 38 * glance + swing * 3);
            skirt.rotation = basis * Quaternion.Euler(6 * weight, 0, 0) * skirt.localRotation;

            // Gravity pulls down on the hem. Let it lag the bend and sweep
            // forward as the traveller stands up again.
            if (dt > 0)
                drape = Mathf.SmoothDamp(drape, 22f * crouch + 9f * probe, ref drapeSpeed, .16f, Mathf.Infinity, dt);
            capeLeft.localRotation *= Quaternion.Euler(-drape, 0, 0);
            capeRight.localRotation *= Quaternion.Euler(-drape * .86f, 0, 0);

            Foot(rightLeg, 1, cycle, crouch);
            Foot(leftLeg, -1, Mathf.Repeat(cycle + .5f, 1), crouch);
            // Let the hands settle a beat after the head changes direction.
            carry = root.position + Right * (.025f + shift * .06f) + Forward * (.397f + probe * .015f)
                + Up * (1.084f + .021f * breath + .055f * shift + .029f * weight * Mathf.Sin(2 * phase - .95f)
                    - .052f * weight + .067f * anticipation);
            carryAxis = (-Right * .78f + Forward * (.38f + shift * .13f + swing * .08f)
                - Up * (.56f + .083f * shift + .09f * sway)).normalized;
        }

        internal static float Beat(float t, float start, float peak, float hold, float end)
            => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, peak, t))
                * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(hold, end, t));

        private void Foot(Limb leg, int side, float t, float crouch)
        {
            float airborne = Mathf.Clamp01(t * 2 - 1);
            float arc = Mathf.Sin(Mathf.PI * airborne) * weight;
            float reach = t < .5f ? .5f - 2 * t : Mathf.SmoothStep(-.5f, .5f, airborne);
            Vector3 ahead = Vector3.Lerp(Forward, travel * (Vector3.Dot(Forward, travel) < -.15f ? -1 : 1),
                weight * .42f).normalized;
            Vector3 foot = root.position + Right * (side * (.11f + .063f * crouch + .031f * arc))
                + travel * (reach * profile.StepLength * weight)
                + Up * (.089f + arc * (.18f - .078f * airborne))
                + Forward * (side * (.071f * (1 - weight) + .032f * crouch));
            Vector3 knee = ahead + Right * (side * (.16f + .62f * crouch));
            Quaternion shoe = Quaternion.LookRotation(ahead, Up) * Dungeon3D.Upright
                * Quaternion.Euler(arc * (52 - airborne * 83), 0, side * 8);
            leg.Solve(foot, knee, shoe);
        }

        private Vector3 RestHand(int side)
        {
            Vector3 shoulder = side > 0 ? rightArm.Start : leftArm.Start;
            return shoulder + Right * (side * .105f) - Up * (.592f - .07f * swing * swing)
                + Forward * .064f - travel * (side * swing * profile.HandSwing * 4.4f);
        }

        internal void FreeHands()
        {
            rightArm.Solve(RestHand(1), Right * .65f - Forward, basis);
            leftArm.Solve(RestHand(-1), -Right * .65f - Forward, basis);
        }

        // Fit a single rigid shaft into both reach spheres before solving either arm.
        // On a probe the ferrule stays pinned to the gameplay contact.
        internal void Hold(Vector3 grasp, Vector3 floorAxis, float offset, float reach, float rise,
            float probe, Vector3 tip, float length)
        {
            Vector3 pivot = Vector3.Lerp(grasp, carry, rise)
                + Up * (.117f * Mathf.Sin(Mathf.PI * rise));
            Vector3 axis = Vector3.Slerp(floorAxis, carryAxis, Mathf.SmoothStep(0, 1, rise));
            // Lead with the left shoulder and pass the butt outside the right sleeve.
            Vector3 brace = Right * .365f + Forward * .426f + Up * 1.16f;
            pivot = Vector3.Lerp(pivot, root.position + brace, probe);
            axis = Vector3.Slerp(axis, (tip - pivot).normalized, probe);
            float span = Mathf.Lerp(.187f, .148f, probe);
            if (reach >= 1f)
            {
                for (int i = 0; i < 5; i++)
                {
                    if (probe >= .999f)
                        axis = (tip - pivot).normalized;
                    pivot = rightArm.Clamp(pivot - span * axis) + span * axis;
                    pivot = leftArm.Clamp(pivot + span * axis) - span * axis;
                }
            }

            float front = Mathf.Lerp(length * .5f - offset, length * .5f, rise);
            front = Mathf.Lerp(front, (tip - pivot).magnitude, probe);
            front = Mathf.Clamp(front, span + .04f, length - span - .04f);
            if (axis.z * front > -pivot.z - .006f)
            {
                float slope = Mathf.Clamp01((-pivot.z - .006f)/front);
                axis = Vector3.ProjectOnPlane(axis, Up).normalized * Mathf.Sqrt(1 - slope * slope) - Up * slope;
            }
            Vector3 centre = pivot + axis * (front - length * .5f);
            Staff.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.right, axis));
            Quaternion grip = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(Up, -axis), reach) * basis;
            rightArm.Solve(Vector3.Lerp(RestHand(1), pivot - span * axis, reach), Right * .85f - Forward * .66f - Up, basis);
            leftArm.Solve(Vector3.Lerp(RestHand(-1), pivot + span * axis, reach), -Right * .85f - Forward * .66f - Up, basis);
            leftArm.End.rotation = rightArm.End.rotation = grip;
        }

        private sealed class Limb
        {
            private readonly Transform upper, lower;
            private readonly float a, b;
            internal Vector3 Start => upper.position;
            internal Transform End { get; }

            internal Limb(Transform joint, string middle, string end)
            {
                upper = joint;
                lower = upper.Find(middle);
                End = lower.Find(end);
                a = lower.localPosition.magnitude;
                b = End.localPosition.magnitude;
            }

            internal Vector3 Clamp(Vector3 point)
                => Start + Vector3.ClampMagnitude(point - Start, a + b - .004f);

            internal void Solve(Vector3 target, Vector3 bend, Quaternion orientation)
            {
                Vector3 to = target - Start;
                float length = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
                Vector3 axis = to.normalized;
                float along = (a * a + length * length - b * b) / (2 * length);
                float height = Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                Vector3 mid = axis * along + Vector3.ProjectOnPlane(bend, axis).normalized * height;
                // Both segments point down the local negative Z axis in the FBX.
                Vector3 down = orientation * Vector3.back;
                upper.rotation = Quaternion.FromToRotation(down, mid) * orientation;
                lower.rotation = Quaternion.FromToRotation(down, axis * length - mid) * orientation;
                End.rotation = orientation;
            }
        }
    }
}
