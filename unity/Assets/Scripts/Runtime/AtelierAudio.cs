using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class AtelierAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip yardLoop, roomLoop, villageLoop, dungeonLoop, photoLoop;
        [SerializeField] private AudioClip click, bubble, stepA, stepB, feed, pet, play, sleep, birth;
        [SerializeField, Range(0f, 1f)] private float musicVolume = .5f;
        [SerializeField, Range(.05f, 3f)] private float fadeSeconds = .85f;
        [SerializeField] private AudioClip woodA, woodB, bridgeA, bridgeB, snack, place, turn;
        private AudioSource[] tracks;
        private float[] levels;
        private AudioSource effects;
        private AudioClip shutter;
        private int wanted = -1;
        private string preferenceKey;
        internal float MusicVolume => musicVolume;
        internal float EffectsVolume => effects.volume;
        private bool secondStep;

        public static AtelierAudio Current { get; private set; }
        internal event Action<AudioClip> PlaybackStarted;

        private void Awake()
        {
            Current = this;
            string profile = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            preferenceKey = "atelier.audio.v1" + (string.IsNullOrEmpty(profile) ? "" : "." + Hash128.Compute(System.IO.Path.GetFullPath(profile)));
            tracks = new[] { MakeSource(roomLoop), MakeSource(yardLoop), MakeSource(villageLoop), MakeSource(dungeonLoop), MakeSource(photoLoop) };
            levels = new float[tracks.Length];
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(preferenceKey + ".music", musicVolume));
            effects = MakeSource(null);
            effects.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(preferenceKey + ".effects", 1f));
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

        internal enum Place { Silent = -1, Room, Yard, Village, Dungeon, Photo }
        internal Place CurrentPlace => (Place)wanted;

        internal void SetPlace(Place place)
        {
            int next = (int)place;
            if (wanted == next) return;
            wanted = next;
            if (next < 0 || !tracks[next].clip || tracks[next].isPlaying) return;
            tracks[next].Play();
            PlaybackStarted?.Invoke(tracks[next].clip);
        }

        internal void SetVolumes(float music, float sfx)
        {
            music = Mathf.Clamp01(music);
            sfx = Mathf.Clamp01(sfx);
            if (music == musicVolume && sfx == effects.volume) return;
            musicVolume = music;
            effects.volume = sfx;
            PlayerPrefs.SetFloat(preferenceKey + ".music", music);
            PlayerPrefs.SetFloat(preferenceKey + ".effects", sfx);
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime / fadeSeconds;
            for (int i = 0; i < tracks.Length; i++)
            {
                levels[i] = Mathf.MoveTowards(levels[i], i == wanted ? 1f : 0f, delta);
                tracks[i].volume = Mathf.Sin(levels[i] * Mathf.PI * .5f) * musicVolume;
                if (levels[i] == 0f && i != wanted && tracks[i].isPlaying) tracks[i].Stop();
            }
        }

        private void OneShot(AudioClip clip, float volume)
        {
            if (!clip) return;
            effects.PlayOneShot(clip, volume);
            PlaybackStarted?.Invoke(clip);
        }

        internal void Shutter()
        {
            if (!shutter)
            {
                const int hz = 44100;
                var samples = new float[hz / 6];
                var random = new System.Random(17);
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = i / (float)hz;
                    float snap = t < .057f ? t : t - .057f;
                    float tone = t < .057f ? 1060 : 680;
                    float level = Mathf.Min(1, snap * 1800) * Mathf.Exp(-snap * 74f);
                    samples[i] = level * (.33f * ((float)random.NextDouble()*2f-1f) + .31f * Mathf.Sin(tone * 2f * Mathf.PI * snap));
                }
                shutter = AudioClip.Create("sfx_photo_shutter", samples.Length, 1, hz, false);
                shutter.SetData(samples, 0);
            }
            OneShot(shutter, .65f);
        }

        public void Click() => OneShot(click, .43f);
        public void Bubble() => OneShot(bubble, .48f);
        public void Birth() => OneShot(birth, .8f);

        internal enum Surface { Grass, Wood, Bridge }

        internal void Footstep(Surface surface)
        {
            var clip = surface == Surface.Wood ? (secondStep ? woodB : woodA) :
                surface == Surface.Bridge ? (secondStep ? bridgeB : bridgeA) : (secondStep ? stepB : stepA);
            OneShot(clip, .27f);
            secondStep = !secondStep;
        }

        internal void PlaceFurniture() => OneShot(place, .48f);
        internal void TurnFurniture() => OneShot(turn, .40f);

        public void Care(string action)
        {
            switch (action)
            {
                case "feed": OneShot(feed, .68f); break;
                case "snack": OneShot(snack, .64f); break;
                case "pet": OneShot(pet, .68f); break;
                case "play": OneShot(play, .68f); break;
                case "sleep": OneShot(sleep, .6f); break;
            }
        }

        private void OnDestroy()
        {
            if (shutter) Destroy(shutter);
            if (Current == this) Current = null;
        }
    }
}
