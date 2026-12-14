using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private bool updatesOpen, updating, automaticChecks, downloading;
        private PlayerUpdate latestBuild;
        private string versionKey, installedVersion, updateMessage;
        private Vector2 changelogScroll;
        private bool NewVersionAvailable => latestBuild?.status == "available" || latestBuild?.status == "saved";

        private void ConfigureUpdates()
        {
            installedVersion = Application.version;
#if UNITY_EDITOR
            string version = Path.GetFullPath(Path.Combine(Application.dataPath, "../../VERSION"));
            if (File.Exists(version)) installedVersion = File.ReadAllText(version).Trim();
#endif
            versionKey = "atelier.update.v1." + Hash128.Compute(GameBridge.ProfileDirectory);
            automaticChecks = PlayerPrefs.GetInt(versionKey, 0) == 1;
            if (automaticChecks && (!long.TryParse(PlayerPrefs.GetString(versionKey + ".last", ""), out long last)
                || DateTimeOffset.UtcNow.ToUnixTimeSeconds() - last >= 86400))
                _ = RequestUpdate(false);
        }

        private async Task RequestUpdate(bool save)
        {
            if (updating || (save && latestBuild?.status != "available")) return;
            downloading = save;
            updating = true;
            updateMessage = null;
            changelogScroll = Vector2.zero;
            if (!save && automaticChecks)
            {
                PlayerPrefs.SetString(versionKey + ".last", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
                PlayerPrefs.Save();
            }
            try
            {
                var response = await GameBridge.CallAsync(new GameRequest {
                    op = "update", action = save ? "download" : "check", currentVersion = installedVersion,
                    updateVersion = save ? latestBuild.version : null, updateHash = save ? latestBuild.sha256 : null
                });
                if (this) latestBuild = response.ok && response.update != null ? response.update : new PlayerUpdate { status = "offline" };
            }
            catch (Exception)
            {
                if (this) latestBuild = new PlayerUpdate { status = "offline" };
            }
            finally { updating = false; }
        }

        private void RevealInstaller()
        {
            if (latestBuild?.status != "saved") return;
            try
            {
                string name = $"NoteBuddy-Atelier-{latestBuild.version}-Setup.exe";
                if (latestBuild.filename != name || Path.GetFileName(name) != name) throw new FileNotFoundException();
                string path = Path.Combine(GameBridge.ProfileDirectory, "updates", name);
                if (!File.Exists(path)) throw new FileNotFoundException();
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe",
                    "/select,\"" + path + "\"") { UseShellExecute = true })?.Dispose();
            }
            catch (Exception)
            {
                updateMessage = GameLanguage.Text("저장한 파일을 찾을 수 없어요. 다시 확인해 주세요.",
                    "Could not reveal the saved file. Please check again.");
            }
        }

        private string UpdateStatus()
        {
            if (updating) return downloading ? GameLanguage.Text("다운로드 후 파일을 검증하고 있어요.", "Downloading and verifying the installer…")
                : GameLanguage.Text("공개 버전을 확인하고 있어요.", "Checking the public release…");
            if (updateMessage != null) return updateMessage;
            string v = latestBuild?.version;
            return latestBuild?.status switch {
                "available" => GameLanguage.Text($"새 버전  {v}", $"New version  {v}"),
                "saved" => GameLanguage.Text($"버전 {v} 저장 완료 · SHA-256 일치", $"Version {v} saved · SHA-256 verified"),
                "current" => GameLanguage.Text("최신 버전이에요.", "You’re up to date."),
                "development" => GameLanguage.Text($"공개 버전 {v}보다 앞선 개발 빌드예요.", $"This build is ahead of release {v}."),
                "changed" => GameLanguage.Text("배포 파일이 바뀌어 중단했어요. 다시 확인해 주세요.", "Release changed. Please check again."),
                "offline" => GameLanguage.Text("연결할 수 없어요. 오프라인으로 계속 플레이하세요.", "Offline. You can keep playing."),
                "invalid" or "unavailable" => GameLanguage.Text("정식 배포 파일을 확인할 수 없어요.", "Couldn’t verify the Windows release."),
                _ => GameLanguage.Text("원할 때 최신 버전을 확인하세요.", "Check whenever you’re ready.")
            };
        }

        private void DrawUpdateCenter(Rect box)
        {
            bool before = GUI.enabled;
            GUI.enabled = true;
            Frame(box, DarkLine, Paper, 7, 2);
            float x = box.x + 21, y = box.y + 14, w = box.width - 42;
            ink.Text(new Rect(x,y,w-85,36), GameLanguage.Text("Windows 업데이트","Windows updates"), 21,Forest,true);
            if (Action("settings.updates.back",new Rect(x+w-78,y,78,33),GameLanguage.Text("뒤로","Back")) ||
                Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                updatesOpen = false;
                if (Event.current.type == EventType.KeyDown) Event.current.Use();
            }
            ink.Text(new Rect(x,y+42,w,25), GameLanguage.Text("설치 버전  ","Installed  ")+installedVersion, 15,Dim);
            Frame(new Rect(x,y+77,w,54),Line,Mint,7);
            ink.Text(new Rect(x+13,y+82,w-26,44),UpdateStatus(),15,Forest,true,wrap:true);
            float split = w * .42f;
            if (Action("settings.updates.check",new Rect(x,y+145,split,37),GameLanguage.Text("버전 확인","Check now"),
                    !updating,primary:!NewVersionAvailable)) _ = RequestUpdate(false);
            var right = new Rect(x+split+8,y+145,w-split-8,37);
            if (latestBuild?.status == "saved")
            {
                if (Action("settings.updates.reveal",right,GameLanguage.Text("폴더에서 보기","Show in folder"),!updating,true)) RevealInstaller();
            }
            else
            {
                string size = NewVersionAvailable ? $"  {latestBuild.size/1048576f:F0} MB" : "";
                if (Action("settings.updates.download",right,GameLanguage.Text("설치 파일 받기","Download")+size,
                    !updating && NewVersionAvailable,primary:NewVersionAvailable)) _ = RequestUpdate(true);
            }

            ink.Text(new Rect(x,y+194,w,26),GameLanguage.Text("변경 사항","Release notes"),16,Forest,true);
            var clip = new Rect(x,y+226,w,Mathf.Max(58,box.height-400));
            Frame(clip,Line,Snow,6);
            clip = new Rect(clip.x+12,clip.y+9,clip.width-24,clip.height-18);
            string notes = latestBuild?.notes;
            if (string.IsNullOrWhiteSpace(notes)) notes = GameLanguage.Text(
                "버전을 확인하면 여기에 최신 공개 버전의 변경 사항이 표시돼요.",
                "Check for updates to read what’s new in the public release.");
            float textW = clip.width-18;
            float textH = ink.Style(14, wrap:true).CalcHeight(new GUIContent(notes),textW)+12;
            changelogScroll = GUI.BeginScrollView(clip,changelogScroll,new Rect(0,0,textW,textH));
            ink.Text(new Rect(0,0,textW,textH),notes,14,Ink,wrap:true,anchor:TextAnchor.UpperLeft);
            GUI.EndScrollView();
            y = box.yMax-142;
            if (Action("settings.updates.auto",new Rect(x,y,w,33),GameLanguage.Text("하루 한 번 자동 확인","Daily check") +
                (automaticChecks ? GameLanguage.Text("  ·  켜짐","  ·  On") : GameLanguage.Text("  ·  꺼짐","  ·  Off")),!updating,automaticChecks))
            {
                automaticChecks = !automaticChecks;
                PlayerPrefs.SetInt(versionKey,automaticChecks ? 1 : 0);
                PlayerPrefs.Save();
                if (automaticChecks) _ = RequestUpdate(false);
            }
            ink.Text(new Rect(x,y+40,w,93), GameLanguage.Text(
                "GitHub에서 정식 배포 정보만 확인하며 공책 내용은 보내지 않아요. ‘설치 파일 받기’를 누르면 저장합니다. 설치하려면 게임을 닫고 저장한 파일을 직접 실행하세요.",
                "Checks public releases on GitHub. No notebook content is sent. Files are saved only when you choose Download. Close the game and run the saved installer to update."),
                13,Ink,wrap:true,anchor:TextAnchor.UpperLeft);
            GUI.enabled = before;
        }
    }
}
