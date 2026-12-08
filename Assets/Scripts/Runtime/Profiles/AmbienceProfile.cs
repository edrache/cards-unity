using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Shared background bed for every <see cref="DungeonAmbience"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Ambience", fileName = "Ambience_")]
    public sealed class AmbienceProfile : ScriptableObject
    {
        [Tooltip("Seamless loops; after each pass another one is picked at random, so the bed does not repeat exactly.")]
        [SerializeField] private AudioClip[] loops = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float volume = 0.45f;
        [Tooltip("Seconds the bed takes to rise from silence when play starts.")]
        [SerializeField, Min(0f)] private float fadeIn = 3f;

        public AudioClip[] Loops => loops;
        public float Volume => volume;
        public float FadeIn => fadeIn;
    }
}
