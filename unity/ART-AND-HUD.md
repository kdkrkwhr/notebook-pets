# Atelier art and controls

## Home HUD

| Place | Controls |
| --- | --- |
| Upper left | Buddy name, fullness and bond gauges, coins, and the Decorate button. Hover a gauge to read its value. |
| Upper right | Journal, Desktop, Cabin/Yard and Settings. Narrow windows show these four buttons as icons. |
| Bottom | Feed, Snack, Pet, Play and Sleep. The chat capsule has send and history buttons. Enter sends a message and Escape releases the input. |
| Settings | General holds language, desktop size, transparent or paper backdrop, the guide and photo mode. AI connection holds the active CLI, model and executable. Under Notebook data, starting a new buddy opens a separate confirmation. Cancel returns to Settings. Confirm archives the notebook and opens a fresh sketchbook. The three most recent reset backups are retained. |

Open **Settings → General → Theme** in the studio or hideout to choose one of the seven original notebook palettes. A fresh profile uses **Quiet Night**. The picker previews each palette immediately and remembers it on this PC. The ruling around the diorama follows the notebook colors. The drawing sheet, original artwork and figurine keep their pigments.

![The English home HUD](Captures/notebook-themes/home-en.jpg)

![The seven notebook palettes in the English settings](Captures/notebook-themes/themes-en.jpg)

## Photographing your buddy

In the room, yard or village, press **H** or choose **Settings → Photo mode**. Drag the left mouse button to orbit and scroll to zoom. **F9** saves a full-resolution PNG under **Pictures/NoteBuddy Atelier**. **H** or **Esc** returns to your previous framing. The shortcut yields to chat, notebook pages, housing and encounters. Opening the camera from Settings returns you to Settings when you finish.

![A photo saved by the Windows player with the interface hidden](Captures/0.7.0/photo-en.jpg)

## Rendering

| Component | Settings and scope |
| --- | --- |
| Home lighting | A global Volume on the home camera’s volume layer uses HDR, ACES, white balance +7, daytime exposure +0.1 and contrast −4. Local time adjusts the exposure and colour continuously through dusk and night. Bloom uses a 0.91 threshold and 0.16 intensity at quarter resolution. Vignette intensity is 0.135. |
| Contact shadows | The home renderer uses half-resolution, four-sample SSAO with a 0.27 radius. A single 2048 shadow atlas covers 46 metres with high-quality soft filtering. Photo mode raises the atlas to 4096 on supported hardware and restores the previous resolution on exit. |
| Cabin | The round window anchors the translucent beams. Up to 48 motes drift through the light. Props and the room geometry occlude the beams. |
| Creek and paths | Shared tiled noise varies the timber, turf, foliage and paving. Animated ripples, foam and reflected light follow the creek mesh. Clustered plantings share meshes and materials. |
| Camera | The depth-aware aperture uses an orthographic depth conversion and the buddy’s visible bounds. The desktop pet and model previews use their original renderer. |

The world code lives in [AtelierVisualMaster](Assets/Scripts/World/AtelierVisualMaster.cs), [AtelierPhotoAperture](Assets/Scripts/World/AtelierPhotoAperture.cs), [PhotoCaptureMode](Assets/Scripts/World/PhotoCaptureMode.cs), [StorybookScenery](Assets/Scripts/World/StorybookScenery.cs), [Scenery](Assets/Scripts/World/Scenery.cs) and [AtelierVillageBuilder](Assets/Scripts/World/AtelierVillageBuilder.cs). Shaders and the volume profile are in [the home resources](Assets/Resources/Hideout). [AtelierUITheme](Assets/Scripts/UI/AtelierUITheme.cs) draws the home controls. [SettingsModalUI](Assets/Scripts/UI/SettingsModalUI.cs) and [DesktopAppearance](Assets/Scripts/World/DesktopAppearance.cs) manage their settings.

## Checking a Windows build

1. Build the installer with `.\tools\release-windows.ps1`.
2. With Python, Pillow and pywin32 installed, run the following from the repository root. The HUD test starts the player on a private Windows desktop with a disposable notebook. It captures the actual English and Korean frames without taking control of the current desktop.

   ```powershell
   $player = "unity/Builds/Win64/NoteBuddy Atelier.exe"
   python unity/Tools/Smoke-HudPhoto.py --player $player --out unity/Artifacts/HudPhoto
   python unity/Tools/Smoke-VillageRelease.py --player $player --out unity/Artifacts/Village
   ```

3. To render the same views before and after an art change, set `NOTEBUDDY_UNITY_STORE` and `NOTEBUDDY_ART_OUTPUT` to disposable directories. Run the pinned editor with `-batchmode -force-d3d11 -projectPath unity -notebuddy-art-check -executeMethod NoteBuddy.UnityGame.AtelierArtChecks.Run`. The check writes ten 1920×1080 frames and a CSV, including the workshop and square at noon, dusk and night. It measures 24 warmed renders per view, including synchronous GPU readback. These timings measure the test render path and should be compared on the same GPU.


On an Intel Iris Xe with Direct3D 11, the release check measured the following synchronous render times in milliseconds. Each figure is the median of 24 frames at 1920×1080. The before column uses the same camera test on the 0.6.2 source.

| View | Before | 0.7.0 home | 0.7.0 photo |
| --- | ---: | ---: | ---: |
| Creek | 15.78 | 24.91 | 40.58 |
| Workshop | 11.53 | 18.66 | 36.47 |
| Village square | 24.29 | 21.58 | 46.50 |
