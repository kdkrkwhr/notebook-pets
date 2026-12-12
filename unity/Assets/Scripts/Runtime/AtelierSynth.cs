using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Short mono sounds, baked once per audio owner. The synthesis never runs
    // on the audio thread or touches the game's random sequence.
    internal sealed class AtelierSynth
    {
        internal enum Cue { Click, Bubble, Chirp, Question, Pet, Coin, Impact, Heavy, Shutter, Welcome, Farewell, Count }
        private const int Rate = 44100;
        private const float Tau = 2f * Mathf.PI;
        private readonly AudioClip[] bank = new AudioClip[(int)Cue.Count];

        internal AudioClip this[Cue cue] => bank[(int)cue];

        internal AtelierSynth()
        {
            Render(Cue.Click, "sfx_ui_click", .14f, t =>
                Mallet(t, 617, 42) * .58f + Mallet(t-.012f, 932, 61) * .21f);
            Render(Cue.Bubble, "sfx_bubble_pop", .16f, t =>
                Voice(t, .126f, 415, 906, .03f) * .48f + Mallet(t-.041f, 1396, 64) * .15f);
            Render(Cue.Chirp, "sfx_buddy_chirp", .34f, t =>
                .42f * Voice(t, .133f, 506, 638, .2f) + .46f * Voice(t-.14f, .18f, 588, 426, .32f));
            Render(Cue.Question, "sfx_buddy_question", .37f, t =>
                .4f * Voice(t, .125f, 510, 441, .3f) + .46f * Voice(t-.146f, .208f, 455, 774, .18f));
            Render(Cue.Pet, "sfx_pet", .68f, t =>
                .44f * Mallet(t, 523.25f, 14) + .4f * Mallet(t-.108f, 659.25f, 13)
                + .43f * Mallet(t-.226f, 783.99f, 11) + .18f * Voice(t-.28f, .31f, 394, 520, .17f));
            Render(Cue.Coin, "sfx_coin", .52f, t =>
                .42f * Mallet(t, 1046.5f, 19) + .43f * Mallet(t-.087f, 1568, 13)
                + .13f * Mallet(t-.091f, 2093, 17));
            // A rising wooden dyad starts an exchange. Its quieter descending
            // answer distinguishes a farewell from a second service request.
            Render(Cue.Welcome, "sfx_dialogue_welcome", .41f, t =>
                .37f*Mallet(t, 493.88f, 19) + .32f*Mallet(t-.074f, 739.99f, 15) +
                .27f*Voice(t-.055f, .22f, 382f, 571f, .18f));
            Render(Cue.Farewell, "sfx_dialogue_farewell", .47f, t =>
                .29f*Mallet(t, 659.25f, 18) + .36f*Mallet(t-.102f, 493.88f, 13) +
                .19f*Voice(t-.07f, .21f, 529f, 379f, .24f));
            var random = new System.Random(183);
            float Noise() => (float)(random.NextDouble() * 2 - 1);
            Render(Cue.Impact, "sfx_impact", .26f, t => Impact(t, 178f, Noise()));
            Render(Cue.Heavy, "sfx_guardian_hit", .34f, t =>
                Impact(t, 119f, Noise()) + .19f * Mallet(t-.018f, 74, 14));
            Render(Cue.Shutter, "sfx_photo_shutter", .17f, t =>
            {
                float snap = t < .057f ? t : t - .057f;
                float tone = t < .057f ? 1060 : 680;
                float level = Mathf.Min(1, snap * 1800) * Mathf.Exp(-snap * 74f);
                return level * (.33f * Noise() + .31f * Mathf.Sin(tone * Tau * snap));
            });
        }

        private static float Mallet(float t, float hz, float decay)
        {
            if (t < 0) return 0;
            float phase = Tau * hz * t;
            // Inharmonic overtones decay first, leaving the warm fundamental.
            float sustain = Mathf.Exp(-decay * t);
            return Mathf.Min(1f, t*680) * sustain * (Mathf.Sin(phase) +
                .31f * sustain * Mathf.Sin(phase*3.94f) + .12f * sustain*sustain * Mathf.Sin(phase*6.12f));
        }

        private static float Voice(float t, float duration, float from, float to, float vibrato)
        {
            if (t < 0 || t >= duration) return 0;
            float u = t / duration;
            float phase = Tau * t * (from + (to-from)*u*.5f) + vibrato*Mathf.Sin(8f*Tau*t);
            float envelope = Mathf.Sin(Mathf.PI*u);
            return envelope * envelope * (Mathf.Sin(phase + .34f*Mathf.Sin(phase*2f)) + .18f*Mathf.Sin(phase*3f));
        }

        private static float Impact(float t, float hz, float noise)
        {
            float snap = .38f * noise * Mathf.Exp(-83f*t);
            float low = Mathf.Sin(Tau*hz*(t*.56f + .018f*(1f-Mathf.Exp(-43f*t))));
            return .87f * Mathf.Min(1, t*1200) * (snap + .65f * low * Mathf.Exp(-21f*t));
        }

        private void Render(Cue cue, string name, float seconds, Func<float, float> sample)
        {
            var data = new float[Mathf.CeilToInt(Rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float fade = Mathf.Clamp01((data.Length - i - 1) / 180f);
                data[i] = Mathf.Clamp(sample(i / (float)Rate), -.93f, .93f) * fade;
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            bank[(int)cue] = clip;
        }

        internal void Release()
        {
            for (int i = 0; i < bank.Length; i++)
            {
                if (bank[i]) UnityEngine.Object.Destroy(bank[i]);
                bank[i] = null;
            }
        }
    }
}
