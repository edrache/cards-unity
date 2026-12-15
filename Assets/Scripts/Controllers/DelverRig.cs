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
        private readonly Delver3D.MotionSettings motion;
        private Vector3 previous, travel, momentum;
        private Vector3? leftPlant, rightPlant;
        private float idleClock;
        private float cycle, weight, swing, drape, drapeSpeed;
        private Vector3 carry, carryAxis;
        private Quaternion basis;

        internal Vector3 Forward => -root.up;
        internal Vector3 Right => root.right;
        internal Transform Candle { get; }
        internal Transform Staff { get; }

        internal DelverRig(Transform avatar, DelverProfile tuning, Delver3D.MotionSettings settings)
        {
            root = avatar;
            profile = tuning;
            motion = settings;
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

        // Drive the soles, cloth and contact sounds from the same travelled distance.
        internal bool Step(Vector3 facing, float crouch, float probe, float anticipation, float dt)
        {
            Vector3 delta = root.position - previous;
            previous = root.position;
            float distance = delta.magnitude;
            if (distance > profile.StepLength * 2)
            {
                distance = weight = 0;
                momentum = Vector3.zero;
                hasPose = false;
            }
            float oldCycle = cycle;
            if (distance > .00001f)
            {
                cycle = Mathf.Repeat(cycle + distance / (2 * profile.StepLength), 1);
                travel = delta / distance;
            }
            float speed = distance / Mathf.Max(.0001f, dt);
            float target = Mathf.Clamp01(speed / .62f);
            weight = Mathf.MoveTowards(weight, target, dt * profile.SwayResponse);
            momentum = Vector3.Lerp(momentum, travel * target, 1 - Mathf.Exp(-8 * dt));
            float phase = cycle * 2 * Mathf.PI;
            swing = Mathf.Cos(phase) * weight;
            float sway = Mathf.Sin(phase - .23f) * weight * motion.weightShift;
            float caution = motion.caution;
            idleClock += dt * motion.idleTempo;
            idle.normalizedTime = Mathf.Repeat(idleClock * profile.BreathsPerSecond, 1);
            walk.normalizedTime = cycle;
            walk.weight = weight;
            idle.weight = 1 - weight;
            cloth.Sample();

            basis = Quaternion.LookRotation(facing, Up) * Dungeon3D.Upright;
            root.rotation = basis;
            float free = (1 - crouch) * (1 - probe);
            float rest = (1 - weight) * free;
            float t = Mathf.Repeat(idleClock, 11.7f);
            // The gaze finds something before the shoulders commit. Keep a little
            // independent motion between the long looks, even in mid-stride.
            float glance = motion.lookAround * free * (1 - .45f * weight)
                * (Beat(t, .55f, 1.16f, 2.03f, 2.94f) - .16f * Beat(t, 2.81f, 3.12f, 3.2f, 3.7f)
                - .81f * Beat(t, 4.93f, 5.68f, 6.43f, 7.24f) + .38f * Beat(t, 8.6f, 9.02f, 9.31f, 9.88f)
                + .10f * Mathf.Sin(idleClock * 2.4f));
            float shift = rest * motion.idleSway * (.58f * Mathf.Sin(idleClock * 1.52f - .64f)
                + .31f * Mathf.Sin(idleClock * 2.23f) + .21f * Mathf.Sin(idleClock * .83f));
            float rock = rest * motion.idleSway * Mathf.Sin(idleClock * 1.74f + .47f);
            float breath = Mathf.Sin(idle.normalizedTime * 2 * Mathf.PI) * free * (1 - .66f * weight);
            float ahead = Vector3.Dot(momentum, Forward);
            float side = Vector3.Dot(momentum, Right);
            float roll = Mathf.Sin(2 * phase - 1.23f) * weight;
            float hip = .85f - caution * (.068f + .044f * weight) - .023f * weight
                + profile.Breathing * breath - .016f * Mathf.Abs(shift)
                + profile.StepBob * (.58f - .35f * caution) * roll;
            float lean = 6 + motion.lean * (11 + 9 * weight + 7 * ahead) + 2.6f * rock
                + 1.55f * breath + 1.45f * roll + probe * 9 - anticipation * 6;
            float twist = -profile.ShoulderRoll * swing * motion.weightShift + shift * 7 + glance * 6 + probe * 30;
            torso.position = root.position + Up * Mathf.Lerp(hip, .36f, crouch)
                + (1 - crouch) * (Right * (profile.SideShift * 4.5f * sway + .053f * shift)
                    + Forward * (-.078f * motion.lean + .029f * rock + .042f * probe - .04f * anticipation)
                    + momentum * .041f) - Forward * (.085f * crouch);
            torso.rotation = basis * Quaternion.Euler(Mathf.Lerp(lean, 67, crouch),
                (sway * 3.3f + shift * 4 + side * 8 * motion.lean) * (1 - crouch), twist * (1 - crouch));
            head.rotation = basis * Quaternion.Euler(3 + 29 * crouch + 10 * probe + 4 * caution * free
                - 7 * Mathf.Abs(glance) + .8f * roll + 1.5f * breath + rock,
                -sway * 1.5f + 5 * glance - 2 * shift, 34 * glance + swing * 2 - side * 11 * free);
            skirt.rotation = basis * Quaternion.Euler(7 * weight + 4 * caution, 0, 0) * skirt.localRotation;

            if (dt > 0)
                drape = Mathf.SmoothDamp(drape, 22f * crouch + 9f * probe + 8 * motion.lean * weight,
                    ref drapeSpeed, .16f, Mathf.Infinity, dt);
            capeLeft.localRotation *= Quaternion.Euler(-drape, 0, 0);
            capeRight.localRotation *= Quaternion.Euler(-drape * .86f, 0, 0);

            Foot(rightLeg, 1, cycle, crouch, ref rightPlant);
            Foot(leftLeg, -1, Mathf.Repeat(cycle + .5f, 1), crouch, ref leftPlant);
            carry = root.position + Right * (.025f + shift * .06f + .046f * sway) + momentum * .048f
                + Forward * (.434f + probe * .015f + .036f * rock + weight * .038f)
                + Up * (1.084f - .088f * caution + .021f * breath + .049f * shift + .014f * roll
                    - .041f * weight + .067f * anticipation);
            carryAxis = (-Right * .78f + Forward * (.38f + shift * .13f + swing * .08f + glance * .07f)
                - Up * (.56f + .083f * shift + .069f * sway)).normalized;
            return speed > .18f && (oldCycle < .5f) != (cycle < .5f);
        }

        internal static float Beat(float t, float start, float peak, float hold, float end)
            => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, peak, t))
                * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(hold, end, t));

        private void Foot(Limb leg, int side, float t, float crouch, ref Vector3? plant)
        {
            float airborne = Mathf.Clamp01(t * 2 - 1);
            float arc = Mathf.Sin(Mathf.PI * airborne) * weight * motion.footLift;
            float reach = t < .5f ? .5f - 2 * t : Mathf.SmoothStep(-.5f, .5f, airborne);
            // Turn the toes partway into a sidestep without flipping the knees
            // when the delver changes from strafing to backing away.
            Vector3 ahead = (Forward + Vector3.ProjectOnPlane(momentum, Forward) * .68f).normalized;
            float lift = (.103f - .054f * motion.caution) * arc;
            Vector3 foot = root.position + Right * (side * (.11f + .063f * crouch + .024f * arc))
                + travel * (reach * profile.StepLength * weight) + Up * (.089f + lift)
                + Forward * (side * (.071f * (1 - weight) + .032f * crouch));
            // Lock the stance foot in world space. Release the lock gradually
            // on a sharp turn, a stop or a reach down to the floor.
            if (t >= .5f || weight < .98f || crouch > .01f)
                plant = null;
            else
            {
                if (plant.HasValue)
                    foot += Vector3.ClampMagnitude(plant.Value - foot, .084f);
                plant = foot;
            }
            Vector3 knee = ahead + Right * (side * (.16f + .62f * crouch));
            Quaternion shoe = Quaternion.LookRotation(ahead, Up) * Dungeon3D.Upright
                * Quaternion.Euler(arc * (21 - airborne * 34), 0, side * 7);
            leg.Solve(foot, knee, shoe);
        }

        private Vector3 RestHand(int side)
        {
            Vector3 shoulder = side > 0 ? rightArm.Start : leftArm.Start;
            return shoulder + Right * (side * .105f) - Up * (.59f - motion.caution * .089f - .045f * swing * swing)
                + Forward * (.064f + .125f * motion.caution) - momentum * (side * swing * profile.HandSwing * 2.83f);
        }

        internal void FreeHands()
        {
            hasPose = false;
            rightArm.Solve(RestHand(1), Right * .65f - Forward, basis);
            leftArm.Solve(RestHand(-1), -Right * .65f - Forward, basis);
        }

        private struct PolePose
        {
            public Vector3 pivot, axis;
            public float front;

            public PolePose(Vector3 pivot, Vector3 axis, float front)
            {
                this.pivot = pivot;
                this.axis = axis.normalized;
                this.front = front;
            }

            public float Difference(PolePose other)
                => (axis - other.axis).sqrMagnitude + 3 * (pivot - other.pivot).sqrMagnitude
                    + .65f * (front - other.front) * (front - other.front);
        }

        private PolePose lastPose;
        private bool hasPose;

        // Both grip points must be reachable on the same rigid shaft.
        private void FitArms(ref PolePose pose, float span, float reserve = 0)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 grip = pose.axis * span;
                Vector3 before = pose.pivot;
                pose.pivot = rightArm.Clamp(pose.pivot - grip, reserve) + grip;
                pose.pivot = leftArm.Clamp(pose.pivot + grip, reserve) - grip;
                if ((before - pose.pivot).sqrMagnitude < 1e-10f) break;
            }
        }

        internal void Hold(Vector3 grasp, Vector3 floorAxis, float offset, float reach, float rise,
            float probe, Vector3 tip, float length, PoleClearance space, float dt)
        {
            space.Gather(root.position, length + 1);
            Vector3 pivot = Vector3.Lerp(grasp, carry, rise)
                + Up * (.117f * Mathf.Sin(Mathf.PI * rise));
            Vector3 axis = Vector3.Slerp(floorAxis, carryAxis, Mathf.SmoothStep(0, 1, rise));
            Vector3 brace = Right * .365f + Forward * .426f + Up * 1.16f;
            pivot = Vector3.Lerp(pivot, root.position + brace, probe);
            if (probe > 0) tip = space.Surface(pivot, tip);
            axis = Vector3.Slerp(axis, (tip - pivot).normalized, probe);
            float span = Mathf.Lerp(.187f, .148f, probe);
            PolePose pose = new(pivot, axis, length * .5f - offset * (1 - rise));
            if (reach >= 1)
            {
                FitArms(ref pose, span);
                if (probe >= .999f)
                {
                    pose.axis = (tip - pose.pivot).normalized;
                    FitArms(ref pose, span);
                    tip = space.Surface(pose.pivot, tip);
                    pose.axis = (tip - pose.pivot).normalized;
                }
            }
            pose.front = Mathf.Lerp(pose.front, (tip - pose.pivot).magnitude, probe);
            pose.front = Mathf.Clamp(pose.front, span + .04f, length - span - .04f);
            pose = AvoidObstacles(space, pose, span, length, reach, rise, probe, dt);
            lastPose = pose;
            hasPose = true;
            Vector3 centre = pose.pivot + pose.axis * (pose.front - length * .5f);
            Staff.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.right, pose.axis));
            Quaternion grip = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(Up, -pose.axis), reach) * basis;
            rightArm.Solve(Vector3.Lerp(RestHand(1), pose.pivot - span * pose.axis, reach), Right * .85f - Forward * .66f - Up, basis);
            leftArm.Solve(Vector3.Lerp(RestHand(-1), pose.pivot + span * pose.axis, reach), -Right * .85f - Forward * .66f - Up, basis);
            leftArm.End.rotation = rightArm.End.rotation = grip;
        }

        private PolePose AvoidObstacles(PoleClearance space, PolePose desired, float span, float length,
            float reach, float rise, float probe, float dt)
        {
            float grip = span + .04f;
            float passage = space.Passage(root.position, out Vector3 centre, out Vector3 normal);
            if (passage > 0)
            {
                // Pick the end already pointing into the opening. Keep this sign
                // through a turn so the shaft never spins across the doorposts.
                if (Vector3.Dot(hasPose ? lastPose.axis : desired.axis, normal) < 0) normal = -normal;
                Vector3 along = (normal - Up * .43f).normalized;
                Vector3 side = Vector3.Cross(normal, Up);
                float lateral = Vector3.Dot(desired.pivot - root.position, side)
                    + .28f * Vector3.Dot(Right, side);
                Vector3 through = Vector3.Lerp(root.position, centre, .62f)
                    + side * Mathf.Clamp(lateral, -.26f, .26f)
                    + normal * Vector3.Dot(desired.pivot - centre, normal) + Up * .99f;
                // Keep both hands inside the opening when looking across a
                // jamb. Only release the guide for a probe through the frame.
                float throughAim = Mathf.InverseLerp(.5f, .8f, Vector3.Dot(desired.axis, normal));
                float align = passage * rise * (1 - probe * throughAim);
                desired.front = Mathf.Lerp(desired.front, length * .5f, align);
                desired.axis = Vector3.Slerp(desired.axis, along, align);
                desired.pivot = Vector3.Lerp(desired.pivot, through, align);
                FitArms(ref desired, span);
            }

            PolePose best = desired;
            float bestCost = float.PositiveInfinity;
            Vector3 preview = momentum * (.18f * rise * (1 - probe));
            void TryPose(PolePose candidate)
            {
                if (reach >= 1) FitArms(ref candidate, span);
                if (!space.Fit(candidate.pivot, candidate.axis, length, grip, ref candidate.front)) return;
                float cost = candidate.Difference(desired);
                if (passage > 0)
                {
                    float across = Vector3.Dot(candidate.pivot - centre, Vector3.Cross(normal, Up));
                    cost += passage * (1 - Mathf.Abs(Vector3.Dot(candidate.axis, normal)) + across * across);
                }
                if (hasPose) cost += .32f * candidate.Difference(lastPose);
                if (cost >= bestCost) return;
                // Bias towards poses that also fit a short step ahead.
                float future = candidate.front;
                if (preview.sqrMagnitude > .0001f)
                {
                    if (!space.Fit(candidate.pivot + preview, candidate.axis, length, grip, ref future))
                        cost += .32f;
                    else
                        cost += .42f * Mathf.Abs(candidate.front - future);
                }
                if (cost >= bestCost) return;
                best = candidate;
                bestCost = cost;
            }

            TryPose(desired);
            float maxTurn = Mathf.Lerp(4.2f, 8f, probe) * dt;
            if (probe >= .999f && bestCost < float.PositiveInfinity && Mathf.Abs(best.front - desired.front) < .001f
                && (!hasPose || (Vector3.Dot(lastPose.axis, best.axis) >= Mathf.Cos(maxTurn)
                    && Mathf.Abs(lastPose.front - best.front) < 9 * dt
                    && Vector3.Distance(lastPose.pivot, best.pivot) < 7 * dt)))
                return best;
            if (bestCost > .012f)
            {
                if (hasPose)
                {
                    TryPose(new PolePose(desired.pivot, lastPose.axis, desired.front));
                    TryPose(new PolePose(Vector3.Lerp(lastPose.pivot, desired.pivot, .42f),
                        Vector3.Slerp(lastPose.axis, desired.axis, .19f), desired.front));
                }
                // Pass over low clutter with a small wrist or elbow lift first.
                Vector3 horizontal = Vector3.ProjectOnPlane(desired.axis, Up).normalized;
                if (horizontal.sqrMagnitude < .5f) horizontal = Forward;
                for (int i = 1; rise > 0 && i <= 3; i++)
                {
                    Vector3 lift = Up * (.065f * i);
                    Vector3 flatter = Vector3.RotateTowards(desired.axis, horizontal, .105f * i, 0);
                    TryPose(new PolePose(desired.pivot + lift, desired.axis, desired.front));
                    TryPose(new PolePose(desired.pivot + lift * .5f, flatter, desired.front));
                }
                // Sweep the ferrule down and around the body. Prefer a small
                // regrip or a pitch change over turning the pole end for end.
                Vector3 chest = (leftArm.Start + rightArm.Start) * .5f;
                Vector3 close = chest + Forward * .145f - Up * .22f;
                for (int i = -4; i <= 4; i++)
                {
                    Vector3 direction = Quaternion.AngleAxis(i * 22.5f, Up) * horizontal;
                    Vector3 slant = direction * .8f - Up * .6f;
                    Vector3 raised = (direction - Up * 2.06f).normalized;
                    TryPose(new PolePose(desired.pivot, slant, desired.front));
                    TryPose(new PolePose(desired.pivot, raised, desired.front));
                    TryPose(new PolePose(close, slant, desired.front));
                    TryPose(new PolePose(close, raised, desired.front));
                }
                TryPose(new PolePose(close, -Up, desired.front));
                Vector3 tucked = root.position + Up * 1.04f;
                TryPose(new PolePose(tucked + Right * .25f, -Up, desired.front));
                TryPose(new PolePose(tucked - Right * .25f, -Up, desired.front));
                if (float.IsPositiveInfinity(bestCost))
                    TryPose(new PolePose(tucked, -Up, desired.front));
                if (passage > 0)
                {
                    // A last resort under the lintel when turning at a jamb.
                    Vector3 middle = centre + Up * 1.04f;
                    TryPose(new PolePose(middle, normal, length * .5f));
                    TryPose(new PolePose(middle, -normal, length * .5f));
                }
            }

            if (!hasPose || rise < 1) return best;
            return EasePole(space, best, span, length, maxTurn, probe, dt);
        }

        private PolePose EasePole(PoleClearance space, PolePose best, float span, float length, float maxTurn, float probe, float dt)
        {
            // The straight path between two valid poses can hit a corner.
            // Compare short, checked moves, including a change of pitch before
            // turning. Penalise a sudden slide through the hands at a jamb.
            float grip = span + .04f;
            float blend = 1 - Mathf.Exp(-(12 + 19 * probe) * dt);
            Vector3 axis = Vector3.RotateTowards(lastPose.axis,
                Vector3.Slerp(lastPose.axis, best.axis, blend), maxTurn, 0);
            Vector3 pivot = Vector3.Lerp(lastPose.pivot, best.pivot, blend);
            float slide = Mathf.MoveTowards(lastPose.front, Mathf.Lerp(lastPose.front, best.front, blend),
                Mathf.Lerp(3, 7, probe) * dt);
            PolePose result = best;
            float least = float.PositiveInfinity;
            void Move(Vector3 position, Vector3 direction, float reserve = .075f)
            {
                PolePose pose = new(position, direction, slide);
                // Keep elbow room to absorb the next turn before reaching
                // full extension. Probe contact can still use the full reach.
                FitArms(ref pose, span, reserve);
                if (!space.Fit(pose.pivot, pose.axis, length, grip, ref pose.front)) return;
                float slip = pose.front - slide;
                float cost = (pose.pivot - pivot).sqrMagnitude * 3 + (pose.axis - axis).sqrMagnitude
                    + slip * slip * 2 + pose.Difference(best) * .14f;
                if (cost >= least) return;
                least = cost;
                result = pose;
            }

            Move(pivot, axis);
            if (least > .005f)
            {
                Move(Vector3.Lerp(pivot, best.pivot, .33f), axis);
                Move(pivot, Vector3.Slerp(lastPose.axis, axis, .5f));
                Move(pivot, Vector3.RotateTowards(lastPose.axis, -Up, maxTurn, 0));
                Move(pivot + Up * .075f, axis);
                Move(best.pivot, axis);
            }
            if (float.IsPositiveInfinity(least) || Mathf.Abs(result.front - slide) > .20f)
            {
                // A corner can block every point along the direct hand path.
                // Search a ring perpendicular to the shaft, keeping the previous
                // grip within reach while the torso turns around it.
                Vector3 tangent = Vector3.Cross(lastPose.axis, Up);
                if (tangent.sqrMagnitude < .001f) tangent = Vector3.Cross(lastPose.axis, Right);
                tangent.Normalize();
                Vector3 raised = Vector3.RotateTowards(lastPose.axis, -Up, maxTurn, 0);
                Move(pivot, lastPose.axis, 0);
                Move(lastPose.pivot, axis);
                Move(lastPose.pivot, raised);
                Move(best.pivot, raised);
                Move(root.position + Up * 1.15f, raised);
                Move(lastPose.pivot, lastPose.axis, 0);
                float cos = Mathf.Cos(maxTurn), sin = Mathf.Sin(maxTurn);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 radial = Quaternion.AngleAxis(i * 45, lastPose.axis) * tangent;
                    Vector3 alternative = lastPose.axis * cos + radial * sin;
                    Vector3 shifted = lastPose.pivot + radial * .085f;
                    Move(shifted, axis);
                    Move(shifted, raised);
                    Move(pivot, alternative);
                    Move(lastPose.pivot, alternative, 0);
                    Move(shifted, alternative, 0);
                    Move(shifted, lastPose.axis, 0);
                    Move(pivot + radial * .19f, alternative);
                    Move(best.pivot + radial * .19f, alternative);
                }
            }
            return result;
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

            internal Vector3 Clamp(Vector3 point, float reserve)
                => Start + Vector3.ClampMagnitude(point - Start, a + b - .004f - reserve);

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
