using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class AtelierAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip yardLoop, roomLoop;
        [SerializeField] private AudioClip click, bubble, stepA, stepB, feed, pet, play, sleep, birth;
        [SerializeField, Range(0f, 1f)] private float musicVolume = .5f;
        [SerializeField, Range(.05f, 3f)] private float fadeSeconds = .85f;
        private AudioSource yard, room, effects, wanted;
        private float yardLevel, roomLevel;
        private bool secondStep;

        public static AtelierAudio Current { get; private set; }
        internal event Action<AudioClip> PlaybackStarted;

        private void Awake()
        {
            Current = this;
            yard = MakeSource(yardLoop);
            room = MakeSource(roomLoop);
            effects = MakeSource(null);
        }

        private AudioSource MakeSource(AudioClip loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop != null;
            source.clip = loop;
            source.volume = loop ? 0f : 1f;
            return source;
        }

        public void SetHome(string zone)
        {
            var next = zone == "yard" ? yard : zone == "room" ? room : null;
            if (wanted == next) return;
            wanted = next;
            if (wanted && !wanted.isPlaying)
            {
                wanted.Play();
                PlaybackStarted?.Invoke(wanted.clip);
            }
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime / fadeSeconds;
            Fade(yard, ref yardLevel, delta);
            Fade(room, ref roomLevel, delta);
        }

        private void Fade(AudioSource track, ref float level, float delta)
        {
            level = Mathf.MoveTowards(level, track == wanted ? 1f : 0f, delta);
            track.volume = level * musicVolume;
            if (track != wanted && level == 0f && track.isPlaying) track.Stop();
        }

        private void OneShot(AudioClip clip, float volume)
        {
            if (!clip) return;
            effects.PlayOneShot(clip, volume);
            PlaybackStarted?.Invoke(clip);
        }

        public void Click() => OneShot(click, .43f);
        public void Bubble() => OneShot(bubble, .48f);
        public void Birth() => OneShot(birth, .8f);

        public void Footstep()
        {
            OneShot(secondStep ? stepB : stepA, .27f);
            secondStep = !secondStep;
        }

        public void Care(string action)
        {
            switch (action)
            {
                case "feed": case "snack": OneShot(feed, .68f); break;
                case "pet": OneShot(pet, .68f); break;
                case "play": OneShot(play, .68f); break;
                case "sleep": OneShot(sleep, .6f); break;
            }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
