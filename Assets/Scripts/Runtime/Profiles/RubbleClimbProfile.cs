using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>Shared tuning for every <see cref="RubbleClimb"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Rubble Climb", fileName = "RubbleClimb_")]
    public sealed class RubbleClimbProfile : ScriptableObject
    {
        [SerializeField, Min(1)] private int handholds = 5;
        [SerializeField, Min(0f)] private float earliest = 1.6f;
        [SerializeField, Min(0f)] private float latest = 2.3f;
        [SerializeField, Min(0.1f)] private float cue = 3.0f;
        [SerializeField, Min(0.1f)] private float range = 1.0f;
        [Tooltip("Played on every handhold reached; one variant is picked at random.")]
        [SerializeField] private AudioClip[] climbSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public int Handholds => handholds;
        public float Earliest => earliest;
        public float Latest => latest;
        public float Cue => cue;
        public float Range => range;
        public AudioClip[] ClimbSounds => climbSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
