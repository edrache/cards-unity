using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>Shared tuning and art for every <see cref="Trapdoor"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Trapdoor", fileName = "Trapdoor_")]
    public sealed class TrapdoorProfile : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float draftRadius = 2.5f;
        [SerializeField] private Sprite closedSprite;
        [SerializeField] private Sprite openSprite;
        [Tooltip("The lid dropping open; one variant is picked at random.")]
        [SerializeField] private AudioClip[] openSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public float DraftRadius => draftRadius;
        public Sprite ClosedSprite => closedSprite;
        public Sprite OpenSprite => openSprite;
        public AudioClip[] OpenSounds => openSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;
    }
}
