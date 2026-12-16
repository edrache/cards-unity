using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>
    /// Shared tuning for the delver: movement, hands, gait, knockdown, fall, doors, pointer and tracks.
    /// Read by <see cref="PrototypePlayer"/>, <see cref="DelverHands"/>, <see cref="DelverGait"/>,
    /// <see cref="DelverHold"/>, <see cref="DelverFall"/>, <see cref="DoorOperator"/>, <see cref="DelverAim"/>
    /// and <see cref="TrackMaker"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Delver", fileName = "Delver_")]
    public sealed class DelverProfile : ScriptableObject
    {
        [System.Serializable]
        public sealed class Parts
        {
            public Sprite sleeve, bracer, pauldron, thigh, shin, boot, shadow;
        }

        [SerializeField] private Parts limbs;
        public Parts Limbs => limbs;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.2f;

        [Header("Hands & Pole")]
        [SerializeField, Min(0.1f)] private float pickupRange = 0.85f;
        [Tooltip("Pole reach used when no pressure plate trap is assigned.")]
        [SerializeField, Min(0.1f)] private float poleRange = 2.5f;

        [Header("Lantern Throw")]
        [Tooltip("Farthest a thrown lantern lands (world units); a wall stops it sooner.")]
        [SerializeField, Min(0.5f)] private float throwRange = 4f;
        [Tooltip("Seconds the lantern is in the air.")]
        [SerializeField, Min(0.05f)] private float throwFlightTime = 0.35f;
        [Tooltip("Height of the arc drawn in flight (world units, visual only).")]
        [SerializeField, Min(0f)] private float throwArcHeight = 0.5f;

        [Header("Gait: Stride")]
        [Tooltip("Distance covered by one step (world units).")]
        [SerializeField, Min(0.05f)] private float stepLength = 0.36f;
        [Tooltip("Speed at which the sway reaches full strength.")]
        [SerializeField, Min(0.1f)] private float fullSwaySpeed = 3.2f;
        [Tooltip("How quickly the sway fades in and out when starting and stopping (per second).")]
        [SerializeField, Min(0.1f)] private float swayResponse = 7f;

        [Header("Gait: Torso")]
        [SerializeField, Range(0f, 20f)] private float shoulderRoll = 3f;
        [SerializeField, Range(0f, 0.1f)] private float sideShift = 0.01f;
        [SerializeField, Range(0f, 0.1f)] private float stepBob = 0.015f;
        [Tooltip("Lean into the direction of travel (world units at full speed).")]
        [SerializeField, Range(0f, 0.1f)] private float lean = 0.015f;
        [Tooltip("Seconds the shoulders need to catch up with a turn of the gaze.")]
        [SerializeField, Range(0.01f, 0.5f)] private float turnLag = 0.09f;
        [SerializeField, Range(0f, 60f)] private float maxTurnLag = 15f;

        [Header("Gait: Head")]
        [Tooltip("Wobble frequency of the head on its neck (Hz).")]
        [SerializeField, Range(1f, 15f)] private float headFrequency = 6.5f;
        [Tooltip("1 settles without overshoot; lower values wobble longer.")]
        [SerializeField, Range(0.05f, 1f)] private float headDamping = 0.5f;
        [Tooltip("How far the head is thrown back by acceleration (world units per unit/s²).")]
        [SerializeField, Range(0f, 0.02f)] private float headInertia = 0.003f;
        [SerializeField, Range(0f, 0.1f)] private float maxHeadOffset = 0.03f;
        [Tooltip("Share of the shoulder roll the head turns back against, to keep looking ahead.")]
        [SerializeField, Range(0f, 1f)] private float headCounterRoll = 0.6f;

        [Header("Gait: Hands")]
        [SerializeField, Range(0f, 0.15f)] private float handSwing = 0.025f;

        [Header("Gait: Idle")]
        [SerializeField, Range(0f, 0.05f)] private float breathing = 0.01f;
        [SerializeField, Range(0.05f, 1f)] private float breathsPerSecond = 0.28f;

        [Header("Knockdown")]
        [SerializeField, Min(0.1f)] private float knockdownDuration = 5f;
        [SerializeField] private Color downTint = new Color32(105, 105, 120, 255);
        [SerializeField] private Color hitFlash = new Color32(235, 80, 70, 255);

        [Header("Fall")]
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.6f;

        [Header("Teleport")]
        [Tooltip("Seconds the body takes to shrink into a streak and vanish.")]
        [SerializeField, Min(0.01f)] private float teleportVanish = 0.15f;
        [Tooltip("Seconds the body takes to grow back at the destination.")]
        [SerializeField, Min(0.01f)] private float teleportAppear = 0.2f;
        [Tooltip("Width of the body at full vanish, relative to its normal width.")]
        [SerializeField, Range(0f, 1f)] private float teleportStreakWidth = 0.1f;
        [Tooltip("Height of the body at full vanish, relative to its normal height.")]
        [SerializeField, Range(0.5f, 3f)] private float teleportStreakHeight = 1.5f;
        [SerializeField, Range(0, 40)] private int teleportSparks = 10;
        [Tooltip("World units per second the sparks fly out.")]
        [SerializeField, Min(0f)] private float teleportSparkSpeed = 2.5f;
        [SerializeField, Min(0.01f)] private float teleportSparkLife = 0.3f;
        [SerializeField] private Sprite teleportSpark;
        [Tooltip("Sprite-Unlit material, so sparks shine in the dark.")]
        [SerializeField] private Material teleportFlashMaterial;
        [SerializeField] private Color teleportFlashColor = new Color(0.75f, 0.85f, 1f, 1f);
        [SerializeField, Min(0f)] private float teleportFlashRadius = 2.5f;
        [SerializeField, Min(0f)] private float teleportFlashIntensity = 2f;
        [Tooltip("Played when the delver vanishes.")]
        [SerializeField] private AudioClip[] teleportSounds = new AudioClip[0];

        [Header("Doors")]
        [Tooltip("How long the press must be held after closing a door to bar it.")]
        [SerializeField, Min(0.1f)] private float barHoldDuration = 0.9f;
        [Tooltip("A press on a closed door released sooner than this opens it; held longer, it secures the door.")]
        [SerializeField, Min(0.05f)] private float tapDuration = 0.2f;
        [SerializeField, Min(0.5f)] private float searchRadius = 2f;

        // Preserve the serialized settings of the old relative pointer on existing profiles.
        [SerializeField, HideInInspector] private float pointerRange = 1.45f;
        [SerializeField, HideInInspector] private float pointerSensitivity = 1f;
        [SerializeField, HideInInspector] private float pointerTurnSpeed;

        [Header("Tracks")]
        [SerializeField] private FootKind foot = FootKind.Boot;
        [Tooltip("Distance between two prints (world units); matches the delver's gait step.")]
        [SerializeField, Min(0.05f)] private float strideLength = 0.36f;
        [Tooltip("How far left and right prints sit from the line of travel (world units).")]
        [SerializeField, Range(0f, 0.2f)] private float sideOffset = 0.06f;
        [Tooltip("Largest random turn of a print away from the facing (degrees), so a trail looks natural.")]
        [SerializeField, Range(0f, 30f)] private float angleJitter = 8f;
        [Tooltip("Largest random shift of a print from its ideal spot (world units).")]
        [SerializeField, Range(0f, 0.1f)] private float positionJitter = 0.025f;

        [Header("Sounds (one variant is picked at random)")]
        [Tooltip("Mixer group of the delver's own sounds: landing, lantern in hand.")]
        [SerializeField] private AudioMixerGroup mixerGroup;
        [SerializeField] private AudioMixerGroup footstepMixerGroup;
        [SerializeField] private AudioMixerGroup doorMixerGroup;
        [Tooltip("One per step of the gait. A single good clip is enough: every step varies its pitch and volume.")]
        [SerializeField] private AudioClip[] footsteps = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.5f;
        [Tooltip("Largest random pitch change of a step (0.06 = up to 6% higher or lower).")]
        [SerializeField, Range(0f, 0.3f)] private float footstepPitchVariation = 0.06f;
        [Tooltip("Largest random volume drop of a step, as a share of the footstep volume.")]
        [SerializeField, Range(0f, 0.5f)] private float footstepVolumeVariation = 0.2f;
        [SerializeField] private AudioClip[] landSounds = new AudioClip[0];
        [SerializeField] private AudioClip[] doorOpenSounds = new AudioClip[0];
        [SerializeField] private AudioClip[] doorCloseSounds = new AudioClip[0];
        [SerializeField] private AudioClip[] lanternSetDownSounds = new AudioClip[0];
        [Tooltip("A thrown lantern landing; empty uses the set-down sounds.")]
        [SerializeField] private AudioClip[] lanternThrowSounds = new AudioClip[0];
        [SerializeField] private AudioClip[] lanternPickUpSounds = new AudioClip[0];

        public float MoveSpeed => moveSpeed;
        public float PickupRange => pickupRange;
        public float PoleRange => poleRange;

        public float StepLength => stepLength;
        public float FullSwaySpeed => fullSwaySpeed;
        public float SwayResponse => swayResponse;
        public float ShoulderRoll => shoulderRoll;
        public float SideShift => sideShift;
        public float StepBob => stepBob;
        public float Lean => lean;
        public float TurnLag => turnLag;
        public float MaxTurnLag => maxTurnLag;
        public float HeadFrequency => headFrequency;
        public float HeadDamping => headDamping;
        public float HeadInertia => headInertia;
        public float MaxHeadOffset => maxHeadOffset;
        public float HeadCounterRoll => headCounterRoll;
        public float HandSwing => handSwing;
        public float Breathing => breathing;
        public float BreathsPerSecond => breathsPerSecond;

        public float KnockdownDuration => knockdownDuration;
        public Color DownTint => downTint;
        public Color HitFlash => hitFlash;
        public float FadeDuration => fadeDuration;

        public float TeleportVanish => teleportVanish;
        public float TeleportAppear => teleportAppear;
        public float TeleportStreakWidth => teleportStreakWidth;
        public float TeleportStreakHeight => teleportStreakHeight;
        public int TeleportSparks => teleportSparks;
        public float TeleportSparkSpeed => teleportSparkSpeed;
        public float TeleportSparkLife => teleportSparkLife;
        public Sprite TeleportSpark => teleportSpark;
        public Material TeleportFlashMaterial => teleportFlashMaterial;
        public Color TeleportFlashColor => teleportFlashColor;
        public float TeleportFlashRadius => teleportFlashRadius;
        public float TeleportFlashIntensity => teleportFlashIntensity;
        public AudioClip[] TeleportSounds => teleportSounds;

        public float BarHoldDuration => barHoldDuration;
        public float TapDuration => tapDuration;
        public float SearchRadius => searchRadius;

        public float PointerRange => pointerRange;
        public float PointerSensitivity => pointerSensitivity;
        public float PointerTurnSpeed => pointerTurnSpeed;

        public FootKind Foot => foot;
        public float StrideLength => strideLength;
        public float SideOffset => sideOffset;
        public float AngleJitter => angleJitter;
        public float PositionJitter => positionJitter;

        public AudioMixerGroup MixerGroup => mixerGroup;
        public AudioMixerGroup FootstepMixerGroup => footstepMixerGroup;
        public AudioMixerGroup DoorMixerGroup => doorMixerGroup;
        public AudioClip[] Footsteps => footsteps;
        public float FootstepVolume => footstepVolume;
        public float FootstepPitchVariation => footstepPitchVariation;
        public float FootstepVolumeVariation => footstepVolumeVariation;
        public AudioClip[] LandSounds => landSounds;
        public AudioClip[] DoorOpenSounds => doorOpenSounds;
        public AudioClip[] DoorCloseSounds => doorCloseSounds;
        public AudioClip[] LanternSetDownSounds => lanternSetDownSounds;
        public AudioClip[] LanternThrowSounds => lanternThrowSounds.Length > 0 ? lanternThrowSounds : lanternSetDownSounds;
        public float ThrowRange => throwRange;
        public float ThrowFlightTime => throwFlightTime;
        public float ThrowArcHeight => throwArcHeight;
        public AudioClip[] LanternPickUpSounds => lanternPickUpSounds;
    }
}
