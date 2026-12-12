using System;
using UnityEngine;
using Cue = NoteBuddy.UnityGame.AtelierSynth.Cue;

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
        private AtelierSynth synth;
        private float nextChirp;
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
            synth = new AtelierSynth();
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

        internal void Shutter() => OneShot(synth[Cue.Shutter], .65f);
        public void Click() => OneShot(synth[Cue.Click] ?? click, .43f);
        public void Bubble() => OneShot(synth[Cue.Bubble] ?? bubble, .39f);
        internal void Coin() => OneShot(synth[Cue.Coin], .52f);
        internal void Dialogue(bool welcome) => OneShot(synth[welcome ? Cue.Welcome : Cue.Farewell], .49f);
        internal void Hit(bool guardian) => OneShot(synth[guardian ? Cue.Heavy : Cue.Impact], guardian ? .74f : .60f);

        internal void Babble(bool question)
        {
            if (Time.unscaledTime < nextChirp) return;
            nextChirp = Time.unscaledTime + .55f;
            OneShot(synth[question ? Cue.Question : Cue.Chirp], .37f);
        }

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
                case "pet": OneShot(synth[Cue.Pet] ?? pet, .68f); break;
                case "play": OneShot(play, .68f); break;
                case "sleep": OneShot(sleep, .6f); break;
            }
        }

        private void OnDestroy()
        {
            if (effects) effects.Stop();
            synth?.Release();
            if (Current == this) Current = null;
        }
    }
}
