using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>Shared look and sound for every <see cref="TriggerPlate"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Trigger Plate", fileName = "TriggerPlate_")]
    public sealed class TriggerPlateProfile : ScriptableObject
    {
        [SerializeField] private Sprite releasedSprite;
        [SerializeField] private Sprite pressedSprite;
        [Tooltip("The plate sinking under a foot; one variant is picked at random.")]
        [SerializeField] private AudioClip[] pressSounds = new AudioClip[0];
        [Tooltip("The plate rising again; may stay empty.")]
        [SerializeField] private AudioClip[] releaseSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public Sprite ReleasedSprite => releasedSprite;
        public Sprite PressedSprite => pressedSprite;
        public AudioClip[] PressSounds => pressSounds;
        public AudioClip[] ReleaseSounds => releaseSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
