#if UNITY_STANDALONE_WIN
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        // The packaged player can exercise its real world/UI bindings offscreen in a disposable lab.
        // No input injection and no calls to an AI. Each site is visited through the actual F handler.
        private async void VerifyVillagePlayer()
        {
            if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(),"-notebuddy-village-check")<0 ||
                Array.IndexOf(Environment.GetCommandLineArgs(),"-notebuddy-lab")<0 ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NOTEBUDDY_UNITY_STORE"))) return;
            string step = "opening the lab notebook";
            try
            {
                GameLanguage.SetEnglish(Array.IndexOf(Environment.GetCommandLineArgs(), "-notebuddy-check-en") >= 0);
                await ProbeUntil(()=>phase=="born" && !IsBusy);
                if(!GameBridge.Laboratory || record.housing.items.Length!=52 || record.adventure.wardrobe.items.Length!=36 ||
                    record.adventure.dungeons.Length!=8) throw new InvalidOperationException("Incomplete village services.");
                var cases=new[]{VillageRole.Carpenter,VillageRole.Tailor,VillageRole.Captain,VillageRole.Mayor,VillageRole.Board,VillageRole.Portal};
                var panels=new[]{"","catalog","growth","work","routine","dungeons"};
                for(int i=0;i<cases.Length;i++)
                {
                    step = "opening " + cases[i];
                    var position=VillageLayout.Sites[(int)cases[i]]+new Vector2(0,1.04f);
                    world.Open(record.recipeJson,original,"yard",position.x,position.y,null,record.species,
                        record.adventure.stage,record.element,record.adventure.wardrobe.equippedIds);
                    await ProbeUntil(()=>AtelierAudio.Current.CurrentPlace == AtelierAudio.Place.Village);
                    world.TalkToNearest();
                    string panel=panels[i];
                    if(i==0)
                    {
                        await ProbeUntil(()=>villageShop && !housingBusy);
                        var piece = Array.Find(record.housing.items, item => item.id == "yard-daisies" && item.count == 0 && item.price <= record.housing.coins);
                        if (piece == null) throw new InvalidOperationException("Missing affordable furniture.");
                        int balance = record.adventure.coins;
                        await ChangeHousing("buy", piece.id);
                        if (!boughtFurniture || record.housing.coins != balance-piece.price || record.adventure.coins != record.housing.coins)
                            throw new InvalidOperationException("Furniture settlement failed.");
                        step = "taking the purchase home and placing it";
                        PlaceFromVillage(piece);
                        await ProbeUntil(()=>world.HousingEditing && !housingBusy);
                        if (world.InVillage || world.Zone != piece.zone || selectedFurniture != piece.id)
                            throw new InvalidOperationException("Wrong housing zone or selected piece.");
                        await ChangeHousing("place", piece.id, new HousingPlacement { x = 15, z = 13, rotation = 270 });
                        if (!Array.Exists(record.housing.placements, entry => entry.itemId == piece.id && entry.x == 15 && entry.z == 13))
                            throw new InvalidOperationException("Furniture placement failed.");
                        world.EndHousingEdit();
                    }
                    else
                    {
                        await ProbeUntil(()=>adventurePanel==panel && !AdventureBusy);
                        if(retryAdventure!=null) throw new InvalidOperationException(adventureNotice);
                        if (cases[i] == VillageRole.Tailor)
                        {
                            const string accessory = "ember-horns";
                            int balance = record.adventure.coins;
                            RunAdventure("buy", itemId:accessory);
                            await ProbeUntil(()=>!AdventureBusy);
                            if (!boughtAccessory || record.housing.coins != balance-50 || record.housing.coins != record.adventure.coins)
                                throw new InvalidOperationException("Accessory settlement failed.");
                            RunAdventure("equip", itemId:accessory);
                            await ProbeUntil(()=>!AdventureBusy);
                            if (Array.IndexOf(record.adventure.wardrobe.equippedIds,accessory) < 0)
                                throw new InvalidOperationException("Could not wear shop purchase.");
                        }
                        if (cases[i] == VillageRole.Mayor)
                        {
                            await ProbeUntil(()=>pendingWork == null);
                            if (record.work.state != "ready") throw new InvalidOperationException("Saved work result did not resume.");
                            int balance = record.adventure.coins;
                            int elapsed = record.work.elapsedSeconds;
                            int expected = elapsed < 15 ? 30 : elapsed < 45 ? 35 : 40;
                            step = "grading the saved task";
                            StartWorkRequest("rate", record.work.workId, "positive");
                            await ProbeUntil(()=>pendingWork == null && !AdventureOpen);
                            if (record.work.state != "rated" || record.work.tipCount != 1 || record.work.rewardCoins != expected ||
                                record.housing.coins != balance+expected || record.adventure.coins != record.work.coins ||
                                record.work.xp != record.care.xp) throw new InvalidOperationException("Work rating settlement failed.");
                            step = "returning to Oliver after a positive rating";
                            await ProbeUntil(()=>!world.VillageConversationBusy);
                            world.TalkToNearest();
                            await ProbeUntil(()=>adventurePanel=="work" && pendingWork==null);
                            if (record.work.tipCount != 0 || record.adventure.coins != balance+expected+3 ||
                                record.work.coins != record.housing.coins) throw new InvalidOperationException("Mayor tip settlement failed.");
                            step = "returning after the tip has already been paid";
                            int afterTip = record.work.coins;
                            CloseAdventure();
                            await ProbeUntil(()=>!world.VillageConversationBusy);
                            world.TalkToNearest();
                            await ProbeUntil(()=>adventurePanel=="work" && pendingWork==null);
                            if (record.work.coins != afterTip) throw new InvalidOperationException("Repeated mayor tip.");
                            step = "finishing a local commission and unlocking a blueprint";
                            if (!BasicMode || record.work.commissions?.Length != 3) throw new InvalidOperationException("Missing basic commissions.");
                            selectedJob = "letter";
                            StartWorkRequest("run");
                            await ProbeUntil(()=>pendingWork==null);
                            if (record.work.jobId != selectedJob || record.work.state != "ready") throw new InvalidOperationException("Missing local letter.");
                            workFeedback = "insight";
                            StartWorkRequest("rate", record.work.workId, "negative");
                            await ProbeUntil(()=>pendingWork==null);
                            var oliver = Array.Find(record.adventure.residents, r=>r.id=="oliver");
                            var insight = Array.Find(record.adventure.aptitudes, a=>a.id=="insight");
                            if (oliver.points < oliver.target || insight.points < insight.target ||
                                Array.Find(record.housing.items, item=>item.id=="oliver-writing-table").locked)
                                throw new InvalidOperationException("Village rewards did not unlock.");
                        }
                        CloseAdventure();
                    }
                }
                step = "feeding through the care service";
                world.Open(record.recipeJson, original, "yard", 18.7f, .3f, null, record.species,
                    record.adventure.stage, record.element, record.adventure.wardrobe.equippedIds);
                int foodBefore = record.care.feedCount;
                StartCare("feed");
                await ProbeUntil(() => InteractionFree);
                if (record.care.feedCount != foodBefore - 1 || !string.IsNullOrEmpty(interactionError))
                    throw new InvalidOperationException("Meal transaction failed. " + interactionError + " " + lastLine);

                step = "entering the clockwork dungeon";
                autoDungeon = true; // This probe checks the classic Skip and playback path.
                ShowAdventurePanel("dungeons");
                RunAdventure("debug-enter", dungeonId:"clockworkcity");
                await ProbeUntil(() => !AdventureBusy && explorer);
                await ProbeUntil(()=>AtelierAudio.Current.CurrentPlace == AtelierAudio.Place.Dungeon);
                explorer.Skip();
                var expedition = record.adventure.expedition;
                step = "resolving a room through the bundled engine";
                RunAdventure("safe", expedition.choiceId, dungeonId:expedition.dungeonId);
                await ProbeUntil(() => !AdventureBusy && presentedRun != null);
                if (presentedRun.roomIndex != expedition.roomIndex || string.IsNullOrEmpty(presentedRun.id))
                    throw new InvalidOperationException("Missing room result.");
                CloseAdventure();

                step = "opening a canonical wild encounter in the packaged player";
                var encounter = new WalkEvent { kind = "wild", species = "dragon", element = "dark",
                    title = GameLanguage.Text("용족", "Dragon"), level = 4, choiceId = "package-reference",
                    attackMultiplier = 1, enemyMultiplier = 1 };
                OpenWildEncounter(encounter, "growth");
                if (!walkEncounter) throw new InvalidOperationException("The encounter did not open.");
                var figure = walkEncounter.GetComponentInChildren<WildMonsterCatalog>();
                if (!figure || figure.name != "dragon_dark_stage1" || figure.SourceHash.Length != 64 ||
                    figure.Figure.GetComponent<MeshFilter>().sharedMesh.bounds.size.z < .35f)
                    throw new InvalidOperationException("The packaged encounter lost its reference model.");
                CloseAdventure();

                step = "selecting the unlocked work evolution";
                ShowAdventurePanel("growth");
                RunAdventure("debug-ready");
                await ProbeUntil(()=>!AdventureBusy);
                OpenEvolution();
                await ProbeUntil(()=>!AdventureBusy);
                if (!Array.Exists(record.adventure.options, option=>option.id=="scholar"))
                    throw new InvalidOperationException("Work evolution is missing.");
                int stageBefore = record.adventure.stage;
                RunAdventure("evolve", record.adventure.choiceId, "scholar");
                await ProbeUntil(()=>!AdventureOpen && record.adventure.stage==stageBefore+1);
                if (record.element!="wind") throw new InvalidOperationException("Work evolution did not persist.");
                step = "checking the serving animation";
                var serving=PetFeedingInteraction.Serve(world.transform,Vector3.zero,Vector3.up,false);
                try
                {
                    if(serving.TakeBites(.05f) || !serving.TakeBites(.17f) || serving.TakeBites(.30f) ||
                        !serving.TakeBites(.51f) || !serving.TakeBites(.85f) || serving.TakeBites(1f))
                        throw new InvalidOperationException("The meal must shrink at three distinct nods.");
                }
                finally { Destroy(serving.gameObject); }
                Debug.Log("Packaged village interactions passed ("+GameLanguage.Code+").");
                Application.Quit(0);
            }
            catch(Exception ex) { Debug.LogError("Village player check failed while " + step + ". " + failure + " " + adventureNotice); Debug.LogException(ex); Application.Quit(1); }
        }

        private static async Task ProbeUntil(Func<bool> predicate)
        {
            double end=Time.realtimeSinceStartupAsDouble+30;
            while(!predicate())
            {
                if(Time.realtimeSinceStartupAsDouble>=end) throw new TimeoutException("Village player probe timed out.");
                await Task.Yield();
            }
        }
    }
}
#endif
