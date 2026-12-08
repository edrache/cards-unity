using UnityEngine;

namespace OsrDungeon
{
    /// <summary>Shared tuning for every <see cref="ExpeditionLight"/> that references it.</summary>
    [CreateAssetMenu(menuName = "OSR/Profiles/Lantern", fileName = "Lantern_")]
    public sealed class LanternProfile : ScriptableObject
    {
        [SerializeField, Min(1f)] private float burnDuration = 60f;
        [Header("Sounds (one variant is picked at random)")]
        [Tooltip("The flame dying when the oil runs out.")]
        [SerializeField] private AudioClip[] burnOutSounds = new AudioClip[0];

        public float BurnDuration => burnDuration;
        public AudioClip[] BurnOutSounds => burnOutSounds;
    }
}
