#if UNITY_STANDALONE_WIN
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Called only by the token-checked, temporary lab in BirthHudChecks.
    public sealed partial class HideoutWorld
    {
        internal GameObject VisitModel => (trail ?? extension)?.Root.gameObject;
        internal bool ReadyToPick => OnTrail && !finding && trailDelay<=0;
        internal bool WalkingToDesk => headingToDesk;
        internal bool ShowingBook => lapBook && lapBook.gameObject.activeInHierarchy;
        internal void WalkToHost() => Visit(village.Targets.Find(npc => VillageHours.Key(npc.Role)==hostToday));
    }

    public sealed partial class BirthScreen
    {
        private async Task Proof(string label,Func<bool> check)
        {
            hudStep = label;
            try { await ProbeUntil(check); }
            catch (TimeoutException)
            {
                throw new InvalidOperationException($"{label} timed out. Panel {adventurePanel}, room {world.Annex ?? world.Zone}, " +
                    $"busy {lifeBusy}/{lifeRefreshing}/{world.InteractionBusy}, message {lifeMessage}, position {world.CurrentPosition}, focused {Application.isFocused}");
            }
        }

        private async Task LifeShot(string title)
        {
            await Task.Delay(480);
            await CaptureHud(title+"-"+GameLanguage.Code);
        }

        private async Task JourneyPage(int section)
        {
            await PressHud("life.open");
            await Proof("refresh day",()=>LifePanel && LifeFree && !lifeRefreshing);
            if (section!=0) await PressHud("life.tab."+section);
        }

        private async Task VisitAnnex(string room)
        {
            await JourneyPage(1);
            await PressHud("life.go."+room);
            await Proof("enter "+room,()=>world.Annex==room && !AdventureOpen && world.CanTravel);
            await HudReady("life.station");
            HudLabel("life.station");
            HudExpect(!controls.ContainsKey("housing.open"),"Home placement available during a temporary visit.");
            HudExpect(world.StepManualMovement(Vector2.right,.05f,out _),"Annex movement did not use the manual controller.");
            for(int i=0;i<30;i++) world.StepManualMovement(Vector2.zero,.05f,out _);
        }

        // Retain the exact instances that were mounted. Other scenes can own identically named assets.
        private List<UnityEngine.Object> VisitResources()
        {
            var root=world.VisitModel;
            HudExpect(root,"No active keepsake or room to inspect.");
            var owned=new List<UnityEngine.Object> { root };
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) owned.Add(filter.sharedMesh);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true)) owned.Add(renderer.sharedMaterial);
            HudExpect(owned.Count>2 && owned.TrueForAll(item=>item),"Empty visit model.");
            return owned;
        }

        private async Task CheckVisitCleanup(List<UnityEngine.Object> owned)
        {
            // Unity defers Destroy until the end of the frame.
            await Task.Yield();
            await Task.Yield();
            foreach (var item in owned)
                if (item) throw new InvalidOperationException("Retained visit resource: "+item.name);
        }

        private async Task ReturnHome(Vector2 spot,string zone,bool byDoor)
        {
            var owned=VisitResources();
            if (byDoor) await PressHud("door");
            else { await JourneyPage(1); await PressHud("life.return"); }
            await Proof("return from visit",()=>!world.Visiting && !AdventureOpen && world.Zone==zone);
            await CheckVisitCleanup(owned);
            HudExpect(Vector2.Distance(world.CurrentPosition,spot)<.01f,"Temporary visit overwrote the home location.");
            HudExpect(string.IsNullOrEmpty(GameBridge.PositionError),"Could not save the original location.");
            bubble.Dismiss();
        }

        private async Task CheckTrail(NotebookTheme theme,bool practice)
        {
            theme.Select();
            world.RefreshNotebookBackdrop();
            await Proof("lighting "+theme.Id,()=>!world.ChangingLight);
            await JourneyPage(0);
            if (theme.Id=="icekingdom" && !practice) await LifeShot("today");
            await PressHud("life.play");
            HudExpect(world.OnTrail && !LifePanel && world.Practicing==practice,"Pastime did not start in the expected mode.");
            for (int i=1;i<=3;i++)
            {
                await Proof("place "+theme.Id+" "+i,()=>world.ReadyToPick);
                var pixel=world.TrailScreenPoint;
                HudExpect(pixel.x>0 && pixel.y>0 && pixel.x<Screen.width && pixel.y<Screen.height,"Collectible outside camera.");
                if (i==1 && !practice) await LifeShot("find-"+theme.Id);
                world.Pick(pixel);
                await Proof("collect "+theme.Id+" "+i,()=>world.TrailStep==i && LifeFree);
            }
            HudExpect(Book.HasSeal(theme.Id) && Book.Steps(theme.Id)==3,"Unstamped theme "+theme.Id);
            bubble.Dismiss();
            if (!practice) await LifeShot(theme.Id=="icekingdom" ? "snowman" : "made-"+theme.Id);
            var owned=VisitResources();
            await PressHud("life.stop");
            await CheckVisitCleanup(owned);
            HudExpect(!world.OnTrail,"Leftover pastime.");
        }

        private async Task CheckDailyLife(string[] args,string language)
        {
            HudExpect(GameBridge.Laboratory && Book!=null && Book.garden!=null,"Missing isolated daily state.");
            HudExpect(!automaticChecks && !updating && latestBuild==null,"Started a network check without consent.");
            if (Array.IndexOf(args,"-notebuddy-life-restart")>=0)
            {
                HudExpect(!world.Visiting && Book.claimed && Book.paid && Book.seals.Length==7 && Book.garden.stage=="rest",
                    "Festival, garden or stamps lost after restarting.");
                await JourneyPage(2);
                await Proof("read restored diary",()=>diaryPicture && diaryPicture.width==320 && diaryPicture.height==180);
                HudExpect(Book.pages[0].line.Contains(GameLanguage.English ? "I " : "우리"),"Restored diary language changed.");
                await LifeShot("reopened");
                return;
            }

            await CheckHomeHud(language);
            string identity=record.draftId;
            int coins=Book.coins;
            await PressHud("settings.open");
            await PressHud("settings.updates");
            await HudReady("settings.updates.check");
            HudLabel("settings.updates.check");
            HudLabel("settings.updates.auto");
            if (Array.IndexOf(args,"-notebuddy-check-release")>=0)
            {
                await PressHud("settings.updates.check");
                await Proof("read public versions",()=>!updating);
                HudExpect(latestBuild!=null && !downloading,"Release check tried to download.");
                Debug.Log("Player version check "+installedVersion+" · "+latestBuild.status+" · "+latestBuild.version);
            }
            await LifeShot("updates");
            await PressHud("settings.updates.back");
            await PressHud("settings.close");
            var standard=Array.Find(NotebookTheme.All,t=>t.Id=="notebook");
            world.LightingHour = ()=>12f;
            standard.Select();
            world.RefreshNotebookBackdrop();
            await Proof("home lighting",()=>!world.ChangingLight);
            bubble.Dismiss();
            await LifeShot("creek");
            // The background snapshot must use the game camera, with no desktop capture.
            welcomeAt=Time.unscaledTime+90;
            snapTime=0;
            await Proof("automatic snapshot",()=>Book.HasSnapshot && lifeQueue.IsCompleted);
            var page = Interaction("life");
            page.action="page";
            page.day=Book.day;
            var firstPhoto=await GameBridge.CallAsync(page);
            HudExpect(firstPhoto.ok && firstPhoto.image?.Length>800,"Empty automatic picture.");
            File.WriteAllBytes(Path.Combine(hudDirectory,"automatic-"+language+".jpg"),Convert.FromBase64String(firstPhoto.image));
            HudExpect(Book.coins==coins && record.care.history?.Length is null or 0,"Daily snapshot sent a message or paid coins.");
            await JourneyPage(0);
            HudLabel("life.motion");
            HudLabel("life.play");
            HudExpect(!world.HandlePhotoKey(KeyCode.H),"Daily journal leaked the photo shortcut.");
            await PressHud("life.motion");
            HudExpect(!world.SelfDirected,"Autonomy option stayed on.");
            await PressHud("life.motion");
            await PressHud("life.autoPhoto");
            HudExpect(!dailyPhoto,"Automatic snapshot option failed.");
            await PressHud("life.autoPhoto");
            await PressHud("life.close");

            if (world.Zone!="room") await PressHud("door");
            await Proof("home library",()=>world.Zone=="room");
            bubble.Dismiss();
            HudExpect(world.BeginHabit(HideoutWorld.Habit.Read) && world.Routine==HideoutWorld.Habit.Read,"No reachable book in the cabin.");
            if (Application.isFocused)
            {
                await Proof("read by desk",()=>world.ShowingBook);
                await LifeShot("reading");
            }
            await PressHud("care.pet");
            await Proof("care interrupted the habit",()=>world.Routine==HideoutWorld.Habit.None && !world.ShowingBook &&
                InteractionFree && !world.InteractionBusy && !string.IsNullOrEmpty(lastLine));
            bubble.Dismiss();
            await JourneyPage(0);
            await PressHud("life.motion");
            await PressHud("life.close");
            var start=world.CurrentPosition;
            var zone=world.Zone;
            string placements=JsonUtility.ToJson(record.housing);
            await VisitAnnex("garden");
            await PressHud("life.station");
            await Proof("arrive at seed bed",()=>LifePanel && journalSection==4 && !lifeRefreshing);
            await PressHud("life.sow.sunflower");
            await Proof("plant the seed",()=>Book.garden.stage=="seed" && !lifeBusy && !LifePanel);
            await PressHud("life.station");
            await Proof("water the plot",()=>Book.garden.stage=="sprout" && !lifeBusy);
            bubble.Dismiss();
            await ReturnHome(start,zone,true);
            await VisitAnnex("library");
            await LifeShot("library");
            int revision=Book.revision;
            await PressHud("life.station");
            await Proof("read a book",()=>Book.revision>revision && world.AtDesk && !lifeBusy);
            await ReturnHome(start,zone,false);
            HudExpect(JsonUtility.ToJson(record.housing)==placements,"A station changed home placement.");
            await PressHud("door");
            await Proof("return to yard",()=>world.Zone=="yard");

            foreach (var theme in NotebookTheme.All)
            {
                await CheckTrail(theme,false);
                HudExpect(Book.coins==coins+5 && coinTarget==Book.coins,"A second theme paid again or the wallet disagreed.");
            }
            await CheckTrail(standard,true);
            HudExpect(Book.coins==coins+5 && Book.seals.Length==7,"Practice paid extra coins.");
            start=world.CurrentPosition;
            zone=world.Zone;
            await VisitAnnex("attic");
            revision=Book.revision;
            await PressHud("life.station");
            await Proof("observe the stars",()=>Book.revision>revision && !lifeBusy && world.AtDesk);
            bubble.Dismiss();
            await LifeShot("attic");

            string photograph=Path.Combine(hudDirectory,"postcard-"+language+".png");
            HudExpect(world.HandlePhotoKey(KeyCode.H),"Could not photograph the observatory.");
            revision=Book.revision;
            StartCoroutine(world.SavePhotoFrame(photograph,true));
            await Proof("attach the F9 image",()=>File.Exists(photograph) && Book.HasSnapshot && Book.revision>revision);
            HudExpect(world.HandlePhotoKey(KeyCode.H),"Could not return to the observatory.");
            var newPhoto=await GameBridge.CallAsync(page);
            HudExpect(newPhoto.ok && newPhoto.image!=firstPhoto.image,"F9 did not replace the automatic photograph.");
            await ReturnHome(start,zone,true);
            await VisitAnnex("garden");
            while (RemainingGrowth>0) await Task.Delay(300);
            await Proof("ripe sunflower",()=>Book.garden.stage=="ripe" && !lifeRefreshing);
            await LifeShot("garden");
            await PressHud("life.station");
            await Proof("harvest",()=>Book.garden.stage=="rest" && !lifeBusy);
            HudExpect(Book.garden.count==1 && Book.coins==coins+8,"Harvest did not settle once.");
            await ReturnHome(start,zone,false);

            await JourneyPage(3);
            HudExpect(Book.taskDone && !Book.visited && !Book.claimed,"Invalid pre-festival state.");
            await PressHud("life.close");
            world.WalkToHost();
            await Proof("reach today's host",()=>world.InVillage && (villageShop || AdventureOpen) && !villageVisitPending &&
                !AdventureBusy && pendingWork==null && !housingBusy);
            if (villageShop) CloseFurnitureShop(); else CloseAdventure();
            await Proof("leave host",()=>!world.VillageConversationBusy && world.CanTravel);
            await LifeShot("plaza");
            await JourneyPage(3);
            HudExpect(Book.visited && !Book.claimed,"Host visit did not update the invitation.");
            await LifeShot("village");
            await PressHud("life.claim");
            await Proof("claim the festival",()=>!lifeBusy && Book.claimed);
            HudExpect(coinTarget==coins+16 && Book.coins==coinTarget,"Incorrect shared wallet.");
            await PressHud("life.tab.2");
            await Proof("diary photo",()=>diaryPicture && diaryPicture.width==320 && diaryPicture.height==180);
            await LifeShot("diary");
            HudExpect(Book.pages[0].count>=14 && record.draftId==identity,"Diary lost a visit or replaced the buddy.");
            await PressHud("life.close");
            await PressHud("settings.open");
            await PressHud("settings.language");
            await Proof("change language",()=>!IsBusy && GameLanguage.Code!=language);
            HudExpect(Book.pages[0].line.Contains(GameLanguage.English ? "I " : "우리") && record.draftId==identity,"Diary translation mismatch.");
            await PressHud("settings.language");
            await Proof("restore language",()=>!IsBusy && GameLanguage.Code==language);
            await PressHud("settings.close");
            HudExpect(VillageHours.Orders("luna",9) && !VillageHours.Orders("luna",10) && VillageHours.Orders("luna",21)
                && VillageHours.Orders("tori",6) && !VillageHours.Orders("tori",7) && VillageHours.Orders("tori",19),
                "Shop boundaries did not use the service clock.");
            await VisitAnnex("library");
            GameBridge.FlushPositions();
            HudExpect(string.IsNullOrEmpty(GameBridge.PositionError),"Home save failed at shutdown.");
            Debug.Log($"Daily totals · {Book.seals.Length} seals, {Book.pages[0].count} events, "+
                $"{Book.coins-coins} coins, {Book.garden.count} harvest, {Book.day}.");
        }
    }
}
#endif
