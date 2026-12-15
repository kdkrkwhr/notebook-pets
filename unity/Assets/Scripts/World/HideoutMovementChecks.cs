#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Standalone play-mode checks in an empty scene, without opening a player's notebook.
    public static class HideoutMovementChecks
    {
        private const string Pending = "NoteBuddy.HideoutMovementChecks";
        private const string Recipe = "{\"gait\":\"biped\",\"parts\":[{\"name\":\"body\",\"joint\":\"body\",\"shape\":\"oval\",\"color\":\"#577e94\",\"p\":[0,0.5,0],\"s\":[0.7,1,0.7]}]}";

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run these checks in batch mode.");
            SessionState.SetBool(Pending, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterLoad()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            try
            {
                CheckTiming();
                var yardPaths = new HideoutPaths(true);
                Require(yardPaths.FootstepSurface(new Vector2(4.4f,1.2f))==AtelierAudio.Surface.Bridge &&
                    yardPaths.FootstepSurface(yardPaths.Spawn)==AtelierAudio.Surface.Grass &&
                    new HideoutPaths(false).FootstepSurface(Vector2.zero)==AtelierAudio.Surface.Wood,"Footstep surface mismatch");
                var root = new GameObject("Pose check");
                var visual = new GameObject("Visual").transform;
                visual.SetParent(root.transform, false);
                try
                {
                    var pose = root.AddComponent<PetProceduralAnimator>();
                    pose.Bind(visual,false,false);
                    for (int i=0; i<155; i++) pose.Step(1f/60,Vector3.zero,2f,1f);
                    Require(pose.Gaze.x > .8f && Quaternion.Angle(visual.localRotation, Quaternion.identity) > 4f &&
                        pose.FacingYaw == 0, "The eyes and head should explore without steering the route");
                    pose.PlayCare("pet", 1f);
                    float pressed = 1f, rebound = 1f;
                    for (int i=0; i<70; i++)
                    {
                        pose.Step(1f/60, Vector3.zero, 2f, 1f);
                        pressed = Mathf.Min(pressed, visual.localScale.y);
                        if (i >= 11) rebound = Mathf.Max(rebound, visual.localScale.y);
                    }
                    Require(pressed < .86f && rebound > 1.04f && pose.Gaze.sqrMagnitude < .0001f,
                        "Petting should interrupt the gaze, compress and rebound");
                    pose.ResetFacing(0f);
                    pose.PlayHappyBounce();
                    float low = 1f, high = 1f, top = 0f;
                    for(int i=0;i<80;i++)
                    {
                        pose.Step(1f/60,Vector3.zero,2f,1f);
                        low = Mathf.Min(low,visual.localScale.y);
                        high = Mathf.Max(high,visual.localScale.y);
                        top = Mathf.Max(top,pose.HeightAboveGround);
                        Require(Mathf.Abs(visual.localScale.x*visual.localScale.y*visual.localScale.z-1)<.001f &&
                            root.transform.position==Vector3.zero,"Reaction changed volume or moved route");
                    }
                    Require(low<.95f && high>1.13f && top>.3f,"Missing anticipation, jump or recovery");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
                var emitter = new GameObject("Emotion check").AddComponent<PetCareEffects>();
                var camera = emitter.gameObject.AddComponent<Camera>();
                try
                {
                    foreach (var kind in new[]{ PetCareEffects.Symbol.Heart, PetCareEffects.Symbol.Note, PetCareEffects.Symbol.Question, PetCareEffects.Symbol.Sleep })
                    {
                        emitter.Emit(kind,Vector3.zero,camera);
                        emitter.Emit(kind,Vector3.zero,camera);
                    }
                    var icons = emitter.GetComponentsInChildren<ParticleSystemRenderer>();
                    Require(icons.Length == 4 && Array.TrueForAll(icons, i => i.mesh.bounds.size.z > .1f &&
                        i.GetComponent<ParticleSystem>().particleCount == 1), "Emotion depth or repeated feedback");
                    emitter.Step(1.3f, camera);
                    Require(Array.TrueForAll(icons, i => i.GetComponent<ParticleSystem>().particleCount == 0),
                        "Expired emotions remain on screen");
                    emitter.Emit(PetCareEffects.Symbol.Heart, Vector3.zero, camera);
                    Require(emitter.transform.childCount == 4 && emitter.ActiveCount(PetCareEffects.Symbol.Heart) == 1,
                        "An expired batch was not reused");
                    emitter.Clear();
                    Require(emitter.ActiveCount(PetCareEffects.Symbol.Heart) == 0, "Clear must cancel every active heart");
                    var bubble = emitter.gameObject.AddComponent<PetSpeechBubbleUI>();
                    bubble.Bind(camera, () => Vector3.forward * 3f);
                    bubble.Thinking();
                    var dots = bubble.GetComponentInChildren<Canvas>().GetComponentInChildren<ParticleSystem>();
                    Require(dots && dots.particleCount == 3, "Thinking dots did not appear");
                    bubble.SetPhotoHidden(true);
                    Require(dots.particleCount == 0, "The photo would include thought dots");
                    bubble.SetPhotoHidden(false);
                    bubble.Say("Hello!");
                    Require(dots.particleCount == 0, "The answer should replace the dots");
                    Rect viewport = camera.pixelRect;
                    float headX = camera.WorldToScreenPoint(Vector3.forward * 3f).x;
                    float gap = Mathf.Min(62, viewport.width * .12f);
                    Rect leftPanel = viewport, rightPanel = viewport;
                    leftPanel.xMax = headX - gap;
                    rightPanel.xMin = headX + gap;
                    const string greeting = "아직 깨어 있었네. 별을 더 볼까? Still awake? Let's watch the stars together.";
                    bubble.Remind(greeting);
                    Require(leftPanel.Overlaps(bubble.ScreenBounds) && rightPanel.Overlaps(bubble.ScreenBounds),
                        "The test greeting should reach both work log positions before fitting");
                    foreach (Rect panel in new[] { leftPanel, rightPanel })
                    {
                        bubble.Bind(camera, () => Vector3.forward * 3f, () => panel);
                        bubble.Remind(greeting);
                        Rect card = bubble.ScreenBounds;
                        Require(bubble.Visible && card.width > gap * 2 && card.xMin <= headX && card.xMax >= headX &&
                            !panel.Overlaps(card), $"Speech {card} should stay above the buddy at {headX} beside work log {panel}");
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(emitter.gameObject); }
                CheckSurfaces();
                CheckController();
                CheckWorkshopActing();
                Debug.Log("Hideout movement checks passed.");
                EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
        }

        private static void CheckTiming()
        {
            foreach (int fps in new[] { 15, 30, 60, 144 })
            {
                Vector3 speed = Vector3.zero, acceleration = Vector3.zero, distance = Vector3.zero;
                var direction = new Vector3(1, 0, 1).normalized;
                const float pace = 2f;
                for (int i = 0; i < fps; i++)
                    distance += HideoutWorld.ManualDisplacement(ref speed, ref acceleration, direction * pace, pace, 1f / fps);
                Require(Mathf.Abs(speed.magnitude - pace) < .0001f, "Full diagonal pace at " + fps);
                // Integrating the critically damped step response loses speed * smoothTime
                // on acceleration and covers speed * smoothTime on release.
                Require(Mathf.Abs(distance.magnitude - 1.84f) < .0006f, "80 ms acceleration at " + fps);
                for (int i = 0; i < fps; i++)
                    distance += HideoutWorld.ManualDisplacement(ref speed, ref acceleration, Vector3.zero, pace, 1f / fps);
                Require(speed == Vector3.zero && acceleration == Vector3.zero && Mathf.Abs(distance.magnitude - 2.04f) < .0006f,
                    "100 ms release at " + fps);
            }
            // At one smoothTime a step from rest has moved 1 - 3/e² of the way to its target.
            var response = Vector3.zero;
            var rate = Vector3.zero;
            HideoutWorld.ManualDisplacement(ref response, ref rate, Vector3.right, 1f, .08f);
            Require(Mathf.Abs(response.x - .593994f) < .002f, "Acceleration response shape");
            response = Vector3.right;
            rate = Vector3.zero;
            HideoutWorld.ManualDisplacement(ref response, ref rate, Vector3.zero, 1f, .10f);
            Require(Mathf.Abs(response.x - .406006f) < .002f, "Release response shape");
        }

        private static void CheckSurfaces()
        {
            var room = new HideoutPaths(false);
            // Sweep the previous save envelope, including the edges of the original furniture.
            var previous = new[] {
                new Vector4(-4.03f,-1.64f,-2.85f,.50f), new Vector4(-1.65f,.30f,-2.85f,-2.13f),
                new Vector4(-1.76f,-1.06f,-2.68f,-1.95f), new Vector4(.52f,3.85f,-2.85f,-1.63f),
                new Vector4(1.59f,2.76f,-1.95f,-.82f), new Vector4(2.45f,4.02f,.05f,1.45f),
                new Vector4(3.11f,4.02f,-1.07f,-.1f)
            };
            int before = 0, after = 0;
            for (int x=-403; x<=402; x+=5)
            for (int z=-285; z<=302; z+=5)
            {
                var p = new Vector2(x*.01f,z*.01f);
                bool open = room.Walkable(p);
                if (open) after++;
                if (Array.Exists(previous,b => p.x>=b.x && p.x<=b.y && p.y>=b.z && p.y<=b.w)) continue;
                Require(open,"A previously accessible room coordinate is blocked at " + p);
                before++;
            }
            Require(after > before*1.15f && after < before*1.25f,"The wider workshop needs a usable aisle");
            Debug.Log($"Room floor samples: {before} to {after} walkable points");
            var at = room.Slide(new Vector2(0, 2.97f), new Vector2(.4f, .4f));
            Require(at.x > .398f && at.y <= 3.02f && room.Walkable(at), "Room wall tangent");
            at = room.Slide(new Vector2(2.8f, .45f), new Vector2(.3f, .3f));
            Require(at.x < 2.87f && at.y > .748f && room.Walkable(at), "Authored obstacle tangent");
            var gap = new Vector2(3.43f, -.16f);
            Require(room.Visible(gap, room.Slide(gap, new Vector2(.98f, .85f))), "No shortcut between adjacent obstacles");
            room.SetFurniture(new[] { new Vector4(-.1f, .3f, 1f, 1.5f) });
            at = room.Slide(new Vector2(-.15f, 1.1f), new Vector2(.3f, .3f));
            Require(at.x < -.1f && at.y > 1.398f && room.Walkable(at), "Owned furniture tangent");

            var yard = new HideoutPaths(true);
            at = yard.Slide(new Vector2(2.8f, 1.27f), new Vector2(3.1f, 0));
            Require(at.x > 5.89f && yard.Height(new Vector2(4.35f, at.y)) > .29f, "Open bridge crossing");
            var start = new Vector2(3.2f, -1);
            at = yard.Slide(start, new Vector2(.6f, .28f));
            Require(at.y > start.y + .08f && at.x < 3.45f && yard.Walkable(at), "Sloped riverbank tangent");
            var corner = new Vector2(4f, 2.95f);
            for (int frame = 0; frame < 90; frame++)
            {
                corner = room.Slide(corner, new Vector2(.08f, .08f));
                Require(room.Walkable(corner) && corner.x <= 4.02f && corner.y <= 3.02f, "Corner hold");
            }
        }

        private static void CheckWorkshopActing()
        {
            foreach (int fps in new[] { 15, 30, 60, 144 })
            {
                int clicks = 0;
                for (int i=0; i < fps*7; i++)
                    if (SpecWorkProps.Clicked((float)i/fps, (float)(i+1)/fps)) clicks++;
                Require(clicks == 10, "A missed or duplicate gear contact at " + fps + " fps");
            }
            const float dt = 1f/60f;
            var world = new GameObject("Workshop acting").AddComponent<HideoutWorld>();
            world.Open(Recipe.Replace("biped","hover"), Texture2D.whiteTexture, "room", 0, 1.9f,
                null, "plant", equippedIds: new[] { "traveler-hat" });
            var pet = world.BuddyAnchor.GetComponent<RecipeBuddy>();
            var origin = world.CurrentPosition;
            var parts = pet.GetComponentsInChildren<Transform>();
            var head = Array.Find(parts, p => p.name == "Baby head");
            var hat = Array.Find(parts, p => p.name == "traveler-hat");
            var bud = Array.Find(parts, p => p.name == "Crown bud");
            Require(head && hat && bud, "Workshop test needs a sprout with a fitted hat");
            var fit = head.InverseTransformPoint(hat.position);
            var facePoints = head.GetComponent<MeshFilter>().sharedMesh.vertices;
            var hatPoints = hat.GetComponent<MeshFilter>().sharedMesh.vertices;
            foreach (bool build in new[] { false, true })
            {
                world.SetActivityPaused(true);
                world.BeginSpecWork(build ? "executing_spec" : "generating_spec");
                for (int i = 0; i < 360 && !world.WorkArrived; ++i) world.StepSpecWork(dt);
                Require(world.WorkArrived, "Work station did not become accessible");
                var prop = Array.Find(world.GetComponentsInChildren<Transform>(),
                    t => t.name == (build ? "Brass gear" : "Pencil"));
                Require(prop, "The work tool is missing");
                var initial = prop.localPosition;
                var leaf = bud.parent.localRotation;
                float left=1, right=-1, low=1, jump=0, flex=0;
                // The tabletop bounds exclude the stool. Use their actual top and
                // bottom heights so a hat extending over the desk is allowed.
                var surface = build
                    ? new Bounds(AtelierRoom.Chest + new Vector3(3.36f,.88f,-.76f),new Vector3(1.45f,.16f,1.10f))
                    : new Bounds(AtelierRoom.Desk + new Vector3(2.15f,1.02f,2.32f),new Vector3(2.72f,.20f,1.01f));
                void CheckClear(Transform part, Vector3[] points)
                {
                    var matrix = part.localToWorldMatrix;
                    foreach (var v in points)
                        if (surface.Contains(matrix.MultiplyPoint3x4(v)))
                            throw new InvalidOperationException(part.name + " intersects the work surface");
                }
                for (int frame=0; frame<182; frame++)
                {
                    world.StepSpecWork(dt);
                    CheckClear(head,facePoints);
                    CheckClear(hat,hatPoints);
                    if (frame > 20)
                    {
                        var gaze = pet.Animator.Gaze;
                        left = Mathf.Min(left,gaze.x);
                        right = Mathf.Max(right,gaze.x);
                        low = Mathf.Min(low,gaze.y);
                        jump = Mathf.Max(jump,Vector3.Distance(initial,prop.localPosition));
                        flex = Mathf.Max(flex,Quaternion.Angle(leaf,bud.parent.localRotation));
                        Require((head.InverseTransformPoint(hat.position)-fit).magnitude < .001f,
                            "Headwear slipped while concentrating");
                    }
                    initial = prop.localPosition;
                }
                Debug.Log($"At table (build={build}) gaze {left:F2}..{right:F2}, low {low:F2}, tip step {jump:F3}, leaf {flex:F2}");
                if (build) Require(flex > 10, "The leaves never followed the gear stroke");
                else Require(right-left > .42f && low < -.45f && jump < .085f,
                    "Watch the pencil across the page and lift it between lines without teleporting");
                world.SetActivityPaused(false);
                Require(world.WorkPose == "" && world.CurrentPosition == origin && pet.Animator.Gaze == Vector2.zero &&
                    pet.Animator.WorkReach == 0 && !prop.gameObject.activeInHierarchy, "Interrupted pose was not cleared");
            }
            Require(world.StepManualMovement(Vector2.right, dt, out _), "Interrupted work blocked manual input");
            UnityEngine.Object.Destroy(world.gameObject);
        }

        private static void CheckController()
        {
            var world = new GameObject("Movement check").AddComponent<HideoutWorld>();
            Vector2 saved = Vector2.zero;
            world.Open(Recipe, Texture2D.whiteTexture, "room", 0f, 1.9f, (zone, x, y) => saved = new Vector2(x, y));
            int opened = 0;
            world.MemoryRequested += () => opened++;
            Require(world.TryMemoryScreenPoint(out var pixel), "The relocated drawing is off screen or unpickable");
            world.Pick(pixel);
            Require(opened == 1, "The relocated drawing must open its memory book exactly once");
            const float dt = 1f / 60f;
            Vector2 old = world.CurrentPosition;
            for (int frame = 0; frame < 36; frame++)
                Require(world.StepManualMovement(Vector2.right, dt, out _), "Continuous manual ownership");
            Require(Vector2.Distance(old, world.CurrentPosition) > .4f, "Held key exceeded one tap");
            var cc = world.BuddyAnchor.GetComponent<CharacterController>();
            var actual = world.BuddyAnchor.localPosition;
            Require(cc && cc.enabled && Vector2.Distance(new Vector2(actual.x, -actual.z), world.CurrentPosition) < .00001f,
                "Controller and canonical coordinates agree");
            foreach (var behaviour in world.BuddyAnchor.GetComponentsInChildren<Behaviour>())
                Require(behaviour.GetType().FullName != "UnityEngine.AI.NavMeshAgent" || !behaviour.enabled,
                    "No active NavMeshAgent during manual movement");
            for (int frame = 0; frame < 40; frame++) world.StepManualMovement(Vector2.zero, dt, out _);
            Require(!cc.enabled && world.ManualSpeed == 0f && saved == world.CurrentPosition, "Stopped position persisted");
            world.StepManualMovement(Vector2.right, dt, out _);
            old = world.CurrentPosition;
            world.CanUseMovementKeys = () => false;
            Require(!world.StepManualMovement(Vector2.right, dt, out _) && world.CurrentPosition == old &&
                world.ManualSpeed == 0f, "UI focus stops held input immediately");
            world.SetActivityPaused(true);
            world.BeginSpecWork("generating_spec");
            for (int frame = 0; frame < 420 && !world.WorkArrived; frame++) world.StepSpecWork(dt);
            Require(world.WorkArrived && world.WorkWalkable && Vector2.Distance(old,world.CurrentPosition) > 1f,
                "Writing station must be reachable");
            var desk = world.CurrentPosition;
            world.PresentSpecWhenReady("spec_ready", false);
            for (int frame = 0; frame < 540 && !world.SpecPresented; frame++) world.StepSpecWork(dt);
            Require(world.SpecPresented && world.WorkWalkable, "Completed book must reach the camera");
            world.BeginSpecWork("executing_spec");
            for (int frame = 0; frame < 420 && !world.WorkArrived; frame++) world.StepSpecWork(dt);
            Require(world.WorkArrived && world.WorkWalkable && world.CurrentPosition.x > 1f, "Workbench approach");
            var bench = world.CurrentPosition;
            var room = new HideoutPaths(false);
            Require(desk.y < -1.7f && bench.x > 2.2f && bench.y > .85f && room.Visible(desk,bench),
                "Keep a clear aisle from the desk to the near side of the bench");
            Debug.Log($"Work station route: desk {desk} to bench {bench}");
            world.SetActivityPaused(false);
            Require(world.CurrentPosition == old && saved == old && world.WorkPose == "", "Temporary work position leaked into the save");
            UnityEngine.Object.Destroy(world.gameObject);
            var blocked = desk;
            room.SetFurniture(new[] { new Vector4(desk.x-.4f,desk.x+.3f,desk.y-.32f,desk.y+.37f) });
            var detour = HideoutWorld.StationRoute(room,room.Spawn,blocked);
            Require(detour != null && detour.Count > 0 && !room.Walkable(blocked), "Blocked work station needs an alternate route");
            var last = room.Spawn;
            foreach (var step in detour)
            {
                Require(room.Visible(last,step), "Work route crossed furniture");
                last = step;
            }
            Require(Vector2.Distance(last,blocked) < 1f, "Alternate work station lost sight of the desk");
        }
    }
}
#endif
