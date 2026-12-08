using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>Shared tuning and sounds for every <see cref="Tripwire"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Tripwire", fileName = "Tripwire_")]
    public sealed class TripwireProfile : ScriptableObject
    {
        [SerializeField, Min(0.01f)] private float laneRadius = 0.1f;
        [Tooltip("Lantern distance from the wire at which it is fully visible and can be stepped over.")]
        [SerializeField, Min(0.1f)] private float visibilityRadius = 0.75f;
        [Tooltip("Extra distance beyond the visibility radius over which the wire fades in from transparent.")]
        [SerializeField, Min(0f)] private float fadeDistance = 0.35f;
        [Tooltip("Opacity of the wire when fully visible.")]
        [SerializeField, Range(0f, 1f)] private float wireAlpha = 0.04f;
        [Tooltip("Read when play starts; edits during play apply from the next run.")]
        [SerializeField, Min(0f)] private float fireDelay = 0.3f;
        [SerializeField, Min(0.1f)] private float stepOverDuration = 1.5f;
        [Header("Sounds (one variant is picked at random)")]
        [SerializeField] private AudioClip[] clicks = new AudioClip[0];
        [SerializeField] private AudioClip[] whooshes = new AudioClip[0];
        [Tooltip("The bolts leaving the holes and striking stone.")]
        [SerializeField] private AudioClip[] bolts = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public float LaneRadius => laneRadius;
        public float VisibilityRadius => visibilityRadius;
        public float FadeDistance => fadeDistance;
        public float WireAlpha => wireAlpha;
        public float FireDelay => fireDelay;
        public float StepOverDuration => stepOverDuration;
        public AudioClip[] Clicks => clicks;
        public AudioClip[] Whooshes => whooshes;
        public AudioClip[] Bolts => bolts;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
