#if UNITY_EDITOR || UNITY_STANDALONE_WIN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace NoteBuddy.UnityGame
{
    // Renders the actual gameplay camera offscreen; never injects keyboard or mouse input.
    public static class AtelierArtChecks
    {
        internal const string Recipe = "{\"gait\":\"biped\",\"parts\":[{\"name\":\"Body\",\"joint\":\"body\",\"shape\":\"oval\",\"color\":\"#95b7a6\",\"p\":[0,0.5,0],\"s\":[0.7,1,0.7]}],\"designSource\":\"modular-v1\",\"modular\":{\"baseBody\":\"ChibiBiped\",\"headPart\":\"BabyHorns\",\"backPart\":\"DragonWings\",\"tailPart\":\"DragonTail\",\"primaryColor\":\"#9EC5AB\",\"accentColor\":\"#F4CF91\",\"marking\":\"BellyPatch\",\"sourceSpecies\":\"dragon\",\"sourceElement\":\"wind\"}}";
        private const int Width = 1920, Height = 1080;
        internal static bool Requested => Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-art-check") >= 0 &&
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE")) &&
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NOTEBUDDY_ART_OUTPUT"));

#if UNITY_EDITOR
        public static void Run()
        {
            if (!Requested) throw new InvalidOperationException("Use an isolated art-check profile and output directory in batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool("NoteBuddy.ArtChecks", true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.update += Advance;
        private static IEnumerator checks;
        private static int lastFrame = -1;
        private static void Advance()
        {
            if (!Application.isPlaying || Time.frameCount < 2 || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (SessionState.GetBool("NoteBuddy.ArtChecks", false))
            {
                SessionState.EraseBool("NoteBuddy.ArtChecks");
                var world = new GameObject("Camera checks").AddComponent<HideoutWorld>();
                checks = CaptureScenes(world);
            }
            if (checks == null) return;
            try
            {
                if (checks.MoveNext()) return;
                checks = null;
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { checks = null; Debug.LogException(ex); EditorApplication.Exit(1); }
        }
#endif

        internal static IEnumerator CaptureScenes(HideoutWorld world)
        {
            GameLanguage.SetEnglish(true);
            string dir = Environment.GetEnvironmentVariable("NOTEBUDDY_ART_OUTPUT");
            Directory.CreateDirectory(dir);
            string report = Path.Combine(dir, "timing.csv");
            File.WriteAllText(report, "scene,width,height,median_ms,p95_ms,visible_renderers\n");
            Debug.Log("Art checks on " + SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType);
            var zones = new[] { "yard", "room", "yard", "yard" };
            var labels = new[] { "creek", "workshop", "square", "portal" };
            var positions = new[]{ new HideoutPaths(true).Spawn, new HideoutPaths(false).Spawn, new Vector2(16.1f, -.5f), new Vector2(25.7f, -.70f) };
            world.CanWander = () => false;
#if !ATELIER_BASELINE
            var original = NotebookTheme.Current;
            var notebook = Array.Find(NotebookTheme.All, theme => theme.Id == "notebook");
            notebook.Select();
            world.LightingHour = () => 12f;
            string themes = Path.Combine(dir, "themes.csv");
            File.WriteAllText(themes, "scene,theme,local_hour,night,lantern,exterior,particles,weather,accents\n");
#endif
            for (int i = 0; i < zones.Length; i++)
            {
                world.Open(Recipe, null, zones[i], positions[i].x, positions[i].y, null, "dragon", 1, "wind");
                Camera camera = world.ViewCamera;
                camera.aspect = (float)Width / Height;
                for (int j = 0; j < 45; j++) yield return null;
#if !ATELIER_BASELINE
                while (world.ChangingLight) yield return null;
#endif
                if ((world.CurrentPosition - positions[i]).sqrMagnitude > .001f) throw new InvalidOperationException("Unexpected art-check spawn " + labels[i]);
                Color ambient = RenderSettings.ambientLight, fog = RenderSettings.fogColor;
                bool hadFog = RenderSettings.fog;
                Capture(camera, dir, labels[i], report);
                if (RenderSettings.fogColor != fog || RenderSettings.ambientLight != ambient || hadFog != RenderSettings.fog)
                    throw new InvalidOperationException("The world camera leaked its environment to another camera.");
#if !ATELIER_BASELINE
                if (!world.TryEnterPhotoMode() || !world.PhotoActive) throw new InvalidOperationException("Cannot enter photo mode in " + labels[i]);
                for (int j = 0; j < 30; j++) yield return null;
                Capture(camera, dir, labels[i] + "-photo", report);
                world.ExitPhotoMode();
                {
                    foreach (var hour in new[]{7f,18.25f,23f})
                    {
                        world.LightingHour = () => hour;
                        world.RefreshNotebookBackdrop();
                        while (world.ChangingLight) yield return null;
                        yield return null;
                        Capture(camera,dir,labels[i]+(hour<10f ? "-morning" : hour<20f ? "-dusk" : "-night"),report);
                    }
                    world.LightingHour = () => 12f;
                }
                if (world.PhotoActive) throw new InvalidOperationException("Photo mode did not release the world camera.");
                foreach (var palette in NotebookTheme.All)
                {
                    palette.Select();
                    world.RefreshNotebookBackdrop();
                    while (world.ChangingLight) yield return null;
                    for (int frame=0; frame<12;frame++) yield return null;
                    var visual = world.EnvironmentSample;
                    var sky = world.GetComponentInChildren<DioramaSky>();
                    var scenery = world.GetComponentInChildren<AtelierThemeScenery>();
                    bool outside = zones[i]=="yard";
                    if (!sky || sky.SceneId != palette.Id || visual.Id != palette.Id ||
                        (visual.Light.Night > .99f) != (palette.Id == "night") ||
                        (sky.HasCrescent != (palette.Id == "night")) ||
                        (outside ? !scenery || !scenery.Dressed || scenery.ActiveId!=palette.Id : scenery))
                        throw new InvalidOperationException("Theme was not applied to " + labels[i] + ": " + palette.Id);
                    string label=palette.Id+"-"+labels[i];
                    Capture(camera,dir,label,report);
                    int count=0;
                    if (outside) foreach(var ps in scenery.GetComponentsInChildren<ParticleSystem>()) count+=ps.particleCount;
                    int weather=outside ? scenery.WeatherCount : 0;
                    int accents=outside ? scenery.AccentCount : 0;
                    if (outside && weather+accents==0) throw new InvalidOperationException("Missing ambient effects: "+label);
                    File.AppendAllText(themes, FormattableString.Invariant($"{label},{palette.Id},12,{visual.Light.Night},{visual.Glow},{outside},{count},{weather},{accents}\n"));
                    if (outside && palette.Id=="icekingdom" && (labels[i]=="creek" || labels[i]=="square"))
                    {
                        var motion=CheckFlurry(scenery,label);
                        while (motion.MoveNext()) yield return null;
                    }
                    if (RenderSettings.fogColor != fog || RenderSettings.ambientLight != ambient || hadFog != RenderSettings.fog)
                        throw new InvalidOperationException("Theme leaked through the camera: "+label);
                }
                notebook.Select();
#endif
            }
#if !ATELIER_BASELINE
            original.Select();
#endif
            Debug.Log("Atelier art camera checks passed.");
        }

#if !ATELIER_BASELINE
        private static IEnumerator CheckFlurry(AtelierThemeScenery yard, string label)
        {
            var flakes=yard.transform.Find("Notebook scenery/Outdoor weather").GetComponent<ParticleSystem>();
            var data=new ParticleSystem.Particle[flakes.main.maxParticles];
            var previous=new Dictionary<uint,Vector3>();
            int count=flakes.GetParticles(data);
            for(int i=0;i<count;i++) previous[data[i].randomSeed]=data[i].position;
            var snow=yard.transform.Find("Notebook scenery/Garden icekingdom/Garden relief").GetComponent<MeshFilter>();
            var mesh=snow.sharedMesh;
            var fixedSurface=snow.transform.localToWorldMatrix;
            float start=Time.time;
            while(Time.time-start<1) yield return null;
            int falling=0;
            count=flakes.GetParticles(data);
            for(int i=0;i<count;i++)
                if (previous.TryGetValue(data[i].randomSeed,out var p) && p.y-data[i].position.y>.28f)
                    falling++;
            if (falling<20 || mesh!=snow.sharedMesh || fixedSurface!=snow.transform.localToWorldMatrix)
                throw new InvalidOperationException("Snow motion or accumulation failed: "+label);
            Debug.Log(FormattableString.Invariant($"{label} {falling} falling flakes in {Time.time-start:F3} s, settled cover stable."));
        }
#endif

        internal static void Capture(Camera camera, string dir, string label, string report)
        {
            var target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prior = RenderTexture.active;
            var pixel = new Texture2D(1,1,TextureFormat.RGB24,false);
            var frame = new Texture2D(Width, Height,TextureFormat.RGB24,false);
            var request = new RenderPipeline.StandardRequest {destination = target};
            var times = new double[24];
            try
            {
                // A synchronous one-pixel read finishes GPU work. Exclude first use and PNG encoding.
                var timer = new Stopwatch();
                for (int k = -5; k < times.Length; k++)
                {
                    timer.Restart();
                    RenderPipeline.SubmitRenderRequest(camera,request);
                    RenderTexture.active = target;
                    pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);
                    timer.Stop();
                    if (k >= 0) times[k] = timer.Elapsed.TotalMilliseconds;
                }
                frame.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
                frame.Apply(false);
                var colors = frame.GetPixels32();
                long sum=0, squares=0;
                int missing=0, samples=0;
                for (int i=0;i<colors.Length;i+=19)
                {
                    var c = colors[i];
                    if (c.r>246 && c.g<14 && c.b>246) missing++;
                    int lum=(c.r*54+c.g*183+c.b*19)/256;
                    sum+=lum; squares+=lum*lum; samples++;
                }
                File.WriteAllBytes(Path.Combine(dir,label+".png"),frame.EncodeToPNG());
#if !ATELIER_BASELINE
                if (label == "workshop" || label == "workshop-night")
                    CheckWorkshopLighting(camera, colors, label == "workshop-night");
#endif
                double variance = squares/(double)samples-Math.Pow(sum/(double)samples,2);
                if (missing>8 || variance<50)
                    throw new InvalidOperationException($"Blank or broken shader in {label} ({missing} pink pixels, variance {variance:F2}).");
                Array.Sort(times);
                int renderers=0;
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if(r.enabled && r.isVisible) renderers++;
                File.AppendAllText(report,FormattableString.Invariant($"{label},{Width},{Height},{times[times.Length/2]:F2},{times[(int)(times.Length*.95)]:F2},{renderers}\n"));
            }
            finally
            {
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(frame);
                UnityEngine.Object.Destroy(pixel);
            }
        }

        // Sample the authored glass, linen shade and open notebook in the gameplay view.
        // Average a small patch to tolerate grain, dust and antialiasing.
        private static void CheckWorkshopLighting(Camera camera, Color32[] pixels, bool night)
        {
            Color Sample(Vector3 position)
            {
                var p = camera.WorldToViewportPoint(camera.transform.parent.TransformPoint(position));
                int x = Mathf.RoundToInt(p.x * Width), y = Mathf.RoundToInt(p.y * Height);
                if (x < 4 || x >= Width-4 || y < 4 || y >= Height-4)
                    throw new InvalidOperationException("Workshop light outside the frame.");
                Color sum = Color.clear;
                for (int j = -4; j <= 4; j++)
                    for (int i = -4; i <= 4; i++) sum += (Color)pixels[(y+j)*Width+x+i];
                return sum / 81f;
            }
            var glass = Sample(new Vector3(-4.73f, 2.43f, .55f));
            var quilt = Sample(AtelierRoom.Bedside + new Vector3(-2.89f, 1.026f, .28f));
            var shade = Sample(AtelierRoom.ReadingLamp + new Vector3(.13f, .22f, -.31f));
            var page = Sample(AtelierRoom.Desk + new Vector3(2.22f, 1.14f, 2.26f));
            // Look under the left half of the desk, clear of the stool.
            var floor = Sample(AtelierRoom.Desk + new Vector3(1.28f, 0, 2.12f));
            Debug.Log($"Workshop lighting (night={night}) glass {glass}, quilt {quilt}, shade {shade}, paper {page}, floor {floor}");
            bool lit = night
                ? shade.r > .72f && shade.r - shade.b > .20f && page.r > .69f && page.r - floor.r > .18f
                : glass.grayscale > .76f && quilt.grayscale > .51f;
            if (!lit)
                throw new InvalidOperationException("The active workshop light source is too dim or missing.");
        }
    }
}
#endif
