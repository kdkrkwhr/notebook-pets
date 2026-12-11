# NoteBuddy Atelier

**Windows x64 · Game 0.6.2 · Unity 6000.3.30f1**　[한국어](README.ko.md)

Draw a buddy in your notebook and meet it as a 3D character. Click the yard to watch it find a path across the creek. Follow it through the book-roof cottage door to see your drawing framed on the wall.

![A 3D buddy outside the book-roof cottage, beside a creek and footbridge](unity/Captures/yard.png)

Open **Decorate** to place and rotate room or garden furniture. The portrait on the cabin wall opens the memory notebook with your original drawing, past evolutions, first guardian victories and saved conversations.

Cross the footbridge and follow the wooden arch into Atelier Village. Press **F** near a villager or click them to talk. Mayor Oliver opens Buddy Work. Rate your buddy’s written answer to earn XP and coins, then visit Oliver after a positive rating for a tip. Spend coins on Luna’s accessories or Tori’s furniture. Captain Bram keeps the walk journal and dungeon map. The notice board holds daily gifts and quests.

Walks can bring one of the 72 original species and element illustrations to the trail as a textured 3D figure. Dungeons have a resident enemy and a guardian for each region. [Village map, encounter guide and screenshots](unity/VILLAGE-AND-ENCOUNTERS.md)

## Language

Starting with 0.5.1, the game opens in Korean on Korean Windows and in English on other systems. Choose **English** or **한국어** in the sketchbook or AI settings to switch. Your choice carries over to the next launch. Both languages use the same drawings, buddy, and notebook. Existing names and conversations keep their original wording.

[English sketchbook](unity/Captures/english-sketchbook.png) · [Item catalog](unity/Captures/english-catalog.png) · [Walk story](unity/Captures/english-walk.png)

## First play

[All releases](https://github.com/kdkrkwhr/notebook-pets/releases) · [SHA-256 checksum](https://github.com/kdkrkwhr/notebook-pets/releases/latest/download/NoteBuddy-Atelier-Setup.exe.sha256)

1. [Download the Windows x64 installer](https://github.com/kdkrkwhr/notebook-pets/releases/latest/download/NoteBuddy-Atelier-Setup.exe), run it and open **NoteBuddy Atelier** from the Windows Start menu. For a source checkout, use the build steps below.
2. Choose **Draw** to sketch, or **Upload Image** for a still PNG, JPEG or WebP. Files can be up to 16 MiB and 4096 pixels on each side. The game preserves the aspect ratio and prepares a PNG of up to 2048 pixels per side and 4 MiB.
3. Connect a signed-in Claude Code or Codex CLI in **AI Settings**. Choose **Bring My Drawing to Life** to send the drawing to that AI. It chooses one of four sculpted bodies, head ornaments, back pieces, a tail, coat markings and two pigments from the subject.
4. Drag the 3D preview to turn the figurine. Changing species previews a different fitted set. Returning to the suggested species restores the AI selection. Changing element swaps the enamel badge. Choose a name and confirm. If you have an unfinished draft from an earlier version, use **Create SD with AI** on a 0.5.3 draft or **Redraw with AI** on an older local draft.

| Drawing | Importing a picture |
| --- | --- |
| ![Notebook drawing tools with ink colors and brush sizes](unity/Captures/drawing.png) | ![A picture loaded from a file in the game](unity/Captures/upload.png) |
| **AI settings** | **Birth preview** |
| ![Settings for the active CLI and model](unity/Captures/settings.png) | ![Original drawing beside the generated 3D buddy](unity/Captures/figurine-birth.png) |

[Turned view of the same hatchling](unity/Captures/figurine-turned.png) · [The hatchling in its yard](unity/Captures/figurine-home.png)

## In the cottage

Hold **WASD** or the **arrow keys** to steer, or click the ground to walk to a spot. While typing in chat, press **Escape** to return to movement. Your buddy goes around furniture and crosses the creek at the bridge. **Drag** to rotate the camera and **scroll** to zoom. Click the door or use the on-screen door button to walk between the yard and the room. The game saves the drawing, character and last position under your Windows user profile. You can return to the cottage offline.

![Inside the cottage, with the buddy on a rug and its drawing on the wall](unity/Captures/room.png)

Use the care buttons to feed your buddy, give a snack, play or put it to bed. Click or rub its body to pet it. Send a message from the chat field to get a reply from your configured AI in a speech bubble above your buddy.

Choose **Visit Desktop** to bring your buddy onto the Windows desktop. Drag to move it. Right-click for food, a snack, chat or **Return Home** to return to the same spot in the cottage.

Choose the **New Buddy** button and confirm to start another drawing with the same AI settings. The game keeps the three most recent automatic notebook backups.

[Watch the buddy move](unity/Captures/movement.gif) · [Notebook reset screen](unity/Captures/reset.png)

Open the **Adventure Journal** in the cottage to preview and equip 24 accessories, continue a three-chapter walking story, or claim attendance and daily quest rewards. [Equipment and routine guide in Korean](unity/README.md#아이템-도감과-오늘의-일과)

Open the journal in the cottage to train, take walks and choose among three evolution routes when eligible. Inspect past forms in the 3D growth album. Walks can reveal one of five dungeons with room choices, guardian combat and regional collectibles. The separate **NoteBuddy - Growth and Dungeon Lab** Start menu shortcut opens a disposable gameplay profile for immediate evolution and dungeon entry.

## Build from source

Check out the `release-unity` branch. On Windows, install the pinned Unity Editor with Windows Standalone (Mono) support, Inno Setup 6, and Python 3.11 or newer. Run the following command from the repository root. [Pinned editor version](unity/ProjectSettings/ProjectVersion.txt)

```powershell
.\tools\release-windows.ps1
```

The build produces `unity/Builds/Win64/NoteBuddy Atelier.exe` and `dist/NoteBuddy-Atelier-Setup.exe`. The installer includes the game and its local Python service. To work in the editor, open the [Unity project](unity) and run [the Notebook scene](unity/Assets/Scenes/Notebook.unity).

The companion `.exe.sha256` file is also saved in `dist/`. The editor menu **Build > Build Windows x64 Release** builds the player and its offline service. The installer and release use the version in the root `VERSION` file.

To publish both files to GitHub Releases, push your source commit, sign in with `gh auth login` and run the following command.

```powershell
.\tools\release-windows.ps1 -Publish
```

[Unity game and build guide in Korean](unity/README.md) · [Local service and save format](unity/service/README.md) · [Shared engine API](engine/game_api.py) · [MIT license](LICENSE)
