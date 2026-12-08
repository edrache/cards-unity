using UnityEngine;
using UnityEngine.Audio;

namespace OsrDungeon
{
    /// <summary>
    /// Plays one random clip from a profile's variant list on the owner, routed to the profile's mixer group.
    /// The owner keeps one 2D <see cref="AudioSource"/> per mixer group, added the first time it is needed, so a
    /// new sound needs no scene wiring and sounds of different groups on one object never re-route each other.
    /// Empty lists and missing clips play nothing.
    /// </summary>
    public static class SoundEffects
    {
        public static void PlayRandom(Component owner, AudioClip[] clips, AudioMixerGroup group, float volume = 1f)
        {
            if (owner == null || clips == null || clips.Length == 0)
                return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null)
                return;

            Source(owner, group).PlayOneShot(clip, volume);
        }

        /// <summary>Plays on a source the caller owns, routing it to the group first.</summary>
        public static void PlayRandom(AudioSource source, AudioClip[] clips, AudioMixerGroup group, float volume = 1f)
        {
            if (source == null || clips == null || clips.Length == 0)
                return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null)
                return;

            source.outputAudioMixerGroup = group;
            source.PlayOneShot(clip, volume);
        }

        private static AudioSource Source(Component owner, AudioMixerGroup group)
        {
            foreach (AudioSource existing in owner.GetComponents<AudioSource>())
            {
                if (existing.outputAudioMixerGroup == group)
                    return existing;
            }

            AudioSource source = owner.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = group;
            return source;
        }
    }
}
