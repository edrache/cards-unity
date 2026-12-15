using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OsrDungeon
{
    /// <summary>Plays Blender clips on the delver while the original controller drives movement and aim.</summary>
    [DefaultExecutionOrder(120)]
    [RequireComponent(typeof(DelverAim), typeof(DelverHands), typeof(Rigidbody2D))]
    public sealed class Delver3D : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private Transform kit;
        [SerializeField] private Light2D flame;
        [SerializeField] private SpriteRenderer carriedPole;
        [SerializeField] private DelverProfile profile;

        private DelverHands hands;
        private DelverAim aim;
        private Rigidbody2D body;
        private Transform facing, stride, leftGrip, rightGrip, lamp, pole;
        private Animation motion;
        private Light glow;
        private Renderer lampGlass;
        private static readonly int Lantern = Shader.PropertyToID("_CryptLantern");
        private static readonly int CarriedFlame = Shader.PropertyToID("_CarriedFlame");
        private bool walking;

        private void Start()
        {
            hands = GetComponent<DelverHands>();
            aim = GetComponent<DelverAim>();
            body = GetComponent<Rigidbody2D>();
            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>(true))
                sprite.forceRenderingOff = true;

            facing = new GameObject("Facing").transform;
            facing.SetParent(transform, false);
            var avatar = Instantiate(model, facing, false);
            motion = avatar.GetComponent<Animation>();
            motion.wrapMode = WrapMode.Loop;
            motion.Play("Idle");
            stride = avatar.Find("Stride");
            leftGrip = avatar.Find("Body/ArmL/GripL");
            rightGrip = avatar.Find("Body/ArmR/GripR");

            pole = Instantiate(kit.Find("Pole"), carriedPole.transform, false);
            lamp = Instantiate(kit.Find("Lamp"), flame.transform, false);
            lampGlass = lamp.GetComponent<Renderer>();
            lampGlass.sharedMaterial = avatar.GetComponentInChildren<Renderer>().sharedMaterial;
            pole.GetComponent<Renderer>().sharedMaterial = lampGlass.sharedMaterial;
            lampGlass.shadowCastingMode = ShadowCastingMode.Off;
            pole.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            glow = new GameObject("Lantern light").AddComponent<Light>();
            glow.transform.SetParent(lamp, false);
            glow.type = LightType.Point;
            glow.shadows = LightShadows.Soft;
            glow.shadowNearPlane = .05f;
            glow.shadowBias = .025f;
            glow.shadowNormalBias = .12f;
            glow.color = new Color(1f, .72f, .39f);
        }

        private void Update()
        {
            float speed = body.linearVelocity.magnitude;
            bool moving = speed > .08f;
            if (walking != moving)
            {
                walking = moving;
                motion.CrossFade(moving ? "Walk" : "Idle", .12f);
            }

            // One cycle covers two footsteps, including when moving sideways.
            if (walking)
                motion["Walk"].speed = speed * motion["Walk"].length / (2 * profile.StepLength);
        }

        private void LateUpdate()
        {
            facing.rotation = Quaternion.LookRotation(aim.Facing, Vector3.back);
            Vector2 travel = walking ? body.linearVelocity.normalized : aim.Facing;
            if (travel.sqrMagnitude > .01f)
                stride.rotation = Quaternion.LookRotation(travel, Vector3.back) * Dungeon3D.Upright;

            if (hands.HoldsPole)
            {
                Vector3 grip = rightGrip.position;
                Vector3 tip = carriedPole.transform.TransformPoint(Vector3.right * (carriedPole.size.x * .5f));
                tip.z = -.04f;
                Vector3 axis = tip - grip;
                Vector3 start = grip - axis.normalized * .14f;
                pole.SetPositionAndRotation((start + tip) * .5f, Quaternion.FromToRotation(Vector3.right, axis));
                pole.localScale = new Vector3(axis.magnitude + .14f, 1, 1);
            }

            Vector3 position = hands.LanternPosition;
            if (hands.HoldsLantern)
                position = leftGrip.position + Vector3.forward * .29f;
            else if (hands.LanternInFlight)
            {
                // The sprite arc is along screen Y. Lift the model above its ground path instead.
                position.y -= hands.FlightHeight;
                position.z = -hands.FlightHeight - .17f * (1f - hands.FlightProgress);
            }
            lamp.SetPositionAndRotation(position, Dungeon3D.Upright);
            glow.transform.localPosition = Vector3.up * (hands.HoldsLantern ? .65f : .36f);
            if (glow.enabled != flame.isActiveAndEnabled)
            {
                glow.enabled = flame.isActiveAndEnabled;
                var spent = new MaterialPropertyBlock();
                spent.SetFloat("_Glow", 0);
                spent.SetColor("_BaseColor", Color.gray);
                lampGlass.SetPropertyBlock(glow.enabled ? null : spent, 0);
            }
            Vector3 wick = lamp.position + Vector3.back * .125f;
            Shader.SetGlobalVector(Lantern, new Vector4(wick.x, wick.y, wick.z, glow.enabled ? flame.intensity : 0));
            Shader.SetGlobalFloat(CarriedFlame, glow.enabled && hands.HoldsLantern ? flame.intensity : 0f);
            glow.range = flame.pointLightOuterRadius;
            glow.intensity = flame.intensity * 1.5f;
        }
    }
}
