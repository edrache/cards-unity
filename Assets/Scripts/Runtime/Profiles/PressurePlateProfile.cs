using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>Shared tuning for every <see cref="PressurePlateTrap"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Pressure Plate", fileName = "PressurePlate_")]
    public sealed class PressurePlateProfile : ScriptableObject
    {
        [SerializeField] private Color wedgedColor = new Color32(149, 206, 163, 255);
        [SerializeField] private Color sprungColor = new Color32(225, 133, 107, 255);
        [SerializeField, Min(0.1f)] private float probeRange = 2.5f;
        [Tooltip("The plate sinking under a foot; one variant is picked at random.")]
        [SerializeField] private AudioClip[] pressSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public Color WedgedColor => wedgedColor;
        public Color SprungColor => sprungColor;
        public float ProbeRange => probeRange;
        public AudioClip[] PressSounds => pressSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
