using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>Shared tuning, look and sound for every <see cref="Lever"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Lever", fileName = "Lever_")]
    public sealed class LeverProfile : ScriptableObject
    {
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;
        [Tooltip("How close (world units, delver centre to lever) the delver must stand to pull it.")]
        [SerializeField, Min(0.1f)] private float reach = 0.9f;
        [Tooltip("World seconds the delver is held while pulling; the lever flips at the end.")]
        [SerializeField, Min(0f)] private float pullDuration = 0.35f;
        [Tooltip("The lever thrown; one variant is picked at random.")]
        [SerializeField] private AudioClip[] pullSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public Sprite OffSprite => offSprite;
        public Sprite OnSprite => onSprite;
        public float Reach => reach;
        public float PullDuration => pullDuration;
        public AudioClip[] PullSounds => pullSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
