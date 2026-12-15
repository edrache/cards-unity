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

        [System.Serializable]
        public sealed class MotionSettings
        {
            [Tooltip("Fraction of profile move speed. The default gives about 2.4 steps per second.")]
            [Range(.2f, 1)] public float pace = .38f;
            [Tooltip("Bend the knees, lower the hands and soften foot contact.")]
            [Range(0, 1)] public float caution = .82f;
            [Tooltip("Forward hunch and lean into the direction of travel.")]
            [Range(0, 1)] public float lean = .74f;
            [Range(0, 1.5f)] public float weightShift = .92f;
            [Range(0, 1.5f)] public float footLift = .78f;
            [Range(0, 1.5f)] public float lookAround = .85f;
            [Range(0, 1.5f)] public float idleSway = .88f;
            [Range(.25f, 2)] public float idleTempo = .92f;
        }

        [SerializeField] private MotionSettings motion = new();
        public MotionSettings Motion => motion;
        internal PoleClearance Clearance { get; } = new();
        private DelverGait gait;

        private static readonly int Lantern = Shader.PropertyToID("_CryptLantern");
        private static readonly int CarriedFlame = Shader.PropertyToID("_CarriedFlame");
        private static readonly Vector3 Up = Vector3.back;
        private const float PickupSeconds = 1.06f;
        private const float StaffLength = 10 * .3048f;
        private DelverHands hands;
        private DelverAim aim;
        private DelverRig rig;
        private Vector3 floorGrip, floorAxis, probePoint;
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

            gait = GetComponent<DelverGait>();
            rig = new DelverRig(Instantiate(model, transform, false), profile, motion);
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
            // Approach perpendicular to the shaft, whichever side the player is on.
            floorAxis = hands.LoosePole.right;
            Vector3 normal = Vector3.Cross(Up, floorAxis);
            if (Vector3.Dot(normal, FloorCentre - transform.position) < 0)
            {
                normal = -normal;
                floorAxis = -floorAxis;
            }
            gripOffset = Mathf.Clamp(Vector3.Dot(transform.position - FloorCentre, floorAxis), -1.27f, 1.27f);
            floorGrip = FloorCentre + floorAxis * gripOffset;
            pickupAngle = Vector2.SignedAngle(Vector2.up, normal);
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
            strike = Mathf.Min(1, strike + dt / .52f);
            float down = Ease(.085f, .445f, pickup);
            float rise = Ease(.49f, .94f, pickup);
            float reach = Ease(.2f, .455f, pickup);
            float windup = DelverRig.Beat(pickup, 0, .082f, .09f, .23f)
                + DelverRig.Beat(strike, 0, .15f, .17f, .34f);
            float jab = DelverRig.Beat(strike, .13f, .39f, .58f, 1);
            Vector3 tip = carriedPole.transform.TransformPoint(Vector3.right * (carriedPole.size.x * .5f));
            tip.z = -.025f;
            float aimWeight = Ease(1.05f, 1.86f, Vector2.Distance(transform.position, tip));
            float probe = hands.HoldsPole ? Mathf.Max(jab, aimWeight) * rise : 0;
            float gaze = Mathf.LerpAngle(Vector2.SignedAngle(Vector2.up, aim.Facing),
                pickupAngle, Ease(0, .34f, pickup) * (1 - rise));
            if (jab > 0)
                gaze = Mathf.LerpAngle(gaze, Vector2.SignedAngle(Vector2.up, probePoint - transform.position), jab);
            angle = Mathf.MoveTowardsAngle(angle, gaze, dt * 740);
            if (rig.Step(Quaternion.AngleAxis(angle, Vector3.forward) * Vector3.up,
                down * (1 - rise), probe, windup, dt) && gait && gait.isActiveAndEnabled)
                gait.PlayFootstep(1 - .66f * motion.caution);
            if (hands.HoldsPole)
            {
                Vector3 near = transform.position + rig.Forward * .42f + Up * .027f;
                Vector3 contact = near + Vector3.ClampMagnitude(floorGrip - near, .065f);
                rig.Hold(Vector3.Lerp(floorGrip, contact, reach), floorAxis, gripOffset,
                    reach, rise, probe, Vector3.Lerp(tip, probePoint, jab), StaffLength, Clearance, dt);
            }
            else
            {
                rig.FreeHands();
                rig.Staff.SetPositionAndRotation(FloorCentre, hands.LoosePole.rotation);
            }
            PoseCandle();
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
            glow.intensity = flame.intensity * (hands.HoldsLantern ? 2.45f : 1.5f);
            float power = glow.enabled ? flame.intensity : 0;
            Shader.SetGlobalVector(Lantern, new Vector4(light.x, light.y, light.z, power));
            Shader.SetGlobalFloat(CarriedFlame, hands.HoldsLantern ? power : 0);
        }
    }
}
