#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    public static class VillageChecks
    {
        private const string Pending = "NoteBuddy.VillageChecks";
        private const string Recipe = "{\"gait\":\"biped\",\"parts\":[{\"name\":\"Body\",\"joint\":\"body\",\"shape\":\"oval\",\"color\":\"#7895BB\",\"p\":[0,0.5,0],\"s\":[0.7,1,0.7]}],\"designSource\":\"modular-v1\",\"modular\":{\"baseBody\":\"ChibiBiped\",\"headPart\":\"BabyHorns\",\"backPart\":\"BackSpines\",\"tailPart\":\"DragonTail\",\"primaryColor\":\"#7895BB\",\"accentColor\":\"#F4D089\",\"marking\":\"BellyPatch\",\"sourceSpecies\":\"dragon\",\"sourceElement\":\"wind\"}}";
        private static IEnumerator checks;
        private static int lastFrame;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run VillageChecks in batch mode.");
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
                Time.captureDeltaTime = 1f / 15;
                checks = CheckWorld();
            }
            if (checks == null) return;
            try
            {
                if (checks.MoveNext()) return;
                checks = null;
                Debug.Log("Atelier Village checks passed.");
                EditorApplication.Exit(0);
            }
            catch (Exception e) { checks = null; Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static IEnumerator CheckWorld()
        {
            var world = new GameObject("Village checks").AddComponent<HideoutWorld>();
            var paths = new HideoutPaths(true);
            Vector2 saved = default;
            void Open(Vector2 point, string zone = "yard")
            {
                world.Open(Recipe, null, zone, point.x, point.y, (s,x,z) => saved = new Vector2(x,z), "dragon", 1, "wind");
                Require(world.CurrentPosition == point, "Reopened at wrong coordinates: " + point);
                world.ViewCamera.enabled = false;
                world.ViewCamera.aspect = 16f / 9;
                Physics.SyncTransforms();
            }

            Open(new Vector2(16.1f, -.5f));
            var village = world.GetComponentInChildren<AtelierVillageBuilder>();
            Require(village && village.Targets.Count == 6 && village.Targets.Select(s => s.Role).Distinct().Count() == 6,
                "Expected six distinct interactable sites.");
            var allActors = village.GetComponentsInChildren<VillageNpcInteractable>();
            var residents = allActors.Except(village.Targets).ToArray();
            Require(village.Targets.Count(s => s.HasActor) == 4 && residents.Length == 2 && residents.All(s => s.HasActor),
                "Expected four working NPCs and two walking residents.");
            var actors = allActors.Where(s => s.HasActor).Select(s => s.GetComponentInChildren<RecipeBuddy>()).ToArray();
            Require(actors.Length == 6 && actors.All(a => a), "Missing resident model");
            foreach (var actor in actors)
            {
                var contact = actor.transform.Find("Pet contact shadow");
                var floor = actor.GetComponentInParent<Scenery>();
                var sampled = floor.SampleFloor(actor.transform.parent.localPosition, out var normal);
                Require(contact && contact.parent == actor.transform && contact.GetComponent<MeshRenderer>().enabled &&
                    contact.GetComponent<MeshFilter>().sharedMesh.vertexCount == 8 &&
                    Mathf.Abs(contact.localScale.x-contact.localScale.z) < .0001f &&
                    Mathf.Abs(actor.transform.position.y - floor.transform.TransformPoint(sampled).y) < .004f &&
                    Vector3.Dot(contact.up, floor.transform.TransformDirection(normal)) > .999f,
                    "Unseated resident or contact patch at " + actor.transform.parent.name);
            }
            Require(VillageLayout.PavingRise(VillageLayout.Sites[(int)VillageRole.Mayor]) > .05f &&
                actors.Any(a => a.transform.Find("Pet contact shadow").up.x < -.25f),
                "Missing plaza or ramp contact");
            bool independentLooks = false;
            var starts = residents.Select(s => s.Position).ToArray();
            var moved = new bool[residents.Length];
            for (int i = 0; i < 95; i++)
            {
                yield return null;
                for (int j=1; j<actors.Length; j++)
                    independentLooks |= Mathf.Abs(actors[j].Animator.Gaze.x - actors[0].Animator.Gaze.x) > .3f;
                for (int r = 0; r < moved.Length; r++)
                    moved[r] |= Vector2.Distance(starts[r], residents[r].Position) > .35f;
            }
            Require(moved.All(m => m), "Each resident should actually walk.");
            foreach (var resident in residents)
            {
                var actor = resident.GetComponentInChildren<RecipeBuddy>();
                Require(Mathf.Abs(actor.transform.localPosition.y - VillageLayout.PavingRise(resident.Position)) < .001f,
                    "A walking resident lost ground contact");
            }
            Require(independentLooks,
                "The crowd is looking around in lockstep");
            var lights = village.GetComponentsInChildren<Light>();
            var lamps = lights.Where(l => l.name == "Village lantern" || l.name == "Fountain light").ToArray();
            Require(lights.Any(l => l.name == "Amethyst portal light" && l.intensity > 0), "No portal illumination");
            var accents = village.GetComponentsInChildren<ParticleSystem>();
            foreach (var label in new[] { "Lantern halos and moths", "Portal stardust", "Fountain spray", "Portal motes" })
                Require(accents.Any(effect => effect.name == label && effect.particleCount > 0), "Missing effect " + label);
            Require(lamps.Count(l=>l.name=="Village lantern") == 5 && lamps.Count(l=>l.name=="Fountain light")==1,"Missing plaza lights.");
            foreach(float hour in new[]{0f,5f,6.5f,8f,12f,17f,18.25f,20f,24f})
            {
                var daylight = AtelierDaylight.At(hour);
                village.SetDaylight(daylight);
                Require(lamps.All(l=>l.enabled==(daylight.LanternGlow>.001f)), "Lamp state at "+hour);
                Require(Mathf.Abs(daylight.LanternGlow-AtelierDaylight.At(hour+.001f).LanternGlow)<.003f,"Clock boundary at "+hour);
            }
            Require(AtelierDaylight.At(12).LanternGlow==0 && AtelierDaylight.At(18).LanternGlow>0 &&
                AtelierDaylight.At(18).LanternGlow<AtelierDaylight.At(0).LanternGlow,"Evening lamp transition");
            Require(AtelierDaylight.At(7).SunTint != AtelierDaylight.At(18.25f).SunTint &&
                Quaternion.Angle(AtelierDaylight.At(7).SunOffset, AtelierDaylight.At(18.25f).SunOffset) > 30f,
                "Dawn and golden hour need distinct directions and colors");
            foreach (float h in new[] { 5f, 7f, 10f, 16.5f, 18.25f, 20f, 24f })
            {
                var before = AtelierDaylight.At(h-.002f);
                var after = AtelierDaylight.At(h+.002f);
                Require(Mathf.Abs(before.SunIntensity-after.SunIntensity) < .001f &&
                    Quaternion.Angle(before.SunOffset, after.SunOffset)<.1f, "Discontinuous sunlight at " + h);
            }
            village.SetDaylight(AtelierDaylight.At(12));
            string folder = Environment.GetEnvironmentVariable("NOTEBUDDY_VILLAGE_CAPTURES");
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                Capture(world.ViewCamera, Path.Combine(folder,"village-gameplay.png"));
                var overview = new GameObject("Village overview camera").AddComponent<Camera>();
                overview.CopyFrom(world.ViewCamera);
                overview.enabled = false;
                var focus = new Vector3(16.4f,.4f,-.1f);
                overview.transform.position = focus + new Vector3(4,19,-29);
                overview.transform.LookAt(focus);
                overview.orthographicSize = 8.95f;
                Capture(overview, Path.Combine(folder,"village-overview.png"));
                UnityEngine.Object.Destroy(overview.gameObject);
            }
            Debug.Log("Village cast, residents, lighting and scene validated.");

            foreach (var site in village.Targets)
            {
                var point = Approach(site);
                CheckRoute(paths, paths.Spawn, point, site.Role + " outward");
                CheckRoute(paths, point, paths.Spawn, site.Role + " return");
            }

            Open(paths.Spawn);
            var stops = new[]{new Vector2(2.65f,1.27f), new Vector2(6.25f,1.27f), new Vector2(10.5f,1.36f),
                new Vector2(12.8f,-.4f), new Vector2(24,-.4f), new Vector2(24,-1.95f), new Vector2(27,-1.95f)};
            bool bridge = false, arch = false, slope = false;
            for (int i = 0; i < stops.Length; i++)
            {
                for (int f = 0; f < 1200 && Vector2.Distance(world.CurrentPosition,stops[i]) > .075f; f++)
                {
                    var direction = (stops[i] - world.CurrentPosition).normalized;
                    Vector3 right = world.ViewCamera.transform.right;
                    var keys = new Vector2(right.x * direction.x - right.z * direction.y,
                        right.z * direction.x + right.x * direction.y);
                    Require(world.StepManualMovement(keys,1f/60,out _), "Controller did not own movement.");
                    var p = world.CurrentPosition;
                    var foot = world.BuddyAnchor.localPosition;
                    Require(paths.Walkable(p) && Vector2.Distance(new Vector2(foot.x,-foot.z),p) < .001f,
                        "Illegal controller position " + p);
                    bridge |= p.x > 4.2f && p.x < 4.5f && foot.y > .19f;
                    arch |= p.x > 8.0f && p.x < 8.20f && Mathf.Abs(p.y-1.43f) < .8f;
                    slope |= p.x > 24 && p.x < 25 && foot.y > .60f && foot.y < 1.12f;
                }
                Require(Vector2.Distance(world.CurrentPosition,stops[i]) <= .075f,
                    "Controller stalled at " + world.CurrentPosition + " en route to " + stops[i]);
            }
            for (int i = 0; i < 90; i++) world.StepManualMovement(Vector2.zero,1f/60,out _);
            Require(bridge && arch && slope && world.BuddyAnchor.position.y > 1.40f && saved == world.CurrentPosition,
                "Bridge, arch, slope, hilltop or final checkpoint failed.");
            world.UseDoor();
            for (int i = 0; i < 1100 && world.Zone == "yard"; i++) yield return null;
            Require(world.Zone == "room" && world.CurrentPosition == new HideoutPaths(false).Spawn,
                "Buddy did not return from the hill to its original home.");
            CheckHousing(world, "room",5,3,new Vector3(-1.25f,0,1.25f));
            world.UseDoor();
            for (int i = 0; i < 160 && world.Zone == "room"; i++) yield return null;
            Require(world.Zone == "yard", "Could not leave the original home after a village visit.");
            CheckHousing(world, "yard",15,13,new Vector3(.75f,0,-2.25f));
            Debug.Log("Twelve routes, controller crossings and a trip home from the hill passed.");
            var events = new List<VillageRole>();
            bool openPanel=true;
            world.VillageRequested += role =>
            {
                events.Add(role);
                if (openPanel && (int)role<(int)VillageRole.Board) world.SetActivityPaused(true);
            };
            bool initialEnglish = GameLanguage.English;
            var tailor = village.Targets[(int)VillageRole.Tailor];
            Open(Approach(tailor));
            var plaque = tailor.GetComponentInChildren<CanvasGroup>(true);
            var title = plaque.transform.Find("Caption").GetComponent<Text>();
            var shortcut = plaque.transform.Find("Keycap/Shortcut").GetComponent<Text>();
            var actionLabel = plaque.transform.Find("Action").GetComponent<Text>();
            float lowScale = float.MaxValue, highScale = 0;
            for (int f=0; f<16; f++)
            {
                yield return null;
                if (plaque.alpha <= 0) continue;
                lowScale = Mathf.Min(lowScale, plaque.transform.localScale.x);
                highScale = Mathf.Max(highScale, plaque.transform.localScale.x);
            }
            Require(lowScale < highScale*.85f && highScale > plaque.transform.localScale.x*1.02f,
                "Prompt did not spring into view");
            foreach (bool english in new[] { false, true })
            {
                GameLanguage.SetEnglish(english);
                for (int i=0; i<3; i++) yield return null;
                Require(title.text == tailor.Title && shortcut.text == "F" && shortcut.isActiveAndEnabled &&
                    actionLabel.text == (english ? "Talk" : "대화") && !plaque.blocksRaycasts && plaque.alpha == 1f,
                    "Incorrect village interaction label");
                if (!string.IsNullOrEmpty(folder))
                    Capture(world.ViewCamera, Path.Combine(folder, english ? "luna-en.png" : "luna-ko.png"));
            }
            world.ViewCamera.aspect = .62f;
            for (int f=0; f<5; f++) yield return null;
            var cornersOnScreen = new Vector3[4];
            ((RectTransform)plaque.transform).GetWorldCorners(cornersOnScreen);
            Require(cornersOnScreen.All(p => OnScreen(world.ViewCamera.WorldToViewportPoint(p))),
                "The key prompt clipped in a portrait window");
            GameLanguage.SetEnglish(initialEnglish);
            var recommended=GameLanguage.Text("빨간 목도리","Red Scarf");
            world.UpdateVillageContext(7, true, true, true, recommended);
            foreach (var site in village.Targets)
            {
                Open(Approach(site));
                Require(village.Nearest(world.CurrentPosition) == site, "Wrong nearby target for " + site.Role);
                events.Clear();
                world.TalkToNearest();
                if (site.Role==VillageRole.Carpenter) world.VillageFarewell(site.Role, false);
                if (site.HasActor)
                {
                    var caption = site.GetComponentInChildren<Text>(true);
                    var greeting=site.Greeting(7,true,true,true,recommended);
                    for (int i=0;i<150 && caption.text!=greeting;i++) yield return null;
                    for (int i = 0; i < 13; i++) yield return null;
                    Require(events.Count == 0, "Service hid the greeting at " + site.Role);
                    Require(caption.isActiveAndEnabled && caption.text == greeting,
                        "Greeting did not reflect the current journal at " + site.Role);
                    var npc = site.GetComponentInChildren<RecipeBuddy>();
                    var buddy = world.BuddyAnchor.GetComponent<RecipeBuddy>();
                    var axis = npc.transform.position - buddy.transform.position;
                    float facing = Mathf.Atan2(-axis.x,-axis.z)*Mathf.Rad2Deg;
                    Require(Mathf.Abs(Mathf.DeltaAngle(buddy.Animator.FacingYaw,facing)) < 6 &&
                        Mathf.Abs(Mathf.DeltaAngle(npc.Animator.FacingYaw,facing+180)) < 6,
                        "Buddies did not face each other at " + site.Role);
                    var cam=world.ViewCamera;
                    var a=cam.WorldToViewportPoint(buddy.transform.position+Vector3.up*buddy.FaceHeight);
                    var b=cam.WorldToViewportPoint(npc.transform.position+Vector3.up*npc.FaceHeight);
                    foreach (var lamp in VillageLayout.Lamps)
                    {
                        var basePoint = VillageLayout.Ground(lamp);
                        var foot = cam.WorldToViewportPoint(basePoint);
                        var cap = cam.WorldToViewportPoint(basePoint+Vector3.up*2.28f);
                        foreach (var face in new[] { a, b })
                        {
                            float gap = Mathf.Abs(face.x - cap.x)*2*cam.orthographicSize*cam.aspect;
                            Require(foot.z >= face.z || cap.y < face.y-.03f || foot.y > face.y+.03f || gap > .57f,
                                $"A lantern blocks a speaker at {site.Role} ({lamp}, gap {gap})");
                        }
                    }
                    var corners = new Vector3[4];
                    caption.rectTransform.GetWorldCorners(corners);
                    Require(OnScreen(a) && OnScreen(b) && Mathf.Abs(a.x-b.x)>.17f &&
                        corners.Select(p=>cam.WorldToViewportPoint(p)).All(p=>OnScreen(p) && p.z<1f &&
                        p.y>Mathf.Max(a.y,b.y)+.1f), "Conversation framing at " + site.Role);
                    if (!string.IsNullOrEmpty(folder)) Capture(cam, Path.Combine(folder, site.Role+"-greeting.png"));
                }
                for (int i = 0; i < 82 && events.Count == 0; i++) yield return null;
                Require(events.SequenceEqual(new[]{site.Role}), "F did not dispatch " + site.Role);
                if (site.HasActor)
                {
                    bool completed = site.Role != VillageRole.Captain;
                    if (completed) world.VillageFarewell(site.Role, true);
                    if (site.Role==VillageRole.Mayor) world.ShowCoinReward();
                    for (int i = 0; i < 50; i++) yield return null;
                    var caption=site.GetComponentInChildren<Text>(true);
                    Require(!caption.isActiveAndEnabled, "Farewell expired behind the panel at " + site.Role);
                    world.SetActivityPaused(false);
                    for (int i = 0; i < 9; i++) yield return null;
                    Require(caption.isActiveAndEnabled && caption.text==site.Farewell(completed),
                        "Missing visible farewell at " + site.Role);
                    if (site.Role==VillageRole.Mayor)
                    {
                        var coins = world.GetComponentsInChildren<ParticleSystem>().Single(p => p.name == "Coin");
                        var visible = new ParticleSystem.Particle[3];
                        Require(coins.particleCount == 3 && coins.GetParticles(visible) == 3 &&
                            visible.All(m => m.position.y > world.BuddyAnchor.position.y && m.startSize > .1f &&
                                OnScreen(world.ViewCamera.WorldToViewportPoint(m.position))),
                            "Gold coins did not appear above the buddy after closing Oliver's panel.");
                        if (!string.IsNullOrEmpty(folder)) Capture(world.ViewCamera, Path.Combine(folder,"oliver-tip.png"));
                        world.TalkToNearest();
                        for (int i=0;i<90 && events.Count<2;i++) yield return null;
                        Require(events.SequenceEqual(new[]{site.Role,site.Role}), "A farewell swallowed the next F press.");
                        world.SetActivityPaused(false);
                    }
                    for (int i=0;i<48;i++) yield return null;
                    Require(events.Count==(site.Role==VillageRole.Mayor?2:1) && !world.VillageConversationBusy,
                        "Farewell reopened a service at " + site.Role);
                    var key = caption.transform.parent.Find("Keycap/Shortcut").GetComponent<Text>();
                    var label = caption.transform.parent.Find("Action").GetComponent<Text>();
                    Require(caption.text == site.Title && key.isActiveAndEnabled && key.text == "F" &&
                        label.isActiveAndEnabled && label.text == GameLanguage.Text("대화","Talk"),
                        "Interaction hint did not return after farewell at " + site.Role);
                }
            }

            var luna=village.Targets[(int)VillageRole.Tailor];
            var bram=village.Targets[(int)VillageRole.Captain];
            var oliver=village.Targets[(int)VillageRole.Mayor];
            Require(luna.Greeting(7,false,true,false,recommended).Contains(recommended) &&
                luna.Greeting(7,false,false,false,"").Contains(GameLanguage.Text("올리버","Oliver")) &&
                luna.Greeting(7,false,false,false,null).Contains(GameLanguage.Text("다 모았","collected every")) &&
                bram.Greeting(7,false,false,false)!=bram.Greeting(7,true,false,false) &&
                bram.Greeting(17,true,false,false).Contains("17") &&
                oliver.Greeting(7,false,false,false).Contains(GameLanguage.Text("일하러","work")) &&
                oliver.Greeting(7,false,false,true).Contains(GameLanguage.Text("팁","tip")),
                "Tailoring, equipment, level or work-tip context was ignored.");

            var carpenter = village.Targets.Single(s => s.Role == VillageRole.Carpenter);
            openPanel=false;
            var from = new Vector2(13.4f,2.1f);
            Open(from);
            for (int i = 0; i < 20; i++) yield return null;
            var target = carpenter.GetComponent<BoxCollider>().bounds.center;
            var viewport = world.ViewCamera.WorldToViewportPoint(target);
            Require(viewport.z > 0 && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1,
                "Distant click target outside the gameplay camera.");
            var pixel = (Vector2)world.ViewCamera.WorldToScreenPoint(target);
            Require(village.Pick(world.ViewCamera.ScreenPointToRay(pixel)) == carpenter, "Distant ray missed Tori.");
            events.Clear();
            // Exercise the actual click-release handler without sending any operating-system input.
            var pick = typeof(HideoutWorld).GetMethod("Pick", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(pick != null, "Missing world pick handler.");
            pick.Invoke(world,new object[]{pixel});
            Require(events.Count == 0, "Distant click skipped the approach.");
            for (int i = 0; i < 300 && events.Count == 0; i++) yield return null;
            Require(events.SequenceEqual(new[]{VillageRole.Carpenter}) &&
                Vector2.Distance(world.CurrentPosition,carpenter.Position) <= 2.15f &&
                Vector2.Distance(world.CurrentPosition,from) > 2f, "Distant click failed to walk and greet.");
            foreach (string zone in new[]{"room","yard"})
            {
                Open(Approach(carpenter));
                int callbacks=0;
                world.VillageFarewell(carpenter.Role,true,() =>
                {
                    callbacks++;
                    Require(world.GoHomeForPlacement(zone), "Placement travel was rejected.");
                });
                for (int i=0;i<9;i++) yield return null;
                var caption=carpenter.GetComponentInChildren<Text>(true);
                Require(world.InVillage && callbacks==0 && caption.isActiveAndEnabled && caption.text==carpenter.Farewell(true),
                    "Place at home skipped the carpenter's send-off.");
                for (int i=0;i<56;i++) yield return null;
                Require(callbacks==1 && !world.InVillage && world.Zone==zone &&
                    world.CurrentPosition==new HideoutPaths(zone=="yard").Spawn && saved==world.CurrentPosition &&
                    OnScreen(world.ViewCamera.WorldToViewportPoint(world.BuddyAnchor.position)),
                    "Could not bring a furniture purchase home for placement in " + zone);
                world.VillageFarewell(carpenter.Role,true,()=>callbacks++);
                Require(callbacks==2, "An out-of-range NPC held a placement callback.");
            }
            Debug.Log("Legacy cells, NPC conversations, store reactions, tip coins and furniture return passed.");
        }

        private static bool OnScreen(Vector3 p) => p.z>0 && p.x>.01f && p.x<.99f && p.y>.01f && p.y<.99f;
        private static Vector2 Approach(VillageNpcInteractable site) => site.Position + new Vector2(0,1.15f);

        private static void CheckRoute(HideoutPaths paths, Vector2 start, Vector2 end, string label)
        {
            var route = paths.Route(start,end);
            Require(route != null && route.Count > 0 && route[route.Count-1] == end, label + " failed");
            bool bridge = false, arch = false;
            foreach (var next in route)
            {
                Require(paths.Visible(start,next), label + " crossed an obstruction");
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? 4.4f : 8.1f;
                    if ((start.x - x) * (next.x - x) > 0 || Mathf.Approximately(start.x,next.x)) continue;
                    float z = Mathf.Lerp(start.y,next.y,(x-start.x)/(next.x-start.x));
                    if (i == 0) bridge |= z >= .969f && z <= 1.571f;
                    else arch |= Mathf.Abs(z-1.43f) < 1.22f;
                }
                start = next;
            }
            Require(bridge && arch, label + " missed the bridge or arch opening");
        }

        private static void CheckHousing(HideoutWorld world, string zone, int x, int z, Vector3 expected)
        {
            Require(world.Zone == zone, "Wrong housing zone.");
            Vector2 screen = world.HousingCellScreenPoint(x,z);
            var ray = world.ViewCamera.ScreenPointToRay(screen);
            var floor = new Plane(Vector3.up,Vector3.zero);
            Require(floor.Raycast(ray,out float distance) && Vector3.Distance(ray.GetPoint(distance),expected) < .005f,
                zone + " legacy housing cell moved.");
        }

        private static void Capture(Camera camera, string path)
        {
            const int width = 1600, height = 900;
            var canvas = RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var frame = new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=canvas});
                RenderTexture.active = canvas;
                frame.ReadPixels(new Rect(0,0,width,height),0,0);
                frame.Apply();
                var pixels = frame.GetPixels32();
                Require(pixels.Distinct().Take(100).Count() == 100 &&
                    pixels.Count(c => c.r > 230 && c.g < 30 && c.b > 230) < 150, "Empty frame or invalid shader: " + path);
                File.WriteAllBytes(path,frame.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(canvas);
                UnityEngine.Object.Destroy(frame);
            }
        }
    }
}
#endif
