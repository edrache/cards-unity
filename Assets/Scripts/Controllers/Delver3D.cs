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
        [SerializeField] private Shader silhouette;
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

        [System.Serializable]
        public sealed class BodySettings
        {
            [Tooltip("Uniform size of the traveller. The tool, movement collider and lamp keep their world dimensions.")]
            [Range(.7f, 1.1f)] public float bodyScale = .81f;
            [Range(.75f, 1.25f)] public float legLength = 1;
            [Range(.75f, 1.25f)] public float torsoLength = 1;
            [Range(.75f, 1.25f)] public float armLength = 1;
            [Range(.7f, 1.4f)] public float legThickness = 1;
            [Range(.7f, 1.4f)] public float torsoThickness = 1;
            [Range(.7f, 1.4f)] public float armThickness = 1;
            [Range(.7f, 1.4f)] public float headSize = 1;

            internal float GripHeightOffset => .7f * (legLength - 1) + .5f * (torsoLength - 1);

            internal void Randomize()
            {
                bodyScale = Mathf.Clamp(bodyScale * Random.Range(.9f, 1.1f), .7f, 1.1f);
                legLength = Mathf.Clamp(legLength * Random.Range(.88f, 1.12f), .75f, 1.25f);
                torsoLength = Mathf.Clamp(torsoLength * Random.Range(.88f, 1.12f), .75f, 1.25f);
                armLength = Mathf.Clamp(armLength * Random.Range(.88f, 1.12f), .75f, 1.25f);
                headSize = Mathf.Clamp(headSize * Random.Range(.88f, 1.12f), .7f, 1.4f);

                // Keep the limbs in proportion to the torso, with some individual variation.
                float build = Random.Range(.85f, 1.15f);
                torsoThickness = Mathf.Clamp(torsoThickness * build, .7f, 1.4f);
                legThickness = Mathf.Clamp(legThickness * build * Random.Range(.96f, 1.04f), .7f, 1.4f);
                armThickness = Mathf.Clamp(armThickness * build * Random.Range(.96f, 1.04f), .7f, 1.4f);
            }
        }

        [SerializeField] private BodySettings proportions = new();
        public BodySettings Proportions => proportions;
        [SerializeField] private MotionSettings motion = new();
        public MotionSettings Motion => motion;
        internal PoleClearance Clearance { get; } = new();
        private DelverGait gait;

        private static readonly int Lantern = Shader.PropertyToID("_CryptLantern");
        private static readonly int FlameRadius = Shader.PropertyToID("_FlameRadius");
        private static readonly int CarriedFlame = Shader.PropertyToID("_CarriedFlame");
        private static readonly Vector3 Up = Vector3.back;
        private const float PickupSeconds = 1.06f;
        internal float ArmReach => .58f * proportions.bodyScale * proportions.armLength;
        private DelverHands hands;
        private DelverAim aim;
        private DelverRig rig;
        private Vector3 floorGrip, floorAxis, probePoint;
        private bool reversePickup;
        private float angle, pickupAngle;
        private float pickup = 1, gripOffset, strike = 1, pressure;
        private Material fill, outline;
        private Light glow;
        private Transform wick;
        private Vector3 socket, releaseOffset;

        internal Transform FlameModel => model.Find("Body/Head/Candle/Flame");
        private DelverHold hold;
        private Transform avatar;

        private void Awake()
        {
            proportions.Randomize();
            TryGetComponent(out hold);
        }

        internal DelverAim.PoleContact AimPole(Ray cursor, out bool reaches)
        {
            Vector3 shoulder = transform.position + Up * ((1.14f + proportions.GripHeightOffset) * proportions.bodyScale);
            return Clearance.Contact(shoulder, cursor, hands.PoleLength, ArmReach, out reaches);
        }

        private void Start()
        {
            hands = GetComponent<DelverHands>();
            aim = GetComponent<DelverAim>();
            angle = Vector2.SignedAngle(Vector2.up, aim.Facing);
            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>(true))
                sprite.forceRenderingOff = true;

            gait = GetComponent<DelverGait>();
            avatar = Instantiate(model, transform, false);
            rig = new DelverRig(avatar, profile, motion, proportions);
            AddSilhouette(avatar.Find("Body"));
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
            glow.color = new Color(1f, .81f, .56f);
        }

        private void AddSilhouette(Transform body)
        {
            fill = new Material(silhouette) { color = new Color(.86f, .57f, .28f, .30f) };
            fill.SetFloat("_Width", 0);
            outline = new Material(silhouette) { renderQueue = fill.renderQueue + 1 };
            foreach (var part in body.GetComponentsInChildren<MeshRenderer>())
            {
                // A dropped light or tool must never reveal an unseen room.
                if (part.transform.IsChildOf(rig.Candle)) continue;
                part.sharedMaterials = new[] { part.sharedMaterial, fill, outline };
            }
        }

        private void OnDestroy()
        {
            Destroy(fill);
            Destroy(outline);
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
            reversePickup = Vector3.Dot(normal, FloorCentre - transform.position) < 0;
            if (reversePickup)
                normal = -normal;
            float limit = hands.PickupGripLimit;
            gripOffset = Mathf.Clamp(Vector3.Dot(transform.position - FloorCentre, floorAxis), -limit, limit);
            floorGrip = FloorCentre + floorAxis * gripOffset;
            pickupAngle = Vector2.SignedAngle(Vector2.up, normal);
            pickup = 0;
        }

        private void BeginProbe(Vector3 contact)
        {
            probePoint = contact;
            strike = 0;
            pickup = 1;
        }

        private static float Ease(float a, float b, float t)
            => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        private void LateUpdate()
        {
            if (hold) avatar.localPosition = Vector3.zero;
            float dt = Time.deltaTime;
            if (!hands.HoldsPole) pickup = 1;
            pickup = Mathf.Min(1, pickup + dt / PickupSeconds);
            strike = Mathf.Min(1, strike + dt / .28f);
            float down = Ease(.085f, .445f, pickup);
            float rise = Ease(.49f, .94f, pickup);
            float reach = Ease(.2f, .455f, pickup);
            float windup = DelverRig.Beat(pickup, 0, .082f, .09f, .23f);
            float jab = DelverRig.Beat(strike, 0, .23f, .32f, 1);
            pressure = Mathf.MoveTowards(pressure, aim.PressingPole ? 1 : 0, dt * 6);
            float push = Mathf.Max(jab, pressure * .8f);
            float probe = hands.HoldsPole ? rise : 0;
            Vector3 tip = aim.Contact.Position;
            if (!aim.HasPointer)
            {
                tip = carriedPole.transform.TransformPoint(Vector3.right * (carriedPole.size.x * .5f));
                tip = Vector3.Lerp(tip, probePoint, jab);
                tip.z = -.025f;
            }
            float gaze = Mathf.LerpAngle(Vector2.SignedAngle(Vector2.up, aim.Facing),
                pickupAngle, Ease(0, .34f, pickup) * (1 - rise));
            angle = Mathf.MoveTowardsAngle(angle, gaze, dt * (hands.HoldsPole ? 380 : 740));
            if (hold)
                down = Mathf.Max(down, Mathf.Max(hold.StumbleAmount * .63f, hold.Pose.Brace * .55f));
            if (rig.Step(Quaternion.AngleAxis(angle, Vector3.forward) * Vector3.up,
                down * (1 - rise), probe * (.38f + .62f * push), windup, dt) && gait && gait.isActiveAndEnabled)
                gait.PlayFootstep(1 - .66f * motion.caution);
            if (hands.HoldsPole)
            {
                bool canPlant = rig.Hold(floorGrip, floorAxis, gripOffset, reversePickup,
                    reach, rise, push, tip, hands.PoleLength, Clearance, dt);
                aim.CheckPolePose(canPlant, rig.Staff.position + rig.Staff.right * (hands.PoleLength * .5f));
            }
            else
            {
                rig.FreeHands();
                rig.Staff.SetPositionAndRotation(FloorCentre, hands.LoosePole.rotation);
            }
            if (hold && hold.IsDown)
            {
                var pose = hold.Pose;
                avatar.RotateAround(transform.position + Up * .24f, rig.Right, -86 * pose.Prone);
                if (!hands.HoldsPole)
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

            float flicker = Mathf.PerlinNoise(Time.time * 8, .37f) - .5f;
            wick.localScale = new Vector3(1, 1, 1 + .55f * flicker);
            wick.rotation = Quaternion.AngleAxis(21 * flicker, Vector3.right) * Quaternion.AngleAxis(180, Vector3.up);
            Vector3 light = wick.position + Up * .037f;
            if (hands.HoldsLantern)
            {
                Vector2 safe = aim.ConstrainLight(light);
                light = new Vector3(safe.x, safe.y, light.z);
            }
            glow.enabled = flame.isActiveAndEnabled && (hands.HoldsLantern || aim.HasClearPath(light));
            wick.gameObject.SetActive(glow.enabled);
            glow.transform.position = light;
            glow.range = flame.pointLightOuterRadius * (hands.HoldsLantern ? .79f : 1f);
            glow.intensity = flame.intensity * (hands.HoldsLantern ? 1.93f : 1.5f);
            float power = glow.enabled ? flame.intensity : 0;
            Shader.SetGlobalVector(Lantern, new Vector4(light.x, light.y, light.z, power));
            Shader.SetGlobalFloat(FlameRadius, flame.pointLightOuterRadius);
            Shader.SetGlobalFloat(CarriedFlame, hands.HoldsLantern ? power : 0);
        }
    }
}
