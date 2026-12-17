# Atelier Village and encounters

Walk east from the cottage, cross the creek, then pass through the timber arch. Hold WASD or the arrow keys, or click a clear patch of ground. Click a villager to approach them, or press **F** within three metres. Drag to orbit the camera and scroll to zoom.

![Atelier Village with market stalls, the fountain and its residents](Captures/0.7.0/square.jpg)

## Village directory

These are notebook coordinates `(x, z)` in the existing `yard` zone. Unity uses `(x, ground height, -z)`. A saved position in the cottage, yard or village reopens in that location. Furniture keeps its original room and yard grid.

| Landmark or resident | Notebook position | What you can do |
| --- | --- | --- |
| Timber arch | 8.10, 1.43 | Cross between the original yard and village |
| Fountain | 17.00, 1.50 | Meet the two roaming pets, rest by the benches |
| Notice board | 12.55, 3.80 | Open attendance and daily quest rewards |
| Tori the Carpenter | 14.00, −2.35 | Buy 16 cabin or 36 yard furniture designs, then choose **Place at home** to enter the matching grid |
| Luna the Tailor | 19.00, −2.35 | Preview, buy and wear any of the 36 accessories |
| Mayor Oliver | 15.45, 2.80 | Give your buddy written work, rate the result and collect an earned tip |
| Captain Bram | 25.60, 0.85 | Hear a greeting about your level and equipment, then open walking stories and the eight-dungeon map |
| Hilltop portal | 27.70, −0.50 | Select a discovered dungeon or resume an expedition |

The camera follows the buddy as it crosses the arch. The hill rises 1.45 units between x=22 and x=26.5. The fountain and five lanterns brighten between 16:30 and 20:00 local time and fade between 05:00 and 08:00. The same clock sets the light at the cabin window.

## Work and the village shops

Open **Journal → Buddy Work** at home or talk to Oliver. In Basic Mode, select a local commission to sort supplies, write Luna a letter or prepare for a trail. Rate the result and choose Insight, Empathy or Courage. A positive rating adds 2 points to the selected aptitude, and a negative rating adds 1. At 3 points, its path appears the next time you prepare an evolution. The Growth Journal lists each aptitude and resident blueprint. [Commission selection](Captures/village-work/commissions-en.png) · [Rating a result](Captures/village-work/feedback-en.png)

In AI Mode, enter a writing, translation or planning task and select **Quick** or **Thorough**. Your active Claude Code or Codex CLI returns a written answer. The notebook keeps it ready to rate across restarts. The elapsed time is measured by the service.

| Rating and mode | Under 15 s | 15–44 s | 45 s and over |
| --- | --- | --- | --- |
| Well done, Quick | 12 XP + 30 coins | 18 XP + 35 coins | 24 XP + 40 coins |
| Well done, Thorough | 24 XP + 40 coins | 32 XP + 45 coins | 40 XP + 50 coins |
| Needs work, either mode | 2 XP + 5 coins | 2 XP + 5 coins | 2 XP + 5 coins |

These are base XP amounts. Ordinary experience bonuses and the level cap apply. Oliver gives a further 3 coins on a later visit for each positively rated task. The result, rating and tip receipt belong to that buddy. Each settlement updates the existing notebook coin balance and the receipt together.

Luna sells common accessories for 50 coins and rare ones for 150. The traveler's hat is a birth gift. Regional accessories bought from Luna count as owned for dungeon rewards. You can preview before buying and equip a compatible item after purchase. Four cabin designs unlock at 5 friendship points with their respective residents. First daily conversations earn 1 point, completed daily quests earn 1 with every resident, and each purchase, work rating or guardian victory earns 2 with the corresponding resident. Tori uses the same coins and each furniture design keeps its catalog price. Click **Place at home** to take an owned piece to its cabin or yard grid, then choose a valid square to save it.

## Dungeon residents

The journal and hilltop portal both open the dungeon map. **Direct play** is selected by default. Start safely with a movement key or F, or accept the room offer with R. Move with WASD or the arrow keys. Hold Space to attack the nearest visible target in range, or click a target. Press Q for a pulse and Shift to dodge the red warning circles. Pillars block movement and attacks. Press F at the spring, the cleared north gate or the guardian's chest. Esc pauses the field. **Save & exit** keeps the room, health, enemies and cooldowns for the next visit.

Choose **Auto play** on the map before starting a room to watch the original encounter playback. A saved direct encounter resumes with direct controls.

| Region | Ordinary enemy | Guardian | Visual details |
| --- | --- | --- | --- |
| Hellgate | Ember Imp | Lava Colossus | Ember tail, rock armour and glowing fissures |
| Ice Kingdom | Frost Crystal | Ice Knight | Orbiting crystals, crown, shield and lance |
| Dream Forest | Spore Mushroom | Ancient Forest King | Spore halo, branching antlers and leaves |
| Sunken Palace | Coral Crab | Deep Crown Keeper | Coral pincers, crown, tentacles and coral armour |
| Forgotten Clockwork City | Clockwork Bot | Great Clockwork Golem | Rotating cogs and brass plates |
| Forest Ruins | Moss Snail | Stone Owl | Fallen arches, carved sundial and drifting leaves |
| Abandoned Lab | Coil Jelly | Prism Watcher | Sample tanks, broken cables and a rotating lens array |
| Ancient Dragon’s Nest | Shell Hatchling | Ancient Star Dragon | Horn-like basalt ribs, eggs, constellations and gold-edged wings |

The Forest Ruins have three rooms and a spring before the guardian. The four-room Abandoned Lab offers a sealed case and a choice to power up at a health cost. The rare five-room Ancient Dragon’s Nest ends with an optional trial for an extra rare feed. Skipping the trial still lets you earn equipment. The map previews the next unowned item in each set. Choose **View new item** after a victory and **Equip** in the catalog to wear it.

See the complete [Forest Ruins outfit](Captures/equipment-forestruins-en.png), [lab outfit](Captures/equipment-abandonedlab-en.png) and [star dragon outfit](Captures/equipment-dragonnest-en.png) on Sprout in the Windows player.

Ordinary enemies stand close to buddy height. Guardians reach twice the current buddy's height, including grown buddies. Nameplates show remaining HP. A damaging blow triggers a flash and recoil. In Auto play, use **Pause**, **1× / 3×** and **Skip** to control playback. Both modes use the same Python settlement and reward rules.

![A buddy facing the Lava Colossus](Captures/atelier-guardian.png)

### Expedition results

When an expedition ends, your buddy turns toward you. The playback controls give way to the final room number, outcome and rewards. A [draw with no payout](Captures/dungeon-results/en-draw.png) shows both final HP totals. After a [guardian victory](Captures/dungeon-results/en-victory.png), **View new item** opens the drop in the catalog. Select **Equip** to [swap the goggles for the Astral Diadem](Captures/dungeon-results/en-equipped.png). You can also return home and equip it later.

If an entrance expires while you are deciding what to do, you can still resolve that room. Winning an ordinary room ends the expedition with **Room cleared** and a solo view of your buddy.

## Wild encounters

A walk can reveal a wild buddy three metres ahead. The trail shows its element, name, level and matchup. Choose **Battle**, **Say hello** or **Flee**. A greeting uses the peaceful departure rules. A battle replays the engine's actual exchanges and displays the resulting experience and items. The same notebook can resume a pending meeting after a restart.

![A buddy meeting a wild sprout on the trail](Captures/atelier-trail.png)

The original Notebook Pets encounter selects `assets/starters-v1/{species}_{element}_stage1.png`. Unity uses this same key for all nine species (monster, plant, bird, machine, reptile, mammal, dragon, ghost and fairy) and eight elements (fire, water, thunder, nature, wind, earth, light and dark). Eyes, colours and markings come from the corresponding illustration. The front is painted from that image and the curved sides and back are inferred from its silhouette. The walking journal still supplies the name, element, level and matchup.

[Compare three original illustrations with the previous model and three angles of the new figure.](Captures/wild-reference-comparison.png)

![Nine Notebook Pets species across eight elements](Captures/atelier-wild-catalog.png)

To regenerate the figures, run `unity/Tools/World/bake_wild_references.py` with Python, Pillow, NumPy, SciPy and scikit-image. Each resource carries the SHA-256 of its canonical PNG. The editor's wild encounter check compares all 72 against the source files.

## Checking a Windows build

1. Start **NoteBuddy Atelier**, cross the bridge and visit all four NPCs, the board and the portal. Return through the cottage door. Quit and reopen in the yard to check the saved position and furniture.
2. Use the separate **Growth and Dungeon Lab** Start menu shortcut for immediate test entry into all eight dungeons. In Direct play, check movement, attack, dodge, a spring, a chest and a saved room. In Auto play, compare 1×, 3× and Skip against the resulting notebook entry.
3. Walk from the adventure journal until a wild encounter appears. Test greeting, fleeing and battle on separate meetings. In the cottage or village, feed the buddy to see three bites and a celebration. Pet it, or send a chat message through your configured AI.
4. For unattended checks, start the pinned Unity editor with `-batchmode -force-d3d11 -projectPath unity -executeMethod NoteBuddy.UnityGame.VillageChecks.Run -logFile village.log`. Run `HideoutMovementChecks.Run`, `DungeonEncounterChecks.Run` and `WildEncounterChecks.Run` separately with the same namespace and their own log files. The checks exit after play-mode verification.
5. Run `python unity/Tools/Smoke-VillageRelease.py --player "unity/Builds/Win64/NoteBuddy Atelier.exe" --out unity/Artifacts/village` on Windows to exercise the player in English and Korean using fresh temporary notebooks.
6. Run `python unity/Tools/Smoke-Expeditions.py --player "unity/Builds/Win64/NoteBuddy Atelier.exe" --out unity/Artifacts/expeditions` in a fresh output directory. It stages training and a walk through the engine, plays each route in both languages, reopens the player and replays the final request to check for duplicate loot. Add `--previous-player "<isolated 24-item build.exe>"` to check an old outfit and a pending room too. Add `--sets` to earn all twelve pieces through the player in a separate lab and reload after each full set.
7. Set `NOTEBUDDY_DUNGEON_CAPTURES` to a new folder before the dungeon PlayMode check to export the encounter frames and the transparent `ExpeditionItems.png` sheet. Review it before copying to `Assets/Resources`. The original item sheet stays separate.

## Implementation

For the direct play check, run `python tests/test_dungeon_field.py --fixtures unity/Artifacts/field-oracle.json`. Set `NOTEBUDDY_FIELD_ORACLE` to its absolute path and run `NoteBuddy.UnityGame.DungeonFieldChecks.Run` as in step 4. On a Windows QA desktop run `python unity/Tools/Smoke-DungeonField.py --player "unity/Builds/Win64/NoteBuddy Atelier.exe" --out unity/Artifacts/field-play` in a fresh directory. Use `--all` for all eight regions or `--ordinary` for a separate ordinary walk discovery.

| Area | Scripts |
| --- | --- |
| Village geometry, navigation and residents | `AtelierVillageBuilder`, `VillageLayout`, `VillageNpcInteractable`, `HideoutPaths`, `Scenery`, `HideoutWorld`, `HideoutWorldDesktop` |
| Village and journal UI | `BirthScreen`, `BirthReview`, `BirthHousing`, `BirthAdventure`, `WalkStoryModalUI`, `AdventureState` |
| Work, wallet and stores | `BuddyWorkPanelUI`, `BuddyWorkExecutor`, `GameBridge`, `BirthAiSettings`, `ItemCatalogUI`, `EvolutionPanelUI` |
| NPC acting and payout effects | `HideoutWorld`, `VillageNpcInteractable`, `PetProceduralAnimator`, `PetCareEffects` |
| Notebook settlement | `engine/work_rewards.py`, `engine/wardrobe.py`, `unity/service/buddy_work.py`, `buddy_service.py`, `buddy_collection.py`, `buddy_guard.py`, `buddy_locale.py`, `vision_cli.py`, `data/game_data.json` |
| Village and market checks | `VillageChecks`, `BirthVillageProbe`, `Smoke-VillageRelease.py`, `Smoke-Collection.py`, `test_buddy_work.py`, `test_collection_routines.py`, `test_core_api.py` |
| Dungeon models and combat playback | `DungeonEnemyCatalog`, `DungeonGenerator3D`, `DungeonModels`, `DungeonAutoExplorer`, `DungeonBattleEffects` |
| Walks and shared encounter rendering | `WildMonsterCatalog`, `WalkEncounterPresenter`, `EncounterStyle`, `PetLit.shader` |
| Care, conversation and movement reactions | `BirthCare`, `InteractionJuiceController`, `PetFeedingInteraction`, `PetProceduralAnimator`, `PetCareEffects` |
| Engine bridge and checks | `buddy_adventure.py`, `buddy_service.py`, `VillageChecks`, `DungeonEncounterChecks`, `WildEncounterChecks`, `BirthVillageProbe`, `Smoke-VillageRelease.py`, `Verify-Bundle.py` |
