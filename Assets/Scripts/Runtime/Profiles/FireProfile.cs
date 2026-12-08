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
        [SerializeField] private Sprite scorch;
        [Tooltip("Unlit sprite material, so flames show in the dark.")]
        [SerializeField] private Material flameMaterial;

        [Header("Light")]
        [SerializeField] private Color lightColor = new Color(1f, 0.6f, 0.25f);
        [SerializeField, Min(0f)] private float lightIntensity = 1.2f;
        [SerializeField, Min(0.1f)] private float lightRadius = 2.5f;

        [Header("Sounds (one variant is picked at random)")]
        [SerializeField] private AudioClip[] igniteSounds = new AudioClip[0];
        [SerializeField] private AudioClip burningLoop;
        [Tooltip("Burning cells at which the crackle loop reaches full volume.")]
        [SerializeField, Min(1)] private int loopFullAtCells = 12;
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
        public Sprite Scorch => scorch;
        public Material FlameMaterial => flameMaterial;
        public Color LightColor => lightColor;
        public float LightIntensity => lightIntensity;
        public float LightRadius => lightRadius;
        public AudioClip[] IgniteSounds => igniteSounds;
        public AudioClip BurningLoop => burningLoop;
        public int LoopFullAtCells => loopFullAtCells;
        public AudioClip[] DelverOnFireSounds => delverOnFireSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
