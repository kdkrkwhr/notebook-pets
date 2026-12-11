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
            var starts = residents.Select(s => s.Position).ToArray();
            var moved = new bool[residents.Length];
            for (int i = 0; i < 95; i++)
            {
                yield return null;
                for (int r = 0; r < moved.Length; r++)
                    moved[r] |= Vector2.Distance(starts[r], residents[r].Position) > .35f;
            }
            Require(moved.All(m => m), "Each resident should actually walk.");
            var lamps = village.GetComponentsInChildren<Light>();
            Require(lamps.Length == 5, "Expected five village lamps.");
            foreach (int hour in new[]{ 5, 6, 12, 17, 18, 23 })
            {
                village.SetNight(hour);
                Require(lamps.All(l => l.enabled == (hour < 6 || hour >= 18)), "Lamp state at hour " + hour);
            }
            village.SetNight(12);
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
            world.VillageRequested += events.Add;
            foreach (var site in village.Targets)
            {
                Open(Approach(site));
                Require(village.Nearest(world.CurrentPosition) == site, "Wrong nearby target for " + site.Role);
                events.Clear();
                world.TalkToNearest();
                for (int i = 0; i < 82 && events.Count == 0; i++) yield return null;
                if (site.Role == VillageRole.Mayor)
                {
                    Require(events.Count == 0, "Mayor advice opened an unrelated menu.");
                    world.TalkToNearest();
                    yield return null;
                    var caption = site.GetComponentInChildren<Text>(true);
                    Require(caption && caption.text.Length > 7 && !caption.text.Contains("[F]"), "Mayor has no advice.");
                }
                else Require(events.SequenceEqual(new[]{site.Role}), "F did not dispatch " + site.Role);
            }

            var carpenter = village.Targets.Single(s => s.Role == VillageRole.Carpenter);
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
            Debug.Log("Legacy cells, nearby F actions, mayor advice and distant on-screen click passed.");
        }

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
