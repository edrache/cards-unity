using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>
    /// Shared tuning, art and sounds for fire: how it spreads over fuel (<see cref="FireField"/>) and how long a
    /// creature burns (<see cref="DelverBurning"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Fire", fileName = "Fire_")]
    public sealed class FireProfile : ScriptableObject
    {
        [Header("Spread")]
        [Tooltip("Seconds a cell burns before it lights its neighbours. Read when play starts.")]
        [SerializeField, Min(0.01f)] private float spreadDelay = 0.25f;
        [Tooltip("Fuel a burning cell uses per second. Read when play starts.")]
        [SerializeField, Min(0.01f)] private float burnRate = 1f;
        [Tooltip("Fuel in each 0.5-unit cell covered by an oil patch (seconds of burning at a burn rate of 1).")]
        [SerializeField, Min(0.01f)] private float fuelPerPatchCell = 8f;
        [Tooltip("Fuel a full-strength oil print adds to its cell; fainter prints add less, but always enough to pass the fire on.")]
        [SerializeField, Min(0f)] private float fuelPerPrint = 0.6f;

        [Header("Burning creature")]
        [Tooltip("Burn meter after catching fire.")]
        [SerializeField, Min(0.01f)] private float catchAmount = 1f;
        [Tooltip("Extra meter per unit of oil strength on the feet.")]
        [SerializeField, Min(0f)] private float extraPerFootOil = 1f;
        [Tooltip("Meter lost per second, standing or moving.")]
        [SerializeField, Min(0f)] private float standingDrain = 0.125f;
        [Tooltip("Meter lost per world unit moved: running puts the fire out.")]
        [SerializeField, Min(0f)] private float movingDrain = 0.125f;

        [Header("Look")]
        [SerializeField] private Sprite[] flameFrames = new Sprite[0];
        [SerializeField, Min(1f)] private float flameFps = 8f;
        [SerializeField, Range(0.3f, 3f)] private float flameScale = 1f;
        [Tooltip("Seconds before a cell burns out during which its flame and light shrink, so a dying fire shows it.")]
        [SerializeField, Min(0f)] private float dyingSeconds = 2.5f;
        [Tooltip("Flame scale (fraction of full) just before it goes out.")]
        [SerializeField, Range(0f, 1f)] private float dyingFlameScale = 0.2f;
        [Tooltip("Ground sprite covering one burning cell beneath the upright flame.")]
        [SerializeField] private Sprite burningGround;
        [SerializeField] private Sprite scorch;
        [Tooltip("Unlit sprite material, so flames show in the dark.")]
        [SerializeField] private Material flameMaterial;

        [Header("Light (keep it above the lantern's: any fire outshines it)")]
        [SerializeField] private Color lightColor = new Color(1f, 0.6f, 0.25f);
        [Tooltip("Full-strength intensity of one fire light (a 2×2 block of burning cells, or a burning creature).")]
        [SerializeField, Min(0f)] private float lightIntensity = 1.6f;
        [Tooltip("Full-strength outer radius in world units.")]
        [SerializeField, Min(0.1f)] private float lightRadius = 5f;
        [Tooltip("Radius of the fully bright core in world units.")]
        [SerializeField, Min(0f)] private float lightInnerRadius = 0.8f;

        [Header("Sounds (one variant is picked at random)")]
        [SerializeField] private AudioClip[] igniteSounds = new AudioClip[0];
        [SerializeField] private AudioClip burningLoop;
        [Tooltip("Burning cells at which the crackle loop reaches full volume.")]
        [SerializeField, Min(1)] private int loopFullAtCells = 12;
        [Tooltip("Played where the last flame of a fire goes out (a burnt cell with no burning neighbour).")]
        [SerializeField] private AudioClip[] burnoutSounds = new AudioClip[0];
        [SerializeField] private AudioClip[] delverOnFireSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public FireSettings Settings => new FireSettings(spreadDelay, burnRate);
        public float SpreadDelay => spreadDelay;
        public float BurnRate => burnRate;
        public float FuelPerPatchCell => fuelPerPatchCell;
        public float FuelPerPrint => fuelPerPrint;
        public float CatchAmount => catchAmount;
        public float ExtraPerFootOil => extraPerFootOil;
        public float StandingDrain => standingDrain;
        public float MovingDrain => movingDrain;
        public Sprite[] FlameFrames => flameFrames;
        public float FlameFps => flameFps;
        public float FlameScale => flameScale;
        public float DyingSeconds => dyingSeconds;
        public float DyingFlameScale => dyingFlameScale;
        public Sprite BurningGround => burningGround;
        public Sprite Scorch => scorch;
        public Material FlameMaterial => flameMaterial;
        public Color LightColor => lightColor;
        public float LightIntensity => lightIntensity;
        public float LightRadius => lightRadius;
        public float LightInnerRadius => lightInnerRadius;
        public AudioClip[] IgniteSounds => igniteSounds;
        public AudioClip BurningLoop => burningLoop;
        public int LoopFullAtCells => loopFullAtCells;
        public AudioClip[] BurnoutSounds => burnoutSounds;
        public AudioClip[] DelverOnFireSounds => delverOnFireSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
