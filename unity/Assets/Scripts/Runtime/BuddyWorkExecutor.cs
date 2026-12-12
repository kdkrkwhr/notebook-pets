using System;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [Serializable] public sealed class VillageCommission { public string id, title, brief; }
    [Serializable] public sealed class SpecApproval { public string approvalId, resolvedCli; }
    [Serializable] public sealed class SpecChange { public string path; public int added, deleted; public bool isNew; }

    [Serializable]
    public sealed class ProjectSpec
    {
        public string state, specId, title, summary, specMarkdown, savedPath, testCommand;
        public string workspacePath, specSavePath, provider, model;
        public string[] targetFiles, newFiles, referenceFiles, verifyWarnings;
        public bool verifyPassed;
        public bool testsRan, testsPassed, testTimedOut;
        public int testExitCode, rewardCoins, rewardXp;
        public string issue;
        public SpecChange[] changes;
    }

    [Serializable]
    public sealed class BuddyWorkState
    {
        public string workId, mode, message, result, state, rating, tipWorkId, jobId, feedback;
        public VillageCommission[] commissions;
        public int elapsedSeconds, rewardCoins, rewardXp, tipCoins, tipCount, coins, level, xp, xpNext;
    }

    public sealed partial class BirthScreen
    {
        private GameRequest pendingWork, retryWork;
        private ProjectSpec projectSpec;
        private SpecApproval specApproval;
        private bool specOpen, composingSpec;
        private string specInput = "", specNotice = "";
        private Vector2 specLeftScroll, specRightScroll;
        private string workText = "", workMode = "quick", workNotice = "";
        private bool composeWork;
        private string selectedJob = "sort", workFeedback = "insight";
        private float shownCoins, startingCoins, coinAnimationTime;
        private int coinTarget = -1;
        private Vector2 workScroll;
        private VillageRole? journalHost;
        private bool boughtAccessory, boughtFurniture;

        private void SyncWallet(int coins)
        {
            if (record?.housing != null) record.housing.coins = coins;
            if (record?.adventure != null) record.adventure.coins = coins;
            if (record?.work != null) record.work.coins = coins;
            if (coinTarget < 0) shownCoins = coins;
            if (coinTarget != coins)
            {
                if (coinTarget >= 0 && coins > coinTarget) AtelierAudio.Current?.Coin();
                startingCoins = shownCoins;
                coinAnimationTime = 0;
                coinTarget = coins;
            }
            RefreshVillageContext();
        }

        private void AnimateWallet()
        {
            if (coinTarget < 0 || shownCoins == coinTarget) return;
            coinAnimationTime = Mathf.Min(1, coinAnimationTime + Time.unscaledDeltaTime / .75f);
            shownCoins = Mathf.SmoothStep(startingCoins, coinTarget, coinAnimationTime);
        }

        private static string AptitudeName(string key) => key == "courage" ? GameLanguage.Text("모험심", "Courage") :
            key == "empathy" ? GameLanguage.Text("감성", "Empathy") : GameLanguage.Text("지능", "Insight");

        private string ResidentCaption(VillageRole role)
        {
            var progress = Array.Find(record.adventure.residents ?? Array.Empty<ResidentProgress>(), r => r.id == ResidentId(role));
            return progress == null ? "" : FriendshipLine(progress);
        }

        private void RefreshVillageContext()
        {
            if (!world || record?.adventure == null) return;
            world.FriendshipCaption = ResidentCaption;
            var gear = record.adventure.wardrobe;
            var items = gear?.items ?? Array.Empty<CatalogItem>();
            int coins = record.adventure.coins;
            var pick = Array.Find(items, item => !item.owned && item.compatible && item.price <= coins)
                ?? Array.Find(items, item => !item.owned && item.price <= coins);
            string recommendation = pick?.name ?? (Array.Exists(items, item => !item.owned) ? "" : null);
            world.UpdateVillageContext(record.care?.level ?? 1, (gear?.equippedIds?.Length ?? 0) > 0,
                pick != null, !string.IsNullOrEmpty(record.work?.tipWorkId), recommendation);
        }

        private void OpenBuddyWork(bool mayor = false)
        {
            ShowAdventurePanel("work");
            specOpen = false;
            specApproval = null;
            composeWork = false;
            workScroll = Vector2.zero;
            if (pendingWork != null) return;
            string tip = record.work?.tipWorkId;
            StartWorkRequest(mayor && !string.IsNullOrEmpty(tip) ? "tip" : "status", tip);
        }

        private void StartSpecRequest(string action)
        {
            if (pendingWork != null || record == null) return;
            var request = Interaction("work");
            request.action = action;
            if (action == "generate_spec")
            {
                request.message = specInput.Trim();
                if (request.message.Length == 0 || BasicMode || string.IsNullOrEmpty(settings.workspacePath)) return;
            }
            else if (action != "spec_status")
            {
                if (projectSpec == null) return;
                request.specId = projectSpec.specId;
                request.workspacePath = projectSpec.workspacePath;
                request.specSavePath = projectSpec.specSavePath;
                request.specMarkdown = projectSpec.specMarkdown;
                request.provider = projectSpec.provider;
                request.model = projectSpec.model;
                if (action == "execute_spec" || action == "cancel_spec")
                {
                    if (specApproval == null || !projectSpec.verifyPassed || projectSpec.state != "spec_ready") return;
                    request.approvalId = specApproval.approvalId;
                    request.resolvedCli = specApproval.resolvedCli;
                    request.approved = action == "execute_spec";
                }
            }
            specApproval = null;
            if (action == "generate_spec" || action == "spec_status")
                specLeftScroll = specRightScroll = Vector2.zero;
            GUI.FocusControl(null);
            specOpen = true;
            specNotice = "";
            pendingWork = request;
            _ = RunSpecRequest(request);
        }

        private void SyncSpecResult(GameReply reply)
        {
            if (reply.work != null) record.work = reply.work;
            if (reply.housing != null) record.housing = reply.housing;
            if (reply.care != null) record.care = reply.care;
            if (reply.adventure != null) SyncAdventureView(reply.adventure);
            else if (reply.work != null) SyncWallet(reply.work.coins);
        }

        private async Task RunSpecRequest(GameRequest request)
        {
            try
            {
                await Task.Yield();
                if (!this || pendingWork != request) return;
                if (world && (request.action == "generate_spec" || request.action == "execute_spec"))
                    world.BeginSpecWork(request.action == "generate_spec" ? "generating_spec" : "executing_spec");
                var reply = await GameBridge.CallAsync(request);
                if (!this || pendingWork != request || record?.draftId != request.draftId || notebookId != request.notebookId) return;
                if (!reply.ok || reply.spec == null)
                    throw new InvalidOperationException(reply.error ?? GameLanguage.Text("지시서를 읽지 못했어요.","Could not read the spec."));
                if (request.action == "prepare_spec")
                {
                    if (string.IsNullOrEmpty(reply.approval?.approvalId) || string.IsNullOrEmpty(reply.approval.resolvedCli) ||
                        !reply.spec.verifyPassed || request.specId != reply.spec.specId ||
                        request.specMarkdown != reply.spec.specMarkdown || request.workspacePath != reply.spec.workspacePath ||
                        request.specSavePath != reply.spec.specSavePath || request.provider != reply.spec.provider ||
                        request.model != reply.spec.model)
                        throw new InvalidOperationException(GameLanguage.Text("지시서를 다시 확인해 주세요.", "Review the spec again."));
                    specApproval = reply.approval;
                    specLeftScroll = specRightScroll = Vector2.zero;
                }
                projectSpec = reply.spec;
                composingSpec = string.IsNullOrEmpty(projectSpec.specMarkdown);
                if (request.action == "execute_spec" || request.action == "spec_status") SyncSpecResult(reply);
                if (request.action == "generate_spec" || request.action == "execute_spec")
                {
                    specLeftScroll = specRightScroll = Vector2.zero;
                    if (world && (projectSpec.state == "spec_ready" || projectSpec.state == "execution_done"))
                    {
                        world.PresentSpecWhenReady(projectSpec.state, reply.awardedNow);
                        double limit = Time.realtimeSinceStartupAsDouble + 12;
                        while (this && world && pendingWork == request && !world.SpecPresented &&
                               Time.realtimeSinceStartupAsDouble < limit) await Task.Yield();
                    }
                    else if (world) world.EndSpecWork();
                }
                if (request.action == "open_spec_folder")
                {
                    if (string.IsNullOrEmpty(reply.folder) || reply.folder != projectSpec.specSavePath ||
                        !System.IO.Directory.Exists(reply.folder))
                        throw new InvalidOperationException(GameLanguage.Text("저장 폴더를 확인해 주세요.","Check the save folder."));
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                        FileName = reply.folder, UseShellExecute = true, Verb = "open" })?.Dispose();
                }
                if (composingSpec && projectSpec.state != "none")
                    specNotice = GameLanguage.Text("이전 요청의 결과가 없어요. 자동 재시도는 하지 않아요.",
                        "No confirmed result for the last request. There is no automatic retry.");
            }
            catch (Exception error)
            {
                if (this && pendingWork == request)
                {
                    if (world) world.EndSpecWork();
                    specNotice = error.Message;
                    if (request.action == "generate_spec" || request.action == "spec_status") composingSpec = true;
                    if (request.action == "execute_spec")
                    {
                        // Recover a lost response by reading the receipt only, never by replaying a dispatch.
                        var status = new GameRequest { op = "work", action = "spec_status",
                            notebookId = request.notebookId, draftId = request.draftId };
                        var saved = await GameBridge.CallAsync(status);
                        if (!this || pendingWork != request || record?.draftId != request.draftId || notebookId != request.notebookId) return;
                        if (saved.ok && saved.spec?.specId == request.specId)
                        {
                            projectSpec = saved.spec;
                            SyncSpecResult(saved);
                            if (projectSpec.state == "execution_done" || projectSpec.state == "execution_failed") specNotice = "";
                        }
                    }
                }
            }
            finally { if (pendingWork == request) pendingWork = null; }
        }

        private void StartWorkRequest(string action, string workId = null, string rating = null)
        {
            if (pendingWork != null || record == null) return;
            var request = Interaction("work");
            request.action = action;
            request.workId = workId;
            request.rating = rating;
            if (action == "rate") request.feedback = workFeedback;
            if (action == "run")
            {
                request.mode = workMode;
                request.message = workText.Trim();
                if (BasicMode) request.jobId = selectedJob;
                else if (request.message.Length == 0) return;
            }
            if (action != "run" && retryWork?.action == action && retryWork.workId == workId && retryWork.rating == rating && retryWork.feedback == request.feedback)
                request = retryWork;
            pendingWork = request;
            workNotice = "";
            _ = ExecuteBuddyWork(request);
        }

        private async Task ExecuteBuddyWork(GameRequest request)
        {
            try
            {
                await Task.Yield();
                GameReply reply = await GameBridge.CallAsync(request);
                if (!this || pendingWork != request || record?.draftId != request.draftId || notebookId != request.notebookId) return;
                if (reply.work != null) record.work = reply.work;
                if (!reply.ok || reply.work == null)
                    throw new InvalidOperationException(reply.error ?? GameLanguage.Text("업무 기록을 읽지 못했어요.", "Could not read the work record."));
                retryWork = null;
                var work = record.work;
                // A text job can finish while another screen is open. Only settlement and
                // foreground status reads may replace the other panels' economic snapshots.
                if (request.action != "run")
                {
                    if (reply.housing != null) record.housing = reply.housing;
                    if (reply.care != null) record.care = reply.care;
                    if (reply.adventure != null) SyncAdventureView(reply.adventure);
                    else SyncWallet(work.coins);
                }
                else if (coinTarget >= 0) work.coins = coinTarget;
                RefreshVillageContext();
                workNotice = reply.line ?? "";
                if (request.action == "run")
                {
                    if (!string.IsNullOrEmpty(work.jobId))
                        workFeedback = work.jobId == "letter" ? "empathy" : work.jobId == "trail" ? "courage" : "insight";
                    composeWork = false;
                    workScroll = Vector2.zero;
                }
                if (reply.awardedNow)
                {
                    bool graded = request.action == "rate";
                    workNotice = graded
                        ? GameLanguage.Text($"경험치 +{reply.awardedXp} · {reply.awardedCoins} 코인을 받았어요!", $"+{reply.awardedXp} XP · Earned {reply.awardedCoins} coins!")
                        : GameLanguage.Text($"올리버가 격려금 {reply.awardedCoins}코인을 건넸어요.", $"Oliver gave you a {reply.awardedCoins}-coin tip.");
                    if (graded) workNotice += $"  ·  {AptitudeName(work.feedback)} +{(work.rating == "positive" ? 2 : 1)}";
                    if (graded && adventurePanel == "work") CloseAdventure();
                    if (world)
                    {
                        world.ShowCoinReward();
                        if (!graded) world.VillageFarewell(VillageRole.Mayor, true);
                    }
                    if (graded && bubble) bubble.Say(workNotice);
                }
            }
            catch (Exception ex)
            {
                if (this && pendingWork == request)
                {
                    workNotice = ex.Message;
                    retryWork = request.action == "run" ? null : request;
                    // A lost transport reply may still have committed a result. Reconcile with
                    // a local read so an explicit new dispatch never hides a ready result.
                    if (request.action == "run")
                    {
                        var status = new GameRequest { op = "work", action = "status",
                            notebookId = request.notebookId, draftId = request.draftId };
                        var saved = await GameBridge.CallAsync(status);
                        if (!this || pendingWork != request || record?.draftId != request.draftId || notebookId != request.notebookId) return;
                        if (saved.ok && saved.work != null)
                        {
                            record.work = saved.work;
                            if (coinTarget >= 0) record.work.coins = coinTarget;
                            composeWork = saved.work.state != "ready";
                            RefreshVillageContext();
                        }
                    }
                }
            }
            finally { if (pendingWork == request) pendingWork = null; }
        }

        private void ClearWorkView()
        {
            specOpen = composingSpec = false;
            specApproval = null;
            projectSpec = null;
            specInput = specNotice = "";
            pendingWork = retryWork = null;
            workText = workNotice = "";
            workScroll = Vector2.zero;
            coinTarget = -1;
            coinBadge.Reset();
            fullnessBadge.Reset();
            bondBadge.Reset();
            composeWork = boughtAccessory = boughtFurniture = false;
            journalHost = null;
        }
    }
}
