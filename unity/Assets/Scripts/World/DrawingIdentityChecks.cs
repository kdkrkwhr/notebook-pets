#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Render the same assembler used in the birth record without creating a player window.
    public static class DrawingIdentityChecks
    {
        private const string Pending = "NoteBuddy.DrawingIdentityChecks";
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this check in batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.update += OncePlaying;

        private static void OncePlaying()
        {
            if (!SessionState.GetBool(Pending, false) || !Application.isPlaying || Time.frameCount < 2) return;
            SessionState.EraseBool(Pending);
            try
            {
                var input = Environment.GetEnvironmentVariable("BUDDY_CHECK_RECIPE");
                var output = Environment.GetEnvironmentVariable("BUDDY_CHECK_RENDER");
                var expected = Environment.GetEnvironmentVariable("BUDDY_CHECK_SPECIES");
                var record = JObject.Parse(File.ReadAllText(input));
                var design = (JObject)record["recipe"];
                string json = design.ToString(Newtonsoft.Json.Formatting.None);
                string species = (string)record["species"];
                var parts = (JArray)design["parts"];
                if ((string)design["designSource"] != "ai-reference-v1" || expected != species)
                    throw new InvalidDataException("Unexpected AI design or species.");
                // The home and birth preview must preserve each authored mesh and its paint.
                var buddy = RecipeBuddy.Spawn(null, json, species, 0, false);
                var meshes = buddy.transform.Find("Presentation/Visual Root").GetComponentsInChildren<MeshRenderer>();
                var expectedParts = parts.Select(p => ((string)p["name"], ((string)p["color"]).ToUpperInvariant()))
                    .OrderBy(p => p.Item1).ThenBy(p => p.Item2);
                var renderedParts = meshes.Select(m => (m.name, "#" + ColorUtility.ToHtmlStringRGB(
                        m.sharedMaterial.GetColor("_BaseColor")))).OrderBy(p => p.Item1).ThenBy(p => p.Item2);
                if (!expectedParts.SequenceEqual(renderedParts))
                    throw new InvalidDataException("The assembled meshes differ from the AI drawing.");
                buddy.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(buddy.gameObject);
                using (var studio = new GrowthTurntable())
                {
                    var render = studio.Render(json,species,1,(string)record["element"],0);
                    var resolved = RenderTexture.GetTemporary(640,640,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var previous = RenderTexture.active;
                    try
                    {
                        Graphics.Blit(render,resolved);
                        RenderTexture.active = resolved;
                        var frame = new Texture2D(640,640,TextureFormat.RGBA32,false);
                        frame.ReadPixels(new Rect(0,0,640,640),0,0);
                        frame.Apply();
                        var pixels = frame.GetPixels32();
                        if (pixels.Count(c => c.a > 240) < 5000 ||
                            pixels.Count(c => c.r > 230 && c.g < 30 && c.b > 230) > 100)
                            throw new InvalidDataException("Missing figurine or shader.");
                        File.WriteAllBytes(output,frame.EncodeToPNG());
                        UnityEngine.Object.Destroy(frame);
                    }
                    finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(resolved); }
                }
                Debug.Log($"Drawing identity passed. {species}, {parts.Count} authored parts.");
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
#endif
