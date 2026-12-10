using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [Serializable]
    public sealed class GameRequest
    {
        public string op, image, provider, cliPath, model, name, species, element, draftId, zone;
        public float x, z;
    }

    [Serializable]
    public sealed class AiProfile
    {
        public string path = "", model = "";
    }

    [Serializable]
    public sealed class AiSettings
    {
        public string active = "claude";
        public AiProfile claude = new AiProfile(), codex = new AiProfile();
        public AiProfile Profile(string key) => key == "codex" ? codex : claude;
    }

    [Serializable]
    public sealed class GameReply
    {
        public bool ok;
        public AiSettings settings;
        public string error, phase, name, species, element, recipeJson, image, zone, draftId;
        public float x, z;
    }

    public static class GameBridge
    {
        private static readonly object PositionLock = new object();
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static string toolPath, storePath, identity;
        private static GameRequest queued;
        private static Task writer = Task.CompletedTask;
        private static volatile string positionError;
        public static string PositionError => positionError;

        // Resolve Unity APIs on the main thread before the worker starts.
        private static void Configure()
        {
            if (toolPath != null) return;
#if UNITY_EDITOR
            toolPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Artifacts", "Service", "BuddyService.exe");
#else
            toolPath = Path.Combine(Application.streamingAssetsPath, "BuddyService.exe");
#endif
            var profile = Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE");
            storePath = string.IsNullOrEmpty(profile)
                ? Path.Combine(Application.persistentDataPath, "notebook")
                : Path.GetFullPath(profile);
        }

        public static async Task<GameReply> CallAsync(GameRequest request)
        {
            Configure();
            var json = JsonUtility.ToJson(request);
            var result = await Task.Run(() => Invoke(json, request.op == "analyze" ? 360000 : 90000));
            if (result.ok && result.phase == "born") identity = result.draftId;
            return result;
        }

        private static GameReply Failed(string text) => new GameReply { ok = false, error = text };

        private static GameReply Invoke(string json, int timeoutMs)
        {
            if (!File.Exists(toolPath)) return Failed("버디 도구를 찾을 수 없습니다. 게임 설치 파일을 확인해 주세요.");
            try
            {
                var info = new ProcessStartInfo {
                    FileName = toolPath, Arguments = "--store \"" + storePath.TrimEnd('\\', '/') + "\"",
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Utf8, StandardErrorEncoding = Utf8,
                    WorkingDirectory = Path.GetDirectoryName(toolPath)
                };
                using (var child = Process.Start(info))
                {
                    var output = child.StandardOutput.ReadToEndAsync();
                    var diagnostic = child.StandardError.ReadToEndAsync();
                    byte[] bytes = Utf8.GetBytes(json);
                    child.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                    child.StandardInput.Close();
                    if (!child.WaitForExit(timeoutMs))
                    {
                        child.Kill();
                        return Failed("버디 도구의 응답 시간이 지났습니다. 공책을 다시 열어 저장 상태를 확인해 주세요.");
                    }
                    Task.WaitAll(output, diagnostic);
                    if (string.IsNullOrWhiteSpace(output.Result) || output.Result.Length > 24000000)
                        return Failed("버디 도구에서 결과를 읽을 수 없습니다.");
                    var result = JsonUtility.FromJson<GameReply>(output.Result);
                    return result ?? Failed("버디 도구의 응답 형식을 확인해 주세요.");
                }
            }
            catch (Exception e) when (e is IOException || e is System.ComponentModel.Win32Exception ||
                                       e is ArgumentException || e is InvalidOperationException || e is AggregateException)
            {
                return Failed("버디 도구를 실행하거나 응답을 읽지 못했습니다.");
            }
        }

        public static void QueuePosition(string zone, float x, float z)
        {
            Configure();
            if (string.IsNullOrEmpty(identity)) return;
            lock (PositionLock)
            {
                queued = new GameRequest { op = "position", zone = zone, x = x, z = z, draftId = identity };
                if (writer.IsCompleted) writer = Task.Run(WritePositions);
            }
        }

        private static void WritePositions()
        {
            while (true)
            {
                GameRequest next;
                lock (PositionLock)
                {
                    next = queued;
                    if (next == null) { writer = Task.CompletedTask; return; }
                    queued = null;
                }
                var result = Invoke(JsonUtility.ToJson(next), 20000);
                lock (PositionLock)
                {
                    positionError = result.ok ? null : result.error;
                    if (!result.ok && queued == null)
                    {
                        queued = next;
                        writer = Task.CompletedTask;
                        return;
                    }
                }
            }
        }

        public static void FlushPositions()
        {
            Task pending;
            lock (PositionLock)
            {
                if (queued != null && writer.IsCompleted) writer = Task.Run(WritePositions);
                pending = writer;
            }
            // At most one in-flight checkpoint and one newer final position remain.
            // Each service invocation already enforces its own timeout.
            pending.Wait();
        }
    }
}
