using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Poses the rigid Blender joints in world space. Only the rendered traveller moves.</summary>
    internal sealed class DelverRig
    {
        private static readonly Vector3 Up = Vector3.back;
        private readonly Transform root, torso, head, skirt;
        private readonly Limb leftLeg, rightLeg, leftArm, rightArm;
        private readonly DelverProfile profile;
        private readonly Animation cloth;
        private readonly AnimationState walk, idle;
        private Vector3 previous, travel;
        private float cycle, weight, swing, lift;
        private Quaternion basis;

        internal Vector3 Forward => -root.up;
        internal Vector3 Right => root.right;
        internal Vector3 Hand => rightArm.End.position;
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

        // A step advances only when the character actually travels along the board.
        internal void Step(Vector3 facing, float crouch, float dt)
        {
            Vector3 delta = root.position - previous;
            previous = root.position;
            float distance = delta.magnitude;
            if (distance > profile.StepLength * 2) // Teleport or reset.
                distance = weight = 0;
            if (distance > .00001f)
            {
                cycle = Mathf.Repeat(cycle + distance / (2 * profile.StepLength), 1);
                travel = delta / distance;
            }
            float speed = distance / Mathf.Max(.0001f, dt);
            float target = Mathf.Clamp01(speed / (profile.FullSwaySpeed * .4f));
            weight = Mathf.MoveTowards(weight, target, dt * profile.SwayResponse);
            float phase = cycle * 2 * Mathf.PI;
            swing = Mathf.Cos(phase) * weight;
            float sway = Mathf.Sin(phase) * weight;
            lift = sway * sway;

            idle.normalizedTime = Mathf.Repeat(Time.time * profile.BreathsPerSecond, 1);
            walk.normalizedTime = cycle;
            walk.weight = weight;
            idle.weight = 1 - weight;
            cloth.Sample();

            basis = Quaternion.LookRotation(facing, Up) * Dungeon3D.Upright;
            root.rotation = basis;
            float breath = Mathf.Sin(idle.normalizedTime * 2 * Mathf.PI) * profile.Breathing;
            float hip = .45f + breath * .5f * (1 - weight) - weight * .067f + lift * profile.StepBob;
            torso.position = root.position + Up * Mathf.Lerp(hip, .21f, crouch)
                + Right * (profile.SideShift * sway) + Forward * (.065f * crouch);
            float lean = 6 + weight * 5 + breath * 130;
            torso.rotation = basis * Quaternion.Euler(Mathf.Lerp(lean, 64, crouch),
                sway * 2.5f, profile.ShoulderRoll * swing);
            head.rotation = basis * Quaternion.Euler(2 + 23 * crouch + 1.8f * sway,
                -sway * 2, 2 * Mathf.Sin(Time.time * 1.9f) + swing * 2);
            // Keep the hem on the hips while the shoulders fold over the knees.
            skirt.rotation = basis * Quaternion.Euler(6 * weight, 0, 0) * skirt.localRotation;

            Foot(rightLeg, 1, cycle, crouch);
            Foot(leftLeg, -1, Mathf.Repeat(cycle + .5f, 1), crouch);
            Vector3 free = RestHand(-1);
            Vector3 balance = leftArm.Start - Right * .16f - Forward * .19f - Up * .18f;
            leftArm.Solve(Vector3.Lerp(free, balance, crouch), -Right * .55f - Forward, basis);
        }

        private void Foot(Limb leg, int side, float t, float crouch)
        {
            // The stance foot moves backwards exactly one step in local space.
            // Swing the other boot in an arc with a small toe-off and heel strike.
            float airborne = Mathf.Clamp01(t * 2 - 1);
            float arc = Mathf.Sin(Mathf.PI * airborne) * weight;
            float reach = t < .5f ? .5f - 2 * t : Mathf.SmoothStep(-.5f, .5f, airborne);
            Vector3 ahead = Vector3.Lerp(Forward, travel * (Vector3.Dot(Forward, travel) < -.15f ? -1 : 1),
                weight * .42f).normalized;
            Vector3 foot = root.position + Right * (side * (.077f + .043f * crouch + .018f * arc))
                + travel * (reach * profile.StepLength * weight)
                + Up * (.06f + .116f * arc) + Forward * (side * .033f * crouch);
            Vector3 knee = ahead + Right * (side * (.18f + .52f * crouch));
            Quaternion shoe = Quaternion.LookRotation(ahead, Up) * Dungeon3D.Upright
                * Quaternion.Euler(arc * (34 - airborne * 55), 0, side * 6);
            leg.Solve(foot, knee, shoe);
        }

        private Vector3 RestHand(int side)
        {
            Vector3 shoulder = side > 0 ? rightArm.Start : leftArm.Start;
            return shoulder + Right * (side * .072f) - Up * (.322f - .046f * swing * swing)
                + Forward * .044f - travel * (side * swing * profile.HandSwing * 2.6f);
        }

        internal void Reach(Vector3 grip, float amount)
        {
            rightArm.Solve(Vector3.Lerp(RestHand(1), grip, amount),
                Right * .7f - Forward * .64f - Up, basis);
        }

        internal Vector3 CarryGrip(float probe)
        {
            return rightArm.Start + Right * .093f + Forward * (.205f + probe * .072f)
                - travel * (swing * .064f * (1 - probe)) - Up * (.119f + probe * .071f - .023f * lift);
        }

        internal Vector3 RestTip()
        {
            // The staff leads the opposite boot. Lift the ferrule on the return swing.
            float clearance = .008f + .092f * weight * Mathf.Max(0, Mathf.Sin(cycle * Mathf.PI * 2));
            Vector3 tip = Hand + Forward * .082f + Right * .036f - travel * (.134f * swing);
            tip.z = -clearance;
            return tip;
        }

        internal void OrientFingers(Vector3 axis, float grip)
        {
            rightArm.End.rotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(Up, -axis), grip) * basis;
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
