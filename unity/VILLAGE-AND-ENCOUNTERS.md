# Atelier Village and encounters

Walk east from the cottage, cross the creek, then pass through the timber arch. Hold WASD or the arrow keys, or click a clear patch of ground. Click a villager to approach them, or press **F** within three metres. Drag to orbit the camera and scroll to zoom.

![Atelier Village with the cottage footbridge, stalls, fountain, residents and hilltop portal](Captures/atelier-village.png)

## Village directory

These are notebook coordinates `(x, z)` in the existing `yard` zone. Unity uses `(x, ground height, -z)`. A saved position in the cottage, yard or village reopens in that location. Furniture keeps its original room and yard grid.

| Landmark or resident | Notebook position | What you can do |
| --- | --- | --- |
| Timber arch | 8.10, 1.43 | Cross between the original yard and village |
| Fountain | 17.00, 1.50 | Meet the two roaming pets, rest by the benches |
| Notice board | 12.55, 3.80 | Open attendance and daily quest rewards |
| Tori the Carpenter | 14.00, −2.35 | Shop the 12 cabin and 36 yard furniture designs |
| Luna the Tailor | 19.00, −2.35 | Preview and equip the 24 catalog accessories |
| Mayor Oliver | 15.45, 2.80 | Hear a care tip or encouragement for the day |
| Captain Bram | 25.60, 0.85 | Open the adventure journal, walking stories and dungeon map |
| Hilltop portal | 27.70, −0.50 | Select a discovered dungeon or resume an expedition |

The camera follows the buddy as it crosses the arch. The hill rises 1.45 units between x=22 and x=26.5. Five lamps turn on at 18:00 and turn off at 06:00 local time.

## Dungeon residents

| Region | Ordinary enemy | Guardian | Visual details |
| --- | --- | --- | --- |
| Hellgate | Ember Imp | Lava Colossus | Ember tail, rock armour and glowing fissures |
| Ice Kingdom | Frost Crystal | Ice Knight | Orbiting crystals, crown, shield and lance |
| Dream Forest | Spore Mushroom | Ancient Forest King | Spore halo, branching antlers and leaves |
| Sunken Palace | Coral Crab | Deep Crown Keeper | Coral pincers, crown, tentacles and coral armour |
| Forgotten Clockwork City | Clockwork Bot | Great Clockwork Golem | Rotating cogs and brass plates |

Ordinary enemies stand close to buddy height. Guardians reach twice the current buddy's height, including grown buddies. The world-space name plate shows the engine's HP. A damaging blow triggers a 0.12-second white flash and recoil. Use **Pause**, **1× / 3×** and **Skip** to control playback. The Python engine settles a room and its rewards once.

![A buddy facing the Lava Colossus](Captures/atelier-guardian.png)

## Wild encounters

A walk can reveal a wild buddy three metres ahead. The trail shows its element, name, level and matchup. Choose **Battle**, **Say hello** or **Flee**. A greeting uses the peaceful departure rules. A battle replays the engine's actual exchanges and displays the resulting experience and items. The same notebook can resume a pending meeting after a restart.

![A buddy meeting a wild sprout on the trail](Captures/atelier-trail.png)

The original Notebook Pets encounter selects `assets/starters-v1/{species}_{element}_stage1.png`. Unity uses this same key for all nine species (monster, plant, bird, machine, reptile, mammal, dragon, ghost and fairy) and eight elements (fire, water, thunder, nature, wind, earth, light and dark). Eyes, colours and markings come from the corresponding illustration. The front is painted from that image and the curved sides and back are inferred from its silhouette. The walking journal still supplies the name, element, level and matchup.

[Compare three original illustrations with the previous model and three angles of the new figure.](Captures/wild-reference-comparison.png)

![Nine Notebook Pets species across eight elements](Captures/atelier-wild-catalog.png)

To regenerate the figures, run `unity/Tools/World/bake_wild_references.py` with Python, Pillow, NumPy, SciPy and scikit-image. Each resource carries the SHA-256 of its canonical PNG. The editor's wild encounter check compares all 72 against the source files.

## Checking a Windows build

1. Start **NoteBuddy Atelier**, cross the bridge and visit all four NPCs, the board and the portal. Return through the cottage door. Quit and reopen in the yard to check the saved position and furniture.
2. Use the separate **Growth and Dungeon Lab** Start menu shortcut for immediate test entry into all five dungeons. Pick a route and watch a strike, a guardian and the end of the encounter. Compare 1×, 3× and Skip against the resulting notebook entry.
3. Walk from the adventure journal until a wild encounter appears. Test greeting, fleeing and battle on separate meetings. In the cottage or village, feed the buddy to see three bites and a celebration. Pet it, or send a chat message through your configured AI.
4. For unattended checks, start the pinned Unity editor with `-batchmode -force-d3d11 -projectPath unity -executeMethod NoteBuddy.UnityGame.VillageChecks.Run -logFile village.log`. Run `HideoutMovementChecks.Run`, `DungeonEncounterChecks.Run` and `WildEncounterChecks.Run` separately with the same namespace and their own log files. The checks exit after play-mode verification.
5. Run `python unity/Tools/Smoke-VillageRelease.py --player "unity/Builds/Win64/NoteBuddy Atelier.exe" --out unity/Artifacts/village` on Windows to exercise the player in English and Korean using fresh temporary notebooks.

## Implementation

| Area | Scripts |
| --- | --- |
| Village geometry, navigation and residents | `AtelierVillageBuilder`, `VillageLayout`, `VillageNpcInteractable`, `HideoutPaths`, `Scenery`, `HideoutWorld`, `HideoutWorldDesktop` |
| Village and journal UI | `BirthScreen`, `BirthReview`, `BirthHousing`, `BirthAdventure`, `WalkStoryModalUI`, `AdventureState` |
| Dungeon models and combat playback | `DungeonEnemyCatalog`, `DungeonGenerator3D`, `DungeonModels`, `DungeonAutoExplorer`, `DungeonBattleEffects` |
| Walks and shared encounter rendering | `WildMonsterCatalog`, `WalkEncounterPresenter`, `EncounterStyle`, `PetLit.shader` |
| Care, conversation and movement reactions | `BirthCare`, `InteractionJuiceController`, `PetFeedingInteraction`, `PetProceduralAnimator`, `PetCareEffects` |
| Engine bridge and checks | `buddy_adventure.py`, `buddy_service.py`, `VillageChecks`, `DungeonEncounterChecks`, `WildEncounterChecks`, `BirthVillageProbe`, `Smoke-VillageRelease.py`, `Verify-Bundle.py` |
