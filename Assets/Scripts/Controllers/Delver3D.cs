using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OsrDungeon
{
    /// <summary>Drives the candle bearer without changing the XY interaction or collision rig.</summary>
    [DefaultExecutionOrder(120)]
    [RequireComponent(typeof(DelverAim), typeof(DelverHands), typeof(Rigidbody2D))]
    public sealed class Delver3D : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private Light2D flame;
        [SerializeField] private SpriteRenderer carriedPole;
        [SerializeField] private DelverProfile profile;

        private static readonly int Lantern = Shader.PropertyToID("_CryptLantern");
        private static readonly int CarriedFlame = Shader.PropertyToID("_CarriedFlame");
        private static readonly Vector3 Up = Vector3.back;
        private const float PickupSeconds = .79f;
        private DelverHands hands;
        private DelverAim aim;
        private DelverRig rig;
        private Vector3 floorGrip, probePoint;
        private float angle, pickupAngle;
        private float pickup = 1, gripOffset, strike = 1;
        private Light glow;
        private Transform wick;
        private Vector3 socket, releaseOffset;

        private void Start()
        {
            hands = GetComponent<DelverHands>();
            aim = GetComponent<DelverAim>();
            angle = Vector2.SignedAngle(Vector2.up, aim.Facing);
            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>(true))
                sprite.forceRenderingOff = true;

            rig = new DelverRig(Instantiate(model, transform, false), profile);
            hands.PolePickedUp += BeginPickup;
            hands.PoleProbed += BeginProbe;
            socket = rig.Candle.localPosition;
            wick = rig.Candle.Find("Flame");
            // Exclude the brim immediately below the wick from the point shadow.
            rig.Candle.parent.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            rig.Staff.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            rig.Candle.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            wick.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            glow = new GameObject("Lantern light").AddComponent<Light>();
            glow.transform.SetParent(rig.Candle, false);
            glow.type = LightType.Point;
            glow.shadows = LightShadows.Soft;
            glow.shadowNearPlane = .05f;
            glow.shadowBias = .025f;
            glow.shadowNormalBias = .12f;
            glow.color = new Color(1f, .72f, .39f);
        }

        private void OnDestroy()
        {
            if (hands == null) return;
            hands.PolePickedUp -= BeginPickup;
            hands.PoleProbed -= BeginProbe;
        }

        private Vector3 FloorCentre => hands.LoosePole.position + Up * .027f;

        private void BeginPickup()
        {
            // Aim the right shoulder at a reachable point, keeping clear of both caps.
            Vector3 shaft = hands.LoosePole.right;
            gripOffset = Mathf.Clamp(Vector3.Dot(transform.position - FloorCentre, shaft), -.32f, .32f);
            floorGrip = FloorCentre + shaft * gripOffset;
            Vector3 to = Vector3.ProjectOnPlane(floorGrip - transform.position, Up);
            pickupAngle = to.magnitude < .1f ? angle : Vector2.SignedAngle(Vector2.up, to) + 23;
            pickup = 0;
        }

        private void BeginProbe(Vector2 contact)
        {
            probePoint = (Vector3)contact + Up * .022f;
            strike = 0;
            pickup = 1;
        }

        private static float Ease(float a, float b, float t)
            => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!hands.HoldsPole) pickup = 1;
            pickup = Mathf.Min(1, pickup + dt / PickupSeconds);
            strike = Mathf.Min(1, strike + dt / .38f);
            float down = Ease(.04f, .45f, pickup);
            float rise = Ease(.50f, .96f, pickup);
            float reach = Ease(.13f, .47f, pickup);
            float gaze = Mathf.LerpAngle(Vector2.SignedAngle(Vector2.up, aim.Facing),
                pickupAngle, Ease(0, .34f, pickup) * (1 - rise));
            angle = Mathf.MoveTowardsAngle(angle, gaze, dt * 740);
            rig.Step(Quaternion.AngleAxis(angle, Vector3.forward) * Vector3.up, down * (1 - rise), dt);
            PoseStaff(reach, rise);
            PoseCandle();
        }

        private void PoseStaff(float reach, float rise)
        {
            Vector3 floorAxis = hands.LoosePole.right;
            if (!hands.HoldsPole)
            {
                rig.Reach(Vector3.zero, 0);
                PlaceStaff(FloorCentre, floorAxis, 1);
                return;
            }

            // Keep the shaft on the floor until the fingers close. Slide it the
            // last few centimetres when picking up at the edge of interaction range.
            Vector3 near = transform.position + rig.Forward * .36f + rig.Right * .15f + Up * .027f;
            Vector3 contact = near + Vector3.ClampMagnitude(floorGrip - near, .065f);
            Vector3 grasp = Vector3.Lerp(floorGrip, contact, reach);
            float jab = Ease(0, .32f, strike) * (1 - Ease(.53f, 1, strike));
            Vector3 tip = carriedPole.transform.TransformPoint(Vector3.right * (carriedPole.size.x * .5f));
            tip.z = -.025f;
            float probe = Mathf.Max(jab, Ease(.88f, 1.65f, Vector2.Distance(transform.position, tip)));
            tip = Vector3.Lerp(tip, probePoint, jab);
            Vector3 carry = rig.CarryGrip(probe);
            Vector3 target = Vector3.Lerp(grasp, carry, rise)
                + Up * (.075f * Mathf.Sin(Mathf.PI * rise));
            rig.Reach(target, reach);

            Vector3 hand = rise > 0 ? rig.Hand : grasp;
            Vector3 toTip = Vector3.Lerp(rig.RestTip(), tip, probe) - hand;
            float distance = toTip.magnitude;
            float length = Mathf.Max(1.13f, distance + .17f);
            // Pivot about the hand while lifting, keeping the ferrule clear of the floor.
            float rotate = Ease(.08f, 1, rise);
            Vector3 axis = Vector3.Slerp(floorAxis, toTip.normalized, rotate);
            float hold = Mathf.Lerp(.5f + gripOffset, length - distance, rise);
            length = Mathf.Lerp(1, length, rise);
            float drop = Mathf.Max(.001f, -hand.z - .008f);
            if (axis.z * (length - hold) > drop)
            {
                axis.z = drop / (length - hold);
                Vector3 flat = Vector3.ProjectOnPlane(axis, Up).normalized;
                axis = flat * Mathf.Sqrt(1 - axis.z * axis.z) - Up * axis.z;
            }
            rig.OrientFingers(axis, reach);
            PlaceStaff(hand + axis * (length * .5f - hold), axis, length);
        }

        private void PlaceStaff(Vector3 centre, Vector3 axis, float length)
        {
            rig.Staff.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.right, axis));
            rig.Staff.localScale = new Vector3(length, 1, 1);
        }

        private void PoseCandle()
        {
            Transform candle = rig.Candle;
            if (hands.HoldsLantern)
            {
                candle.SetLocalPositionAndRotation(socket, Quaternion.identity);
                releaseOffset = candle.position - (Vector3)hands.LanternPosition;
            }
            else
            {
                Vector3 position = hands.LanternPosition;
                if (hands.LanternInFlight)
                {
                    // Convert the sprite arc to real height and launch from the brim.
                    position += (Up - Vector3.up) * hands.FlightHeight
                        + releaseOffset * (1 - hands.FlightProgress);
                }
                candle.SetPositionAndRotation(position, Quaternion.AngleAxis(180, Vector3.up));
            }

            glow.enabled = flame.isActiveAndEnabled;
            wick.gameObject.SetActive(glow.enabled);
            float flicker = Mathf.PerlinNoise(Time.time * 8, .37f) - .5f;
            wick.localScale = new Vector3(1, 1, 1 + .55f * flicker);
            wick.rotation = Quaternion.AngleAxis(21 * flicker, Vector3.right) * Quaternion.AngleAxis(180, Vector3.up);
            Vector3 light = wick.position + Up * .037f;
            glow.transform.position = light;
            glow.range = flame.pointLightOuterRadius;
            glow.intensity = flame.intensity * 1.5f;
            float power = glow.enabled ? flame.intensity : 0;
            Shader.SetGlobalVector(Lantern, new Vector4(light.x, light.y, light.z, power));
            Shader.SetGlobalFloat(CarriedFlame, hands.HoldsLantern ? power : 0);
        }
    }
}
