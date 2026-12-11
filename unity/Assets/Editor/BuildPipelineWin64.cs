using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

public sealed class BuildPipelineWin64 : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
    private static string RepoRoot => Directory.GetParent(ProjectRoot).FullName;
    private static string ServiceRoot => Path.Combine(ProjectRoot, "Artifacts", "Service");
    public int callbackOrder => 100;

    [MenuItem("Build/Build Windows x64 Release")]
    public static void Build()
    {
        string version = File.ReadAllText(Path.Combine(RepoRoot, "VERSION")).Trim();
        if (!Version.TryParse(version, out var parsed) || parsed.Build < 0 || parsed.Revision >= 0 ||
            parsed.Major > ushort.MaxValue || parsed.Minor > ushort.MaxValue || parsed.Build > ushort.MaxValue ||
            parsed.ToString(3) != version)
            throw new BuildFailedException("VERSION must contain major.minor.patch, each from 0 to 65535.");

        string player = Path.Combine(ProjectRoot, "Builds", "Win64", "NoteBuddy Atelier.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(player));
        string previousVersion = PlayerSettings.bundleVersion;
        try
        {
            PlayerSettings.bundleVersion = version;
            BuildReport report = BuildWithPetMaterial(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/Notebook.unity" },
                locationPathName = player,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows build ended with " + report.summary.result);
            Debug.Log($"NoteBuddy Atelier {version} (Windows x64): {player}");
        }
        finally
        {
            PlayerSettings.bundleVersion = previousVersion;
        }
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        string script = Path.Combine(RepoRoot, "tools", "build-buddy-service.ps1");
        var settings = new ProcessStartInfo {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\"",
            WorkingDirectory = RepoRoot,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        using (var process = Process.Start(settings))
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            string log = output.GetAwaiter().GetResult() + "\n" + errors.GetAwaiter().GetResult();
            if (process.ExitCode != 0)
                throw new BuildFailedException($"BuddyService packaging failed ({process.ExitCode}).\n{log}");
            Debug.Log(log.TrimEnd());
        }
        CheckService(ServiceRoot);
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        string player = Path.GetFullPath(report.summary.outputPath);
        string playerDir = Path.GetDirectoryName(player);
        string dataDir = Path.Combine(playerDir, Path.GetFileNameWithoutExtension(player) + "_Data");
        string streaming = Path.Combine(dataDir, "StreamingAssets");
        RequireFile(Path.Combine(dataDir, "globalgamemanagers"));
        RequireX64(player);
        RequireX64(Path.Combine(playerDir, "UnityPlayer.dll"));

        Directory.CreateDirectory(streaming);
        string source = Path.Combine(ServiceRoot, "BuddyRuntime");
        string destination = Path.Combine(streaming, "BuddyRuntime");
        // Only the generated one-folder Python runtime belongs to the service.
        // Replace that directory so removed DLLs are not carried into a later release.
        FileUtil.ReplaceDirectory(source, destination);
        File.Copy(Path.Combine(ServiceRoot, "BuddyService.exe"), Path.Combine(streaming, "BuddyService.exe"), true);
        CheckService(streaming);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(destination, file.Substring(source.Length + 1));
            if (!File.Exists(copy) || new FileInfo(file).Length != new FileInfo(copy).Length)
                throw new BuildFailedException("Incomplete service runtime file: " + copy);
        }
    }

    private static void CheckService(string root)
    {
        RequireX64(Path.Combine(root, "BuddyService.exe"));
        string runtime = Path.Combine(root, "BuddyRuntime");
        foreach (string path in new[] { "base_library.zip", "catalog_ko.json", "catalog_en.json", "HousingGrid.json",
                                         "data/game_data.json", "data/image_prompts.json" })
            RequireFile(Path.Combine(runtime, path));
        if (Directory.GetFiles(runtime, "python*.dll").Length == 0)
            throw new BuildFailedException("Missing the bundled Python runtime in " + runtime);
        if (Directory.GetFiles(runtime, "*.sqlite3*", SearchOption.AllDirectories).Length != 0)
            throw new BuildFailedException("A notebook database was found in the service runtime.");
    }

    private static void RequireFile(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            throw new BuildFailedException("Missing or empty build file: " + path);
    }

    private static void RequireX64(string path)
    {
        RequireFile(path);
        using (var reader = new BinaryReader(File.OpenRead(path)))
        {
            if (reader.BaseStream.Length >= 64 && reader.ReadUInt16() == 0x5a4d)
            {
                reader.BaseStream.Position = 0x3c;
                int pe = reader.ReadInt32();
                if (pe >= 64 && pe <= reader.BaseStream.Length - 6)
                {
                    reader.BaseStream.Position = pe;
                    if (reader.ReadUInt32() == 0x00004550 && reader.ReadUInt16() == 0x8664) return;
                }
            }
        }
        throw new BuildFailedException("Expected a Windows x64 binary: " + path);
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
