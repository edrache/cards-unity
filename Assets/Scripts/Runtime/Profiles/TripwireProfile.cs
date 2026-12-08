using UnityEngine;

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
        [SerializeField] private AudioClip click;
        [SerializeField] private AudioClip whoosh;

        public float LaneRadius => laneRadius;
        public float VisibilityRadius => visibilityRadius;
        public float FadeDistance => fadeDistance;
        public float WireAlpha => wireAlpha;
        public float FireDelay => fireDelay;
        public float StepOverDuration => stepOverDuration;
        public AudioClip Click => click;
        public AudioClip Whoosh => whoosh;
    }
}
