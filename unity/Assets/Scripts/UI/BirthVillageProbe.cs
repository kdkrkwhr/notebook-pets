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
                if(!GameBridge.Laboratory || record.housing.items.Length!=48 || record.adventure.wardrobe.items.Length!=24 ||
                    record.adventure.dungeons.Length!=5) throw new InvalidOperationException("Incomplete village services.");
                var cases=new[]{VillageRole.Carpenter,VillageRole.Tailor,VillageRole.Captain,VillageRole.Board,VillageRole.Portal};
                var panels=new[]{"","catalog","growth","routine","dungeons"};
                for(int i=0;i<cases.Length;i++)
                {
                    step = "opening " + cases[i];
                    var position=VillageLayout.Sites[(int)cases[i]]+new Vector2(0,1.04f);
                    world.Open(record.recipeJson,original,"yard",position.x,position.y,null,record.species,
                        record.adventure.stage,record.element,record.adventure.wardrobe.equippedIds);
                    world.TalkToNearest();
                    string panel=panels[i];
                    if(i==0)
                    {
                        await ProbeUntil(()=>villageShop && !housingBusy);
                        villageShop=false; world.SetActivityPaused(false);
                    }
                    else
                    {
                        await ProbeUntil(()=>adventurePanel==panel && !AdventureBusy);
                        if(retryAdventure!=null) throw new InvalidOperationException(adventureNotice);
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
                ShowAdventurePanel("dungeons");
                RunAdventure("debug-enter", dungeonId:"clockworkcity");
                await ProbeUntil(() => !AdventureBusy && explorer);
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
