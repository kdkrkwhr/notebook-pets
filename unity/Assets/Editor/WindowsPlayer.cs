using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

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

            string player = Path.Combine(project, "Builds", "Windows", "NoteBuddy.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(player));
            BuildReport result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Notebook.unity" },
                locationPathName = player,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows build ended with " + result.summary.result);
            string streaming = Path.Combine(Path.GetDirectoryName(player), "NoteBuddy_Data", "StreamingAssets");
            foreach (string source in Directory.GetFiles(service, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(streaming, source.Substring(service.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(source, destination, true);
            }
            Debug.Log("NoteBuddy player built at " + player);
        }
    }
}
