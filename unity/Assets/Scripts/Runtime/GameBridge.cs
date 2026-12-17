using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [Serializable]
    public sealed class GameRequest
    {
        public string op, language, image, provider, cliPath, model, name, species, element, draftId, zone, notebookId, expectedPhase;
        public string requestId, action, message, appearanceTuning;
        public string choiceId, routeId, dungeonId, sourceStore;
        public int fieldTick;
        public string fieldTrace;
        public string itemId, day, turnId, speaker;
        public string workId, mode, rating, jobId, feedback, resident;
        public string workspacePath, specSavePath, specId, specMarkdown;
        public string approvalId, resolvedCli;
        public string fileData, extension, details, alarmTime, repeatRule;
        public OfficeFile[] officeFiles;
        public OfficeTaskInput[] officeItems;
        public int offset;
        public string themeId, cropId, currentVersion, updateVersion, updateHash;
        public bool automatic;
        public int step;
        public bool approved;
        public int cellX, cellZ, rotation, revision;
        public int stage;
        public float x, z;
    }

    [Serializable]
    public sealed class ChatTurn
    {
        public string message, reply;
    }

    [Serializable]
    public sealed class CareState
    {
        public int fullness, bond, level, xp, xpNext, feedCount, energy, energyMax;
        public string mood;
        public ChatTurn[] history;
    }

    [Serializable]
    public sealed class AiProfile
    {
        public string path = "", model = "";
        [NonSerialized] public string connectionStatus;
    }

    [Serializable]
    public sealed class AiSettings
    {
        public string active = "claude", mode = "basic";
        public string workspacePath = "", specSavePath = "";
        public bool defaultSpecFolder = true;
        public AiProfile claude = new AiProfile(), codex = new AiProfile();
        public AiProfile Profile(string key) => key == "codex" ? codex : claude;
    }

    [Serializable]
    public sealed class GameReply
    {
        public bool ok;
        public int saveSchemaVersion;
        public string recoveredFrom, backupWarning;
        public AiSettings settings;
        public CareState care;
        public AdventureState adventure;
        public HousingState housing;
        public BuddyWorkState work;
        public AtelierLifeState life;
        public PlayerUpdate update;
        public ProjectSpec spec;
        public SpecApproval approval;
        public string folder;
        public bool awardedNow;
        public int awardedCoins, awardedXp;
        public MemoryNotebookState memories;
        public bool accepted, needsNewRequest, needsAiDesign, canRemap;
        public int mapperVersion;
        public bool basicReply;
        public string connectionStatus;
        public OfficeLog office;
        public OfficeTaskSuggestion[] officeCandidates;
        public int officeAdded;
        public OfficeAlarm officeAlarm;
        public int[] officeCounts;
        public string officeText, officeCombined;
        public bool officeTruncated;
        public string line;
        public string error, phase, name, species, element, recipeJson, image, zone, draftId, notebookId, backupName;
        public float x, z;
    }

    public static class GameBridge
    {
        private static readonly object PositionLock = new object();
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        // A CLI probe can finish while Unity is shutting down. Workers must not enter the native serializer.
        private static readonly JsonSerializerSettings WireSettings = new JsonSerializerSettings {
            NullValueHandling = NullValueHandling.Ignore, DateParseHandling = DateParseHandling.None
        };
        private static string toolPath, storePath, sourceStore, identity;
        public static bool Laboratory { get; private set; }
        internal static bool DungeonLab { get; private set; }
        internal static string ProfileDirectory { get { Configure(); return storePath; } }
        private static GameRequest queued;
        private static Task writer = Task.CompletedTask;
        private static volatile string positionError;
        public static string PositionError => positionError;
        private static string backupNotice;
        internal static string TakeBackupWarning() => System.Threading.Interlocked.Exchange(ref backupNotice, null);

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEditorProfile()
        {
            FlushPositions();
            toolPath = storePath = sourceStore = identity = positionError = null;
            Laboratory = false;
            DungeonLab = false;
        }
#endif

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
            DungeonLab = Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-dungeon-lab") >= 0;
            if (DungeonLab && string.IsNullOrEmpty(profile))
                profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NotebookPets", "DungeonRPG-Preview", "notebook");
            sourceStore = string.IsNullOrEmpty(profile)
                ? Path.Combine(Application.persistentDataPath, "notebook")
                : Path.GetFullPath(profile);
            Laboratory = DungeonLab || Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-lab") >= 0 ||
                Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_LAB") == "1";
#if UNITY_EDITOR
            Laboratory |= UnityEditor.SessionState.GetBool("NoteBuddy.AdventureLab", false);
#endif
            storePath = Laboratory ? Path.Combine(sourceStore, "adventure-lab") : sourceStore;
        }

        public static async Task<GameReply> CallAsync(GameRequest request)
        {
            Configure();
            if (Laboratory && request.op == "load")
            {
                request.op = "lab-open";
                request.sourceStore = sourceStore;
            }
            if (request.op == "reset")
            {
                await PendingPositions();
                if (positionError != null) return Failed(positionError);
            }
            request.language = GameLanguage.Code;
            var json = JsonUtility.ToJson(request);
            int timeout = request.op == "analyze" || request.op == "refresh-design" || request.op == "chat" ||
                (request.op == "office" && request.action == "assist") ||
                (request.op == "update" && request.action == "download") ||
                (request.op == "work" && (request.action == "run" || request.action == "generate_spec" ||
                    request.action == "execute_spec")) ? 360000 : 90000;
            var result = await Task.Run(() => Invoke(json, timeout));
            SaveDataGuard.CheckOpenedNotebook(request.op, result);
            if (result.ok && !string.IsNullOrEmpty(result.phase))
            {
                string nextIdentity = result.phase == "born" ? result.draftId : null;
                lock (PositionLock)
                {
                    if (identity != nextIdentity)
                    {
                        identity = nextIdentity;
                        queued = null;
                        positionError = null;
                    }
                }
            }
            return result;
        }

        public static void ShowBackup(string name)
        {
            Configure();
            string path = Path.Combine(storePath, "backups", Path.GetFileName(name));
            if (!File.Exists(path)) throw new FileNotFoundException(GameLanguage.Text("백업 폴더에서 해당 공책을 찾을 수 없어요.", "This notebook could not be found in the backup folder."));
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true })?.Dispose();
        }

        private static GameReply Failed(string text) => new GameReply { ok = false, error = text };

        private static GameReply Invoke(string json, int timeoutMs)
        {
            if (!File.Exists(toolPath)) return Failed(GameLanguage.Text("버디 도구를 찾을 수 없습니다. 게임 설치 파일을 확인해 주세요.", "BuddyService is missing. Run the game installer again."));
            try
            {
                var info = new ProcessStartInfo {
                    FileName = toolPath, Arguments = "--store \"" + storePath.TrimEnd('\\', '/') + "\"" + (Laboratory ? " --lab" : ""),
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
                        return Failed(GameLanguage.Text("버디 도구의 응답 시간이 지났습니다. 공책을 다시 열어 저장 상태를 확인해 주세요.", "BuddyService timed out. Reopen the notebook to check what was saved."));
                    }
                    Task.WaitAll(output, diagnostic);
                    if (string.IsNullOrWhiteSpace(output.Result) || output.Result.Length > 24000000)
                        return Failed(GameLanguage.Text("버디 도구에서 결과를 읽을 수 없습니다.", "Could not read the reply from BuddyService."));
                    var result = JsonConvert.DeserializeObject<GameReply>(output.Result, WireSettings);
                    if (!string.IsNullOrEmpty(result?.backupWarning))
                        System.Threading.Interlocked.Exchange(ref backupNotice, result.backupWarning);
                    return result ?? Failed(GameLanguage.Text("버디 도구의 응답 형식을 확인해 주세요.", "BuddyService returned an unreadable reply."));
                }
            }
            catch (Exception e) when (e is IOException || e is System.ComponentModel.Win32Exception ||
                                       e is ArgumentException || e is InvalidOperationException || e is AggregateException || e is JsonException)
            {
                return Failed(GameLanguage.Text("버디 도구를 실행하거나 응답을 읽지 못했습니다.", "Could not start BuddyService or read its reply."));
            }
        }

        public static void QueuePosition(string draftId, string zone, float x, float z)
        {
            Configure();
            lock (PositionLock)
            {
                if (string.IsNullOrEmpty(identity) || identity != draftId) return;
                queued = new GameRequest { op = "position", language = GameLanguage.Code, zone = zone, x = x, z = z, draftId = draftId };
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
                var result = Invoke(JsonConvert.SerializeObject(next, WireSettings), 20000);
                lock (PositionLock)
                {
                    if (next.draftId != identity) continue;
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

        private static Task PendingPositions()
        {
            lock (PositionLock)
            {
                if (queued != null && writer.IsCompleted) writer = Task.Run(WritePositions);
                return writer;
            }
        }

        public static void FlushPositions() => PendingPositions().Wait();
    }
}
