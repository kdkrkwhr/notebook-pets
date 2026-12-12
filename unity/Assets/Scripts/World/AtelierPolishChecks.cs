#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Cue = NoteBuddy.UnityGame.AtelierSynth.Cue;

namespace NoteBuddy.UnityGame
{
    public static class AtelierPolishChecks
    {
        private const string Pending = "NoteBuddy.AtelierPolishChecks";
        private static IEnumerator checks;
        private static int lastFrame = -1;

        public static void Run()
        {
            if (!Application.isBatchMode || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE")))
                throw new InvalidOperationException("Use a disposable notebook in batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.update += Advance;

        private static void Advance()
        {
            if (!Application.isPlaying || Time.frameCount < 2 || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (SessionState.GetBool(Pending, false))
            {
                SessionState.EraseBool(Pending);
                Time.captureDeltaTime = 1f/60;
                checks = Check();
            }
            if (checks == null) return;
            try
            {
                if (checks.MoveNext()) return;
                checks = null;
                Debug.Log("Atelier polish checks passed.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                checks = null;
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Require(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
        }

        private static IEnumerator Check()
        {
            var synth = new AtelierSynth();
            var samples = new AudioClip[(int)Cue.Count];
            for (int i = 0; i < samples.Length; i++)
            {
                var clip = samples[i] = synth[(Cue)i];
                Require(clip && synth[(Cue)i] == clip && clip.channels == 1, "Sound cache mismatch " + (Cue)i);
                var data = new float[clip.samples];
                Require(clip.GetData(data, 0), "Cannot read " + clip.name);
                float peak = 0, energy = 0;
                foreach (float sample in data)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                    energy += sample * sample;
                }
                float rms = Mathf.Sqrt(energy/data.Length);
                Require(peak < .95f && rms > .015f && Mathf.Abs(data[0]) < .001f && Mathf.Abs(data[data.Length-1]) < .001f,
                    "Silence, clipping or a discontinuous edge on " + clip.name);
                Debug.Log($"{clip.name} peak={peak:F3}, rms={rms:F3}, duration={clip.length:F3}");
            }
            synth.Release();
            yield return null;
            Require(Array.TrueForAll(samples, clip => !clip), "Generated clips survived their owner");
            Require(AtelierMotion.Bounce(0,.1f) < 1 && AtelierMotion.Bounce(.13f,.1f) > 1 &&
                AtelierMotion.Bounce(.5f,.1f) == 1, "Missing bounce or unstable final size");
            var counter = new AtelierMotion.Counter();
            counter.Sync(11);
            counter.Sync(68);
            Require(counter.Value == 11 && counter.Gained, "Counter skipped the initial value");
            // Repaint animations use unscaled time, independent of captureDeltaTime.
            while (counter.Age < .17f) yield return null;
            counter.Sync(68);
            Require(counter.Value > 11 && counter.Value < 68, "Missing interpolation");
            float shown = counter.Value;
            counter.Sync(93);
            Require(counter.Value == shown, "A second reward interrupted the first with a jump");
            while (counter.Age < .74f) yield return null;
            counter.Sync(93);
            Require(counter.Value == 93 && !counter.Gained, $"Counter did not settle at {counter.Age} s: {counter.Value}");
        }
    }
}
#endif
