#if UNITY_EDITOR
using System;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Batch entry point. Start in an empty scene so no personal notebook or AI is opened.
    public static class SegmentMotionChecks
    {
        private const string Pending = "NoteBuddy.SegmentChecks";
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run these checks in batch mode.");
            SessionState.SetBool(Pending, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckAfterLoad()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            try
            {
                Check();
                Debug.Log("Segment motion checks passed.");
                EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        private static object Oval(string name, float z, string joint = "body", float size = .58f, float x = 0f, float y = .52f, string color = "#71C2B6")
        {
            return new { name, joint, shape = "oval", color, p = new[] { x, y, z },
                s = new[] { size, size, size } };
        }

        private static RecipeBuddy Spawn(Transform parent, params object[] parts)
        {
            var recipe = JsonConvert.SerializeObject(new { gait = "biped", parts });
            return RecipeBuddy.Spawn(parent, recipe, "reptile", 0, false, 2, "water");
        }

        private static Transform Part(RecipeBuddy pet, string name) =>
            pet.GetComponentsInChildren<MeshFilter>().Single(f => f.name == name).transform;

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
        }

        private static void CheckGrowthStages(Transform parent)
        {
            var sketch = JsonConvert.SerializeObject(new { gait = "biped", parts = new[] {
                Oval("Body", 0f), Oval("Head", .18f, size: .8f, y: 1.14f, color: "#C48B7D"),
                Oval("Bib", .25f, size: .34f, color: "#FFE28E"), Oval("EyeL", .55f, size: .10f, x: -.2f, y:1.15f),
                Oval("EyeR", .55f, size: .10f, x: .2f, y:1.15f)
            } });
            var species = new[] { "mammal", "bird", "reptile", "machine", "fairy", "monster", "dragon", "plant", "ghost" };
            float smallest = 1f, largest = 0f;
            foreach (var kind in species)
            {
                var pet = RecipeBuddy.Spawn(parent, sketch, kind, 0, false);
                var head = Part(pet, "Baby head");
                var headMesh = head.GetComponent<MeshFilter>().sharedMesh;
                Require(headMesh.vertexCount == 48 * 33, "Smooth juvenile head for " + kind);
                string Pigment(Transform part) => ColorUtility.ToHtmlStringRGB(
                    part.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor"));
                Require(Pigment(head) == "C48B7D" && Pigment(Part(pet,"Baby body")) == "71C2B6" &&
                        Pigment(Part(pet,"Tummy bib")) == "FFE28E", "Personal coat, face and bib for " + kind);
                float ratio = head.GetComponent<MeshRenderer>().bounds.size.y / pet.BodyHeight;
                Require(ratio >= .50f && ratio <= .55f, "Head fraction for " + kind + ": " + ratio);
                smallest = Mathf.Min(smallest, ratio);
                largest = Mathf.Max(largest, ratio);
                var filters = pet.GetComponentsInChildren<MeshFilter>();
                var face = Vector3.zero;
                foreach (string eye in new[] { "Eye L", "Eye R" })
                {
                    var rim = Part(pet, eye + " rim");
                    var highlight = Part(pet, eye + " catchlight");
                    var glint = Part(pet, eye + " spark");
                    Require(rim.parent.name == eye && highlight.parent == rim.parent && glint.parent == rim.parent,
                        "Blink as one eye for " + kind);
                    Require(highlight.position.z < rim.position.z && glint.position.z < rim.position.z,
                        "Both highlights on eye surface for " + kind);
                    face += rim.position * .5f;
                }
                Require(Vector3.Dot((face - head.position).normalized, Vector3.back) > .98f &&
                        filters.Count(f => f.name.EndsWith("blush", StringComparison.Ordinal)) == 2,
                    "Directional face and cheeks for " + kind);
                Require(filters.All(f => f.name != "Soft hand" && f.name != "Baby foot"), "Respect limbless drawing for " + kind);
                int tailSegments = kind == "dragon" || kind == "reptile" ? 3 : 0;
                Require(pet.Segments.SegmentCount == tailSegments, "Species tail for " + kind);
                Require(pet.Hovers == (kind == "ghost" || kind == "fairy"), "Corrected species gait for " + kind);
                Require(pet.Matches(sketch, kind, 1, null), "Original saved recipe identity for " + kind);
                if (kind == "plant")
                {
                    var leaf = Part(pet,"Crown bud");
                    var pair = Part(pet,"Side bud");
                    var crown = leaf.GetComponent<MeshRenderer>().bounds;
                    crown.Encapsulate(pair.GetComponent<MeshRenderer>().bounds);
                    var skull = head.GetComponent<MeshRenderer>().bounds;
                    Require(leaf.parent == pair.parent && leaf.parent.name == "crest" &&
                            crown.size.x > skull.size.x * .58f && crown.size.z > .21f &&
                            crown.Intersects(skull) && crown.max.y > skull.max.y + .04f,
                        "Sprout needs two broad attached leaves on the moving crest");
                    Require(Mathf.Abs(skull.size.y - .70f) < .01f && Mathf.Abs(pet.BodyHeight - 1.36f) < .001f,
                        "Plant head and body retain their original world scale");
                    Require(face.y > head.position.y + .035f && Mathf.Abs(face.y - pet.FaceHeight) < .009f &&
                            Part(pet,"Eye L catchlight").GetComponent<MeshRenderer>().bounds.size.x > .048f,
                        "The plant's eyes, gaze target and highlights must read from above");
                }
                pet.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(pet.gameObject);
            }
            Debug.Log($"Juvenile geometry: {species.Length} species, head fraction {smallest:P1} to {largest:P1}, 48 sides, 32 rings.");

            var adorned = JsonConvert.SerializeObject(new { gait = "quadruped", parts = new[] {
                Oval("Body", 0f), Oval("Head", .32f), Oval("Horn", 0f, "crest"), Oval("Ear", .12f, "crest"),
                Oval("Tail 01", -.4f, "tail"), Oval("Tail tip", -.7f, "tail"), Oval("WingL", 0f, "armL"),
                Oval("PawFR", .15f, "legFR"), Oval("forehead spot", .2f, size:.14f),
                Oval("back spot", -.12f, size:.1f, y:.84f)
            } });
            var hatchling = RecipeBuddy.Spawn(parent, adorned, "dragon", 0, false, 1, "fire");
            var parts = hatchling.GetComponentsInChildren<MeshFilter>();
            Require(parts.Any(p => p.name == "Milk horn") && parts.Any(p => p.name == "Wing bud") &&
                    parts.Any(p => p.name == "Drawing marking 0"), "Drawing ornaments and spot");
            Require(hatchling.GetComponentsInChildren<Transform>().Any(t => t.name == "LeftWingSocket")
                    && parts.Count(p => p.name == "Baby foot") == 1, "Anatomical limb sockets");
            var tailPivot = Part(hatchling, "Tail tip").parent;
            var headBone = Part(hatchling, "Baby head").parent;
            Require(Part(hatchling,"Drawing marking 0").parent == headBone &&
                    Part(hatchling,"Drawing marking 1").parent == Part(hatchling,"Baby body").parent,
                "A nod must carry the forehead markings without pulling a high spot off the back");
            Require(hatchling.Segments.SegmentCount == 3 && headBone != tailPivot, "Short articulated tail");
            float maxWag = 0f;
            for (int i = 0; i < 80; i++)
            {
                hatchling.Pose(1f / 60f, Vector3.zero);
                maxWag = Mathf.Max(maxWag, Quaternion.Angle(Quaternion.identity, tailPivot.localRotation));
            }
            Require(maxWag > 8f && Quaternion.Angle(headBone.localRotation, Quaternion.identity) < .01f,
                "Tail moves independently from the hatchling's face");
            hatchling.Equipment.Apply(new[] { "traveler-hat", "little-starlight" }, 0);
            Require(Part(hatchling,"traveler-hat").parent.name == "HeadSocket" &&
                    Part(hatchling,"little-starlight").parent.name == "AuraSocket", "Juvenile fittings");

            var noBodyRecipe = JsonConvert.SerializeObject(new { gait = "hover", parts = new[] { Oval("Whorl", 0f, "crest") } });
            var noBody = RecipeBuddy.Spawn(parent, noBodyRecipe, "ghost", 0, false);
            noBody.Equipment.Apply(new[] { "traveler-hat", "little-starlight" }, 0);
            Require(noBody.GetComponentsInChildren<MeshFilter>().All(p => p.name != "traveler-hat") &&
                Part(noBody, "little-starlight").parent.name == "AuraSocket", "Honor a drawing without a wearable body");

            for (int stage = 0; stage <= 4; stage++)
            {
                if (stage == 1) continue;
                var older = stage == 0 ? RecipeBuddy.SpawnAlbumEgg(parent, sketch, 0, "fire") :
                    RecipeBuddy.Spawn(parent, sketch, "dragon", 0, false, stage, "fire");
                Require(Part(older,"Head").GetComponent<MeshFilter>().sharedMesh.name == "oval" &&
                        !older.GetComponentsInChildren<MeshFilter>().Any(p => p.name == "Baby head"), "Original stage " + stage);
                Require(older.GetComponentsInChildren<Transform>().Any(p => p.name == "성장 장식") == (stage > 1),
                    "Recorded growth ornaments at stage " + stage);
                older.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(older.gameObject);
            }
        }

        private static void Check()
        {
            var root = new GameObject("Segment checks").transform;
            CheckGrowthStages(root);
            var pet = Spawn(root, Oval("TailEnd", -1.4f, "tail"), Oval("Body Segment 02", -.38f),
                Oval("drawing head", .64f), Oval("eye L", .64f, size:.08f, x:.30f),
                Oval("Body Segment 01", .14f), Oval("Tail 01", -.9f, "tail"), Oval("eye R", .64f, size:.08f, x:.30f));
            string[] names = { "drawing head", "Body Segment 01", "Body Segment 02", "Tail 01", "TailEnd" };
            var links = names.Select(n => Part(pet, n).parent).ToArray();
            Require(pet.Segments.SegmentCount == links.Length && links.Distinct().Count() == links.Length, "Chain assembly");
            Require(Part(pet, "eye L").parent == links[0] && links[0].Find("HeadSocket"), "Face and hat follow head");
            Vector3 rootScale = pet.transform.localScale;
            var eye = Part(pet, "eye L");
            var head = Part(pet, "drawing head");
            var rest = links.Select(t => t.localPosition).ToArray();
            var filters = pet.GetComponentsInChildren<MeshFilter>();
            var vertices = filters.Select(f => f.sharedMesh.vertices).ToArray();
            float min = float.PositiveInfinity, maxIdle = 0f, maxMiddle = 0f, maxHappy = 0f, maxAfter = 0f;
            float minPhaseDifference = 1f;
            const float dt = 1f / 60f;
            for (int i = 0; i < 430; i++)
            {
                if (i == 185) pet.Segments.Greet();
                pet.Pose(dt, Vector3.zero);
                float tip = Quaternion.Angle(Quaternion.identity, links[4].localRotation);
                if (i < 180)
                {
                    maxIdle = Mathf.Max(maxIdle, tip);
                    maxMiddle = Mathf.Max(maxMiddle, Quaternion.Angle(Quaternion.identity, links[2].localRotation));
                    float previous = Mathf.DeltaAngle(0f, links[3].localEulerAngles.y);
                    float last = Mathf.DeltaAngle(0f, links[4].localEulerAngles.y);
                    minPhaseDifference = Mathf.Min(minPhaseDifference, previous * last);
                }
                if (i >= 185 && i < 275) maxHappy = Mathf.Max(maxHappy, tip);
                if (i > 276) maxAfter = Mathf.Max(maxAfter, tip);
            }
            Require(maxIdle > 8f && maxMiddle < maxIdle * .7f && minPhaseDifference < 0f,
                "Idle amplitude gradient and phase lag");
            Require(maxHappy > maxIdle * 1.85f && maxAfter < maxIdle * 1.1f, "Greeting amplitude and expiry");
            var camera = new GameObject("Idle camera").AddComponent<Camera>();
            camera.transform.rotation = Quaternion.LookRotation(Vector3.left);
            for (int i = 0; i < 90; i++) pet.Pose(dt, Vector3.zero, camera);
            Require(Vector3.Dot((eye.position-head.position).normalized, Vector3.right) > .95f, "Idle gaze");
            foreach (var velocity in new[] { Vector3.left, Vector3.forward, Vector3.right, Vector3.back })
            {
                // Desktop actor remains at one point even while its screen position changes.
                for (int i = 0; i < 90; i++)
                {
                    pet.Pose(dt, velocity * pet.Speed);
                    for (int f = 0; f < filters.Length; f++)
                    {
                        var m = filters[f].transform.localToWorldMatrix;
                        foreach (var v in vertices[f]) min = Mathf.Min(min, m.MultiplyPoint3x4(v).y);
                    }
                }
                Require(Vector3.Dot((eye.position-head.position).normalized, velocity) > .95f, "Travel gaze");
            }
            Require(min >= -.0001f && pet.transform.localPosition == Vector3.zero && pet.transform.localScale == rootScale,
                "Ground clearance or actor transform");
            camera.orthographic = true;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 3.8f, -10f), Quaternion.LookRotation(new Vector3(0f, -.38f, 1f)));
            float taskbar = camera.WorldToScreenPoint(pet.transform.position).y;
            pet.Segments.SetScreenFloor(camera, taskbar);
            for (int i = 0; i < 100; i++)
            {
                pet.Pose(dt, (i < 50 ? Vector3.right : Vector3.left) * pet.Speed);
                for (int f = 0; f < filters.Length; f++)
                {
                    var m = filters[f].transform.localToWorldMatrix;
                    foreach (var v in vertices[f])
                        Require(camera.WorldToScreenPoint(m.MultiplyPoint3x4(v)).y >= taskbar - .01f, "Taskbar clearance");
                }
            }
            pet.Segments.SetScreenFloor(null, 0f);
            pet.Animator.ResetFacing(0f);
            pet.Pose(0f, Vector3.zero);
            for (int i = 0; i < rest.Length; i++)
                Require(Vector3.Distance(rest[i], links[i].localPosition) < .001f, "Teleport reset");
            Require(Spawn(root, Oval("body", 0f), Oval("eye", .2f, size:.07f)).Segments.SegmentCount == 0, "Single body");
            Require(Spawn(root, Oval("oval", .6f), Oval("oval", -.6f), Oval("oval", 0f)).Segments.SegmentCount == 3,
                "Unnamed flat chain");
            var tilted = Spawn(root, Oval("head", 0f), Oval("left eye", .27f, size:.08f, y:.35f),
                Oval("right eye", .27f, size:.08f, y:.69f));
            Vector3 eyeLine = Part(tilted, "right eye").position - Part(tilted, "left eye").position;
            Require(Vector3.Dot(eyeLine.normalized, Vector3.right) > .98f, "Level a side-lying eye pair");
            var eyeless = Spawn(root, Oval("head", 0f, x:.6f), Oval("neck", 0f), Oval("tail", 0f, "tail", x:-.6f));
            Vector3 front = Part(eyeless, "head").position - Part(eyeless, "neck").position;
            Require(Vector3.Dot(front.normalized, Vector3.back) > .98f, "Use the head-to-neck axis without eyes");

            // Isolate follow delay from the sine terms during a desktop U-turn.
            var controls = new SerializedObject(pet.Segments);
            foreach (string field in new[] { "movingYaw", "movingPitch", "idleYaw", "idlePitch" })
                controls.FindProperty(field).floatValue = 0f;
            controls.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < 90; i++) pet.Pose(dt, Vector3.back * pet.Speed);
            for (int i = 0; i < 8; i++) pet.Pose(dt, Vector3.right * pet.Speed);
            Require(Quaternion.Angle(links[4].localRotation, Quaternion.identity) >
                    Quaternion.Angle(links[1].localRotation, Quaternion.identity) + 4f, "Sequential turn lag");
        }
    }
}
#endif
