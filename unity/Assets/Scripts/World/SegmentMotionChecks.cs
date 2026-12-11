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

        private static object Oval(string name, float z, string joint = "body", float size = .58f, float x = 0f, float y = .52f)
        {
            return new { name, joint, shape = "oval", color = "#71C2B6", p = new[] { x, y, z },
                s = new[] { size, size, size } };
        }

        private static RecipeBuddy Spawn(Transform parent, params object[] parts)
        {
            var recipe = JsonConvert.SerializeObject(new { gait = "biped", parts });
            return RecipeBuddy.Spawn(parent, recipe, "reptile", 0, false);
        }

        private static Transform Part(RecipeBuddy pet, string name) =>
            pet.GetComponentsInChildren<MeshFilter>().Single(f => f.name == name).transform;

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
        }

        private static void Check()
        {
            var root = new GameObject("Segment checks").transform;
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
