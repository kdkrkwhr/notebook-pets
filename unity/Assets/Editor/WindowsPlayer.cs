using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.Editor
{
    public static class WindowsPlayer
    {
        public static void Build()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string service = Path.Combine(project, "Artifacts", "Service");
            if (!File.Exists(Path.Combine(service, "BuddyService.exe")) || !Directory.Exists(Path.Combine(service, "BuddyRuntime")))
                throw new BuildFailedException("Package the local BuddyService before building the player.");

            string player = Path.Combine(project, "Builds", "Windows", "NoteBuddy Atelier.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(player));
            BuildReport result = BuildWithPetMaterial(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Notebook.unity" },
                locationPathName = player,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows build ended with " + result.summary.result);
            string streaming = Path.Combine(Path.GetDirectoryName(player), "NoteBuddy Atelier_Data", "StreamingAssets");
            Directory.CreateDirectory(streaming);
            File.Copy(Path.Combine(service, "BuddyService.exe"), Path.Combine(streaming, "BuddyService.exe"), true);
            foreach (string source in Directory.GetFiles(Path.Combine(service, "BuddyRuntime"), "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(streaming, source.Substring(service.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(source, destination, true);
            }
            Debug.Log("NoteBuddy player built at " + player);
        }

        private static BuildReport BuildWithPetMaterial(BuildPlayerOptions options)
        {
            var pipelines = new List<RenderPipelineAsset> { GraphicsSettings.defaultRenderPipeline };
            for (int level = 0; level < QualitySettings.names.Length; level++)
                pipelines.Add(QualitySettings.GetRenderPipelineAssetAt(level));
            if (!pipelines.Exists(asset => asset && asset.renderPipelineShaderTag == "UniversalPipeline"))
                return BuildPipeline.BuildPlayer(options);

            // Recipe colors are created at runtime. Keep a Lit material dependency
            // in the player even when none of the authored scenes references one.
            var lit = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Lit.mat");
            if (!lit) throw new BuildFailedException("Could not load the URP Lit material for the buddy.");
            var previous = PlayerSettings.GetPreloadedAssets();
            if (Array.IndexOf(previous, lit) >= 0) return BuildPipeline.BuildPlayer(options);
            var included = new List<UnityEngine.Object>(previous) { lit };
            try
            {
                PlayerSettings.SetPreloadedAssets(included.ToArray());
                return BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.SetPreloadedAssets(previous);
            }
        }
    }
}
