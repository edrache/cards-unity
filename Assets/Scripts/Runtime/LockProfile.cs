using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>
    /// One lock type. Every door using the same profile behaves exactly the same, so a player who has
    /// learned a lock type can open all of them. One tumbler is a timing lock; more make a tumbler lock.
    /// </summary>
    [CreateAssetMenu(menuName = "OSR/Lock Profile", fileName = "Lock_")]
    public sealed class LockProfile : ScriptableObject
    {
        [Serializable]
        public sealed class TumblerWindow
        {
            [Min(0.05f)] public float earliestConfirm = 0.8f;
            [Min(0.05f)] public float latestConfirm = 1.2f;
            [Min(0.15f)] public float cueDuration = 1.6f;
        }

        [SerializeField] private string displayName = "Iron";
        [SerializeField] private List<TumblerWindow> tumblers = new List<TumblerWindow> { new TumblerWindow() };
        [SerializeField, Min(0f)] private float keyOpenDuration = 0.6f;
        [SerializeField] private Color plateColor = new Color32(150, 150, 160, 255);
        [Header("Sounds (one variant is picked at random)")]
        [Tooltip("A locked door tried without the key, or a slipped tumbler.")]
        [SerializeField] private AudioClip[] rattleSounds = new AudioClip[0];
        [Tooltip("The bolt sliding: a key turned either way, or the last tumbler set.")]
        [SerializeField] private AudioClip[] boltSounds = new AudioClip[0];
        [Tooltip("A key of this lock type picked up from the floor.")]
        [SerializeField] private AudioClip[] keyPickUpSounds = new AudioClip[0];
        [Tooltip("Mixer group the sounds play through (OSR > Build Audio Mixer assigns it).")]
        [SerializeField] private AudioMixerGroup mixerGroup;

        public string DisplayName => displayName;
        public float KeyOpenDuration => keyOpenDuration;
        public Color PlateColor => plateColor;
        public AudioClip[] RattleSounds => rattleSounds;
        public AudioClip[] BoltSounds => boltSounds;
        public AudioClip[] KeyPickUpSounds => keyPickUpSounds;
        public AudioMixerGroup MixerGroup => mixerGroup;

        public bool HasTumblers => tumblers != null && tumblers.Count > 0;

        public IReadOnlyList<LockWindow> CreateWindows()
        {
            var windows = new List<LockWindow>(tumblers.Count);
            foreach (TumblerWindow tumbler in tumblers)
                windows.Add(new LockWindow(tumbler.earliestConfirm, tumbler.latestConfirm, tumbler.cueDuration));
            return windows;
        }

        private void OnValidate()
        {
            if (tumblers == null || tumblers.Count == 0)
                tumblers = new List<TumblerWindow> { new TumblerWindow() };

            foreach (TumblerWindow tumbler in tumblers)
            {
                if (tumbler == null)
                    continue;

                tumbler.latestConfirm = Mathf.Max(tumbler.earliestConfirm, tumbler.latestConfirm);
                tumbler.cueDuration = Mathf.Max(tumbler.latestConfirm + 0.1f, tumbler.cueDuration);
            }
        }
    }
}
