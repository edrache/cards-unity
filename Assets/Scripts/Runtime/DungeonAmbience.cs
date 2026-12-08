using UnityEngine;

namespace OsrDungeon
{
    /// <summary>
    /// The dungeon's background bed. Plays the profile's seamless loops back to back without a gap, picking a
    /// random loop for every pass (never the same one twice in a row when there are several), and fades in at start.
    /// Owns its two <see cref="AudioSource"/>s: one plays while the other waits scheduled for the next pass.
    /// </summary>
    public sealed class DungeonAmbience : MonoBehaviour
    {
        // How far ahead of the end of a pass the next one is scheduled on the audio clock.
        private const double ScheduleAhead = 1.0;

        [SerializeField] private AmbienceProfile profile;

        private readonly AudioSource[] sources = new AudioSource[2];
        private int next;
        private int lastIndex = -1;
        private double nextStart;
        private double startedAt;

        private void Awake()
        {
            if (profile == null)
            {
                Debug.LogError($"{name}: missing {nameof(AmbienceProfile)}", this);
                enabled = false;
                return;
            }

            for (int i = 0; i < sources.Length; i++)
            {
                sources[i] = gameObject.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
                sources[i].loop = false;
                sources[i].spatialBlend = 0f;
                sources[i].outputAudioMixerGroup = profile.MixerGroup;
            }
        }

        private void OnEnable()
        {
            if (profile == null)
                return;

            startedAt = Time.unscaledTimeAsDouble;
            nextStart = AudioSettings.dspTime + 0.1;
            ScheduleNext();
        }

        private void OnDisable()
        {
            foreach (AudioSource source in sources)
            {
                if (source != null)
                    source.Stop();
            }
        }

        private void Update()
        {
            if (AudioSettings.dspTime >= nextStart - ScheduleAhead)
                ScheduleNext();

            float rise = profile.FadeIn > 0f ? Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - startedAt) / profile.FadeIn) : 1f;
            foreach (AudioSource source in sources)
                source.volume = profile.Volume * rise;
        }

        private void ScheduleNext()
        {
            AudioClip clip = PickClip();
            if (clip == null)
            {
                // Nothing to play: check again in a while instead of every frame.
                nextStart = AudioSettings.dspTime + ScheduleAhead + 1.0;
                return;
            }

            AudioSource source = sources[next];
            source.clip = clip;
            source.PlayScheduled(nextStart);
            nextStart += (double)clip.samples / clip.frequency;
            next = 1 - next;
        }

        private AudioClip PickClip()
        {
            AudioClip[] loops = profile.Loops;
            if (loops == null || loops.Length == 0)
                return null;

            int index = Random.Range(0, loops.Length);
            if (loops.Length > 1 && index == lastIndex)
                index = (index + 1) % loops.Length;
            lastIndex = index;
            return loops[index];
        }
    }
}
