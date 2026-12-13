#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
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
            var previousTheme = NotebookTheme.Current;
            Array.Find(NotebookTheme.All, theme => theme.Id=="notebook").Select();
            foreach (var theme in NotebookTheme.All)
            {
                var hud = theme.Hud;
                Require(Mathf.Abs(hud.Text.grayscale - hud.Face.grayscale) > .44f &&
                    Mathf.Abs(hud.Text.grayscale - hud.Hover.grayscale) > .4f &&
                    Mathf.Abs(hud.Hint.grayscale - hud.Well.grayscale) > .30f,
                    "Lost HUD contrast in " + theme.Id);
            }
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
            // Reopening the spread at different frame times must reuse text scales.
            var scales = new HashSet<float>();
            for (int i = 0; i <= 4000; ++i)
            {
                float elapsed = i / 10000f;
                float scale = AtelierMotion.Bounce(elapsed, .04f, snapScale: true);
                Require(Mathf.Abs(scale - AtelierMotion.Bounce(elapsed, .04f)) <= 1f / 2048,
                    "The spread moved too far from its opening curve");
                scales.Add(scale);
            }
            Require(scales.Count <= 52 && AtelierMotion.Bounce(.4f, .04f, snapScale: true) == 1f,
                $"Expected at most 52 spread scales and an exact resting size, got {scales.Count} scales");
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

            string folder = Environment.GetEnvironmentVariable("NOTEBUDDY_POLISH_CAPTURES");
            string report = null;
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                report = Path.Combine(folder, "timing.csv");
                File.WriteAllText(report, "scene,width,height,median_ms,p95_ms,visible_renderers\n");
            }
            for (int i=0; i<3; i++)
            {
                var cycle = CheckScene(i, i == 0 ? folder : null, report);
                while (cycle.MoveNext()) yield return null;
            }
            previousTheme.Select();
        }

        private static IEnumerator CheckEnvironment(HideoutWorld world,DioramaSky sky,List<Object> owner,bool thorough)
        {
            var yard=world.GetComponentInChildren<AtelierThemeScenery>();
            var container=yard.transform.Find("Notebook scenery");
            var anchor=world.BuddyAnchor;
            var position=world.CurrentPosition;
            var porch=container.Find("Porch light").GetComponent<Light>();
            var weather=container.Find("Outdoor weather").GetComponent<ParticleSystem>();
            var overlay=container.Find("Meadow tones").GetComponent<MeshRenderer>();
            void Select(string id)
            {
                Array.Find(NotebookTheme.All,t=>t.Id==id).Select();
                world.RefreshNotebookBackdrop();
                Require(yard.ActiveId==id && sky.SceneId==id && world.EnvironmentSample.Id==id,
                    "Mismatched theme target: "+id);
            }
            IEnumerator Settle()
            {
                float until=Time.unscaledTime+1.2f;
                while (world.ChangingLight && Time.unscaledTime<until) yield return null;
                Require(!world.ChangingLight,"A clock or zone update restarted the transition.");
                yield return null;
            }

            Require(NotebookTheme.All.Length==7,"Expected seven notebook palettes.");
            foreach(var entry in NotebookTheme.All)
            {
                foreach(float hour in new[]{0f,12f})
                {
                    var h=AtelierWorldTheme.Hour(entry.Id,hour,-1);
                    Require(h==(entry.Id=="night" ? 23 : hour),"Wrong auto hour: "+entry.Id);
                    var noon=AtelierWorldTheme.At(entry.Id,AtelierDaylight.At(12),true);
                    Require(noon.Glow==0 && noon.Light.Night==0,"Noon preview left lamps enabled: "+entry.Id);
                }
            }

            if (thorough)
            {
                Select("night");
                var step=Settle();
                while(step.MoveNext()) yield return null;
                Require(sky.HasCrescent && porch.enabled && world.EnvironmentSample.Light.Night==1,"Quiet Night failed at local noon.");
                foreach (float hour in new[]{7f,12f,18.25f,23f,-1f})
                {
                    world.CycleDaylight();
                    step=Settle();
                    while(step.MoveNext()) yield return null;
                    var expected=AtelierDaylight.At(hour<0 ? 23 : hour);
                    var actual=world.EnvironmentSample.Light;
                    Require(world.PreviewingHour==(hour>=0) && actual.SunTint==expected.SunTint &&
                        actual.Night==expected.Night && sky.HasCrescent==(hour<0 || hour==23) &&
                        porch.enabled==(hour!=12),"F6 at "+hour);
                    if (hour!=12) continue;
                    Select("night");
                    Require(world.PreviewingHour && !world.ChangingLight,"Same theme reset the preview.");
                    Require(world.TryEnterPhotoMode() && world.PreviewingHour,"Photo mode interrupted F6.");
                    world.ExitPhotoMode();
                }
                world.CycleDaylight();
                Select("icekingdom");
                step=Settle();
                while(step.MoveNext()) yield return null;
                Require(!world.PreviewingHour && !sky.HasCrescent && !porch.enabled && yard.WeatherCount>30,
                    "Snow did not replace night and clear the preview.");
                var flakes=new ParticleSystem.Particle[weather.main.maxParticles];
                var positions=new Dictionary<uint,Vector3>();
                int live=weather.GetParticles(flakes);
                for(int i=0;i<live;i++) positions[flakes[i].randomSeed]=flakes[i].position;
                float start=Time.time;
                while(Time.time-start<1f) yield return null;
                live=weather.GetParticles(flakes);
                int fallen=0;
                for(int i=0;i<live;i++)
                    if (positions.TryGetValue(flakes[i].randomSeed,out var old) && old.y-flakes[i].position.y>.25f)
                        fallen++;
                Require(fallen>20,"Snow particles stopped or moved with the camera.");
                Require(world.TryEnterPhotoMode() && yard.Dressed && yard.WeatherCount>0,"No snow in photos.");
                world.ExitPhotoMode();
                world.EnterDesktop(world.ViewCamera.pixelRect.center);
                yield return null;
                Require(!yard.Dressed && !sky.isActiveAndEnabled && yard.WeatherCount==0 &&
                    world.ViewCamera.backgroundColor.a==0,"Weather leaked to desktop.");
                world.ExitDesktop();
                yield return null;
                yield return null;
                Require(yard.Dressed && yard.WeatherCount>0 && sky.isActiveAndEnabled,"Weather did not resume.");
                live=weather.GetParticles(flakes);
                positions.Clear();
                for(int i=0;i<live;i++) positions[flakes[i].randomSeed]=flakes[i].position;
                Select("hellgate");
                Require(yard.WeatherCount==0,"First theme switch retained snow: "+yard.WeatherCount);
                yield return null; // Schedule actual embers and bubbles, not just a change of ID.
                Select("sunkenpalace");
                yield return null;
                Require(yard.WeatherCount>0,"Missing bubbles during rapid switch.");
                Select("notebook");
                Require(yard.WeatherCount==0,"Rapid switch retained bubbles.");
                start=Time.time;
                while (Time.time-start<1f) yield return null;
                step=Settle();
                while(step.MoveNext()) yield return null;
                Require(!sky.HasCrescent && !overlay.enabled && !porch.enabled,
                    $"Fast switch: moon={sky.HasCrescent}, grass={overlay.enabled}, porch={porch.enabled}, night={world.EnvironmentSample.Light.Night}, ground={world.EnvironmentSample.Ground.a}.");
                live=weather.GetParticles(flakes);
                for(int i=0;i<live;i++)
                    Require(!positions.ContainsKey(flakes[i].randomSeed),"Snow survived rapid switches to notebook.");
                Require(live>0 && live<=18,"Unexpected number of leaves after fast switch: "+live);
                Debug.Log($"Theme clock, reset, photo, desktop and snowfall passed ({fallen} descending particles).");
            }

            HashSet<Object> Snapshot()
            {
                var assets=new List<Object>();
                yard.CollectAssets(assets);
                sky.CollectAssets(assets);
                return new HashSet<Object>(assets);
            }
            int parts=0,systems=0;
            HashSet<Object> first=null;
            for(int round=0;round<=(thorough ? 10 : 0);round++)
            {
                foreach (var item in NotebookTheme.All)
                {
                    Select(item.Id);
                    yield return null;
                }
                var current=Snapshot();
                int nodes=container.GetComponentsInChildren<Transform>(true).Length;
                int streams=container.GetComponentsInChildren<ParticleSystem>(true).Length;
                if (round==0)
                {
                    parts=nodes; systems=streams; first=current;
                    owner.AddRange(current);
                }
                Require(parts==nodes && systems==streams && first.SetEquals(current),"Resources grew after theme sweep "+round);
            }
            Require(!container.GetComponentInChildren<Collider>(true) && !sky.GetComponentInChildren<Collider>(true) &&
                position==world.CurrentPosition && anchor==world.BuddyAnchor, "Changing themes affected physics or the buddy.");
            if (thorough) Debug.Log($"10 theme sweeps passed: {parts} nodes, {systems} particle systems, {first.Count} cached assets.");
            if (thorough)
            {
                Select("icekingdom");
                world.CycleDaylight();
                world.CycleDaylight();
                world.UseDoor();
                float end=Time.time+10;
                while (world.Zone!="room" && Time.time<end) yield return null;
                Require(world.Zone=="room" && !yard.Dressed && yard.WeatherCount==0 && world.PreviewingHour,
                    "Door failed to retain the preview or snow entered the cottage.");
                world.UseDoor();
                end=Time.time+10;
                while (world.Zone!="yard" && Time.time<end) yield return null;
                yield return null;
                Require(world.Zone=="yard" && world.PreviewingHour && yard.Dressed && yard.WeatherCount>0 &&
                    world.BuddyAnchor==anchor, "Door did not return to the same snowy world and buddy.");
                Debug.Log("Winter door round trip preserved F6, cleared indoor weather and restored snow.");
            }
            Select("notebook");
            var reset=Settle();
            while(reset.MoveNext()) yield return null;
        }

        private static IEnumerator CheckScene(int pass, string folder, string report)
        {
            var scene = SceneManager.CreateScene("Polish checks " + pass);
            var root = new GameObject("Disposable home");
            SceneManager.MoveGameObjectToScene(root, scene);
            var world = root.AddComponent<HideoutWorld>();
            var bubble = root.AddComponent<PetSpeechBubbleUI>();
            world.LightingHour = () => 12f;
            world.CanWander = () => false;
            world.Open(AtelierArtChecks.Recipe, null, "room", -.25f, 2.12f, null, "dragon", 1, "wind");
            var camera = world.ViewCamera;
            camera.aspect = 16f / 9;
            bubble.Bind(camera, () => world.BubbleAnchorPosition);
            var effects = root.GetComponentInChildren<PetCareEffects>();
            var owner = new List<Object>();
            // The empty check scene has no listener from the normal Notebook camera.
            root.AddComponent<AudioListener>();
            var audio = root.AddComponent<AtelierAudio>();
            var sources = audio.GetComponents<AudioSource>();
            foreach (var source in sources)
            {
                source.mute = true;
                owner.Add(source);
            }
            int initialCount = owner.Count;
            audio.PlaybackStarted += clip => { if (clip && !owner.Contains(clip)) owner.Add(clip); };
            for (int i=0; i<2; i++)
            {
                audio.Click();
                audio.Bubble();
                audio.Dialogue(true);
                audio.Dialogue(false);
                audio.Coin();
                audio.Care("pet");
                audio.Babble(false);
                audio.Shutter();
                audio.Hit(false);
                audio.Hit(true);
            }
            Require(owner.Count - initialCount == (int)Cue.Count - 1 && sources.Length == 6 &&
                audio.GetComponents<AudioSource>().Length == sources.Length, "One-shot cache grew or a cue was missing");
            var grade = camera.GetComponentInChildren<Volume>();
            Require(grade && grade.profile != grade.sharedProfile, "Shared grade was modified");
            owner.Add(grade.profile);
            owner.AddRange(grade.profile.components);
            yield return null;

            var sky = root.GetComponentInChildren<DioramaSky>();
            Require(sky && !sky.GetComponentInChildren<Collider>(), "Sky interferes with floor picking");
            var dome = sky.transform.Find("Sky dome").GetComponent<MeshRenderer>();
            var gradient = (Texture2D)dome.sharedMaterial.mainTexture;
            Require(gradient.GetPixel(0, 0) != gradient.GetPixel(0, gradient.height/2) &&
                gradient.GetPixel(0, gradient.height-1) != gradient.GetPixel(0, gradient.height/2), "Flat sky");
            owner.Add(gradient);
            foreach (var renderer in sky.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                if (!owner.Contains(mesh)) owner.Add(mesh);
                if (!owner.Contains(renderer.sharedMaterial)) owner.Add(renderer.sharedMaterial);
            }
            var master = camera.GetComponent<AtelierVisualMaster>();
            master.ApplyTheme(AtelierWorldTheme.At("notebook", AtelierDaylight.At(22)));
            var lamp = Array.Find(root.GetComponentsInChildren<Light>(), l => l.name == "Bedside lamp");
            sky.ApplyTheme(AtelierWorldTheme.At("notebook", AtelierDaylight.At(22)));
            var stars = sky.transform.Find("Night sky").gameObject;
            Require(lamp && lamp.enabled && lamp.intensity > 0 && stars.activeSelf, "Missing room or sky lighting");
            master.ApplyTheme(AtelierWorldTheme.At("notebook", default));
            sky.ApplyTheme(AtelierWorldTheme.At("notebook", default));
            Require(!lamp.enabled && !stars.activeSelf, "A bedside light or stars stayed on at noon");
            var normalSize = camera.orthographicSize;
            var start = world.CurrentPosition;
            var contact = world.BuddyAnchor.Find("Pet contact shadow");
            Require(contact && contact.GetComponent<MeshRenderer>().enabled, "No player contact shadow");
            var contactPaint = contact.GetComponent<MeshRenderer>().sharedMaterial;
            owner.Add(contactPaint);
            owner.Add(contact.GetComponent<MeshFilter>().sharedMesh);
            var initialScale = contact.localScale;
            var initialAlpha = contactPaint.color.a;
            var initialFoot = contact.position;
            int commits = 0;
            Require(world.BeginCare("pet", () => { commits++; world.FinishCare(true); }), "Cannot start petting");
            for (int i=0; i<23; i++) yield return null;
            Require(effects.ActiveCount(PetCareEffects.Symbol.Heart) > 0 && camera.orthographicSize < normalSize &&
                world.CurrentPosition == start, "Petting lost hearts, framing or feet");
            if (!string.IsNullOrEmpty(folder)) AtelierArtChecks.Capture(camera, folder, "pet", report);
            for (int i=0; i<45; i++) yield return null;
            Require(commits == 1 && !world.InteractionBusy, "Presentation changed the number of care requests");
            if (pass == 0)
            {
                foreach (string action in new[] { "play", "sleep", "feed", "snack" })
                {
                    int previous = commits;
                    bool seen = false, spark = false, airborne = false;
                    var icon = action == "sleep" ? PetCareEffects.Symbol.Sleep : PetCareEffects.Symbol.Note;
                    Require(world.BeginCare(action, () => { commits++; world.FinishCare(true); }), "Cannot start " + action);
                    for (int f=0; f<600 && world.InteractionBusy; f++)
                    {
                        yield return null;
                        if (action == "play" && contact.localScale.x < initialScale.x*.90f &&
                            contactPaint.color.a < initialAlpha*.85f && Vector3.Distance(initialFoot, contact.position) < .001f)
                            airborne = true;
                        spark |= effects.ActiveCount(PetCareEffects.Symbol.Spark) > 0;
                        if (!seen && effects.ActiveCount(icon) > 0)
                        {
                            seen = true;
                            if (!string.IsNullOrEmpty(folder))
                            {
                                for (int j=0; j<19; j++) yield return null;
                                AtelierArtChecks.Capture(camera, folder, action, report);
                            }
                        }
                    }
                    Require(seen && (action == "sleep" || spark) && (action != "play" || airborne) &&
                        commits == previous+1 && !world.InteractionBusy,
                        $"Care feedback {action} seen={seen} spark={spark} airborne={airborne} commits={commits}");
                }
            }
            bubble.Thinking();
            for (int i=0; i<14; i++) yield return null;
            if (!string.IsNullOrEmpty(folder)) AtelierArtChecks.Capture(camera, folder, "thinking", report);
            bubble.Dismiss();

            world.Open(AtelierArtChecks.Recipe, null, "yard", -.88f, 2.46f, null, "dragon", 1, "wind");
            var village = root.GetComponentInChildren<AtelierVillageBuilder>();
            var sweep = CheckEnvironment(world,sky,owner,pass==0);
            while (sweep.MoveNext()) yield return null;
            var actors = village.GetComponentsInChildren<PetVisualEnhancer>();
            Require(actors.Length == 6, "Missing resident shadows during unload test");
            foreach (var actor in actors)
            {
                var patch = actor.transform.Find("Pet contact shadow");
                owner.Add(patch.GetComponent<MeshRenderer>().sharedMaterial);
                owner.Add(patch.GetComponent<MeshFilter>().sharedMesh);
            }
            var cards = village.GetComponentsInChildren<PetBalloonPaper>(true);
            Require(cards.Length == 12, "The six prompts should reuse one paper and keycap per site");
            owner.AddRange(cards);
            world.Open(AtelierArtChecks.Recipe, null, "room", -.25f, 2.12f, null, "dragon", 1, "wind");
            var item = new HousingItem { id="oliver-writing-table", label="Check table", zone="room", width=2, depth=2, count=1 };
            var placed = new HousingPlacement { key="placed", itemId="oliver-writing-table", zone="room", x=5, z=5, rotation=90 };
            world.SetHousing(new HousingState { items = new[] { item }, placements = new[] { placed } });
            var table = Array.Find(root.GetComponentsInChildren<MeshRenderer>(), r => r.name == "Check table");
            Require(table && !root.GetComponentInChildren<AtelierMotes>(), "A saved table replayed its landing");
            var rest = table.transform.localPosition;
            var size = table.transform.localScale;
            world.BeginHousingEdit(_ => { throw new InvalidOperationException("A preview saved a placement"); });
            world.SelectHousingItem("table");
            world.RotateHousing();
            for (int i=0; i<7; i++) yield return null;
            if (!string.IsNullOrEmpty(folder)) AtelierArtChecks.Capture(camera, folder, "rotate", report);
            world.EndHousingEdit();
            world.LandFurniture(placed);
            Require(table.transform.localPosition.y > rest.y, "No anticipation on the table");
            var dust = root.GetComponentInChildren<AtelierMotes>();
            Require(dust && dust.name == "Placement dust", "Missing placement emitter");
            var puff = dust.GetComponent<ParticleSystem>();
            for (int frame=0; frame<60 && puff.particleCount == 0; frame++) yield return null;
            Require(puff.particleCount > 0, $"No placement dust, table height {table.transform.localPosition.y-rest.y}");
            if (!string.IsNullOrEmpty(folder)) AtelierArtChecks.Capture(camera, folder, "dust", report);
            for (int frame=0; frame<60 && (table.transform.localPosition != rest ||
                table.transform.localScale != size); frame++) yield return null;
            Require(table.transform.localPosition == rest && table.transform.localScale == size,
                "Furniture animation changed its final footprint");

            var kinds = (PetCareEffects.Symbol[])Enum.GetValues(typeof(PetCareEffects.Symbol));
            for (int cycle = 0; cycle < 120; cycle++)
            {
                foreach (var kind in kinds)
                    if (kind != PetCareEffects.Symbol.Dot)
                        effects.Emit(kind, world.BubbleAnchorPosition, camera);
                effects.Step(.2f, camera);
                if (cycle % 20 == 0) yield return null;
            }
            effects.Clear();
            Require(effects.transform.childCount == kinds.Length - 1, "Unbounded emotion renderers");
            foreach (var renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                owner.Add(renderer);
                if (renderer.GetComponentInParent<AtelierMotes>() ||
                    renderer.GetComponentInParent<PetCareEffects>() == effects)
                    owner.Add(renderer.sharedMaterial);
                if (renderer.GetComponentInParent<PetCareEffects>())
                {
                    Require(renderer.mesh && renderer.mesh.isReadable, "Particle mesh lost CPU data: " + renderer.name);
                    owner.Add(renderer.mesh);
                }
            }
            int maxObjects = root.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 12; i++)
            {
                Require(world.TryEnterPhotoMode(), "Photo loop refused entry");
                world.AdjustPhotoCamera(new Vector2(12,4), .5f, -14);
                for (int f=0; f<10 && world.PhotoRoll >= 0; f++) yield return null;
                Require(world.PhotoRoll < 0 && world.PhotoRoll > -14, "Tilt did not interpolate");
                world.ExitPhotoMode();
            }
            Require(root.GetComponentsInChildren<Transform>(true).Length == maxObjects,
                "Photo mode retained additional scene objects");
            var unload = SceneManager.UnloadSceneAsync(scene);
            while (!unload.isDone) yield return null;
            yield return null;
            Require(ReferenceEquals(AtelierAudio.Current, null), "Audio owner survived scene unload");
            foreach (var itemRef in owner) Require(!itemRef, "Retained runtime asset: " + itemRef);
            Debug.Log($"Polish pass {pass+1}: 1200 emissions, 12 photo entries, {owner.Count} tracked references released");
        }
    }
}
#endif
