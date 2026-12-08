using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// Plays one random clip from a profile's variant list on the owner's own <see cref="AudioSource"/>, adding a
    /// 2D source the first time when the GameObject has none, so a new sound needs no scene wiring.
    /// Empty lists and missing clips play nothing.
    /// </summary>
    public static class SoundEffects
    {
        public static void PlayRandom(Component owner, AudioClip[] clips, float volume = 1f)
        {
            if (owner == null || clips == null || clips.Length == 0)
                return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null)
                return;

            Source(owner).PlayOneShot(clip, volume);
        }

        private static AudioSource Source(Component owner)
        {
            if (owner.TryGetComponent(out AudioSource source))
                return source;

            source = owner.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
