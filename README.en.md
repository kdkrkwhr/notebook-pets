# Notebook Pets · Notebuddy

**Anna · [Unity for Windows](https://github.com/kdkrkwhr/notebook-pets/tree/release) · [Web](https://kdkrkwhr.github.io/notebook-pets/) · [Android](https://github.com/kdkrkwhr/notebook-pets/tree/release-android)**

**Python CLI/MCP distribution in preparation:** a lightweight terminal companion game with optional MCP status access. Not yet published to PyPI; saves are separate from Anna, desktop and Android. [Usage](cli/README.md) · [Publishing](cli/PUBLISHING.md)

[한국어](README.md) · **English**

[Documentation index](docs/README.md) · [Installed app and deployment status](anna/HANDOFF.md)

**Draw a little friend. Care for them, talk to them, and go on adventures together.**

Notebuddy is a companion game about growing alongside one AI friend. Start with a drawing, a photo or a surprise companion. Share your day, build a routine, discover stories and pixel dungeons on walks, and keep a little album of your friend's growth.

## Legacy Windows and Mac downloads

**NoteBuddy Desktop 0.1.0a3 · Preview** — Install NoteBuddy to create a friend from a drawing or photo, chat, care, explore, evolve, and enjoy a pixel home.

**New: Claude Code support** — Use your Claude subscription for chat, image analysis and character creation. Claude draws SVG artwork that the app renders locally to PNG, with a vector illustration style. No Codex account or separate image API key is required.

**Call outside** — Use the button beside AI settings to let your pixel friend roam the desktop. Their portrait becomes white while they are outside and returns when you bring them inside. This feature makes no AI requests.

| Your computer | Download |
| --- | --- |
| Windows 10/11 · x64 | [Windows installer (.exe)](https://github.com/kdkrkwhr/notebook-pets/releases/download/desktop-v0.1.0a3/NoteBuddy-0.1.0a3-windows-x64-setup.exe) |
| macOS 15+ · Apple Silicon (M series) | [Mac Apple Silicon (.dmg)](https://github.com/kdkrkwhr/notebook-pets/releases/download/desktop-v0.1.0a3/NoteBuddy-0.1.0a3-macos-arm64.dmg) |
| macOS 15+ · Intel | [Mac Intel (.dmg)](https://github.com/kdkrkwhr/notebook-pets/releases/download/desktop-v0.1.0a3/NoteBuddy-0.1.0a3-macos-x64.dmg) |

AI features use **Codex CLI or Claude Code installed and signed in on your computer**. Open **AI connection settings → choose a provider → Save settings → Check connection**. Internet access and the selected account's allowance are required; an Anna account is not. To stay within your Claude subscription, disable paid usage credits / extra usage in your Claude account. Saves, conversations and images remain on your computer when switching providers, separately from Anna and web saves.

This initial preview has no Windows code-signing certificate or Apple notarization, so OS warnings may appear. Windows requires WebView2 Runtime. Updates are installed manually.

[Installation and usage guide (Korean)](https://github.com/kdkrkwhr/notebook-pets/blob/archive/2026-12-15/release-desktop/desktop/README.md) · [Release and verification details](https://github.com/kdkrkwhr/notebook-pets/releases/tag/desktop-v0.1.0a3) · [SHA-256 checksums](https://github.com/kdkrkwhr/notebook-pets/releases/download/desktop-v0.1.0a3/SHA256SUMS.txt)

## Get started on Anna

**[Get Notebuddy on the Anna App Store](https://anna.partners/store/@kdkrkwhr/notebuddy)** · **1.4.17** has passed review and is now publicly available!

**The owner test app is 1.4.18.** Furniture-aware home life and a memory notebook now collect evidenced milestones and conversation messages you explicitly keep. Neither feature calls AI. Existing pets, artwork and conversations are preserved. The public store version is 1.4.17; this test update did not submit another review. Five languages and 320px layouts are supported; physical iOS/Android verification remains separate.

Anna is a platform for installing and using AI apps. Sign in with your Anna account, then open Notebuddy from its store page to get started. Chat, image generation and other AI features use your own Anna account's AI allowance.

Choose between **three evolution paths inspired by care and conversation**, decorate a home and garden, and explore five pixel dungeons. [App user guide](anna/README.en.md) · [Current deployment status](anna/HANDOFF.md)

[![Anna app tests](https://github.com/kdkrkwhr/notebook-pets/actions/workflows/anna.yml/badge.svg?branch=release-anna)](https://github.com/kdkrkwhr/notebook-pets/actions/workflows/anna.yml)

<p align="center">
  <img src="anna/store/02-companion-and-care.png" width="960" alt="Mori, a companion created from a sprout drawing, beside the conversation area and care buttons">
</p>

*Meet Mori: the actual companion Anna generated from the sprout drawing below.*

[Create a friend](#a-little-friend-from-your-own-drawing) · [Care and conversation](#share-a-meal-and-the-story-of-your-day) · [Growth album](#keep-their-growth-in-an-album) · [Walks and dungeons](#choose-what-happens-on-your-walk) · [Item book](#meet-twenty-four-little-treasures) · [User guide](anna/README.en.md)

## A little friend from your own drawing

Sketch with a mouse or touch, or upload a drawing or photo you already have. Give your companion a name and choose Meet. AI looks at the reference's shape, colors and features, then creates a new character portrait.

| The original drawing | Mori, created from that drawing |
| :---: | :---: |
| <img src="anna/store/demo/reference.png" width="280" alt="Original sprout doodle with two leaves and small arms and feet"> | <img src="anna/store/demo/portrait.png" width="280" alt="Anna-generated Mori with the round body and leaves from the reference"> |

- **Draw it yourself:** use colors, an eraser and undo to sketch your friend.
- **Bring a drawing or photo:** use a PNG, JPEG or WebP image as a reference.
- **Meet a surprise companion:** start with one of 9 species and 8 elements without preparing an image.

Uncertain interpretations ask for confirmation before generation. If generation fails, you can retry for the same companion. AI creates a new interpretation of the reference, so the result can vary.

<details>
<summary>See the drawing editor</summary>

<p align="center">
  <img src="anna/store/04-draw-your-companion.png" width="900" alt="The real drawing editor with the sprout sketch, color picker, eraser, undo and Use this image button">
</p>

</details>

## Share a meal and the story of your day

Feed your friend, offer a treat, play, train and help them rest. Watch their fullness and bond, collect a daily gift, and finish daily quests for rewards.

Tell them about your day in the conversation area. Replies draw on their saved personality, recent conversation and shared experiences. They also offer a short reaction after care.

**Personality grows with experience.** A name and appearance inspire their initial voice and habits. Care, training, walks and adventure choices gradually influence curiosity, warmth, energy and caution. You can inspect these changes in the personality panel and hear them reflected in conversations and walk stories. Chat text alone does not directly change trait scores.

## A home and garden to share

Version **1.4.3** adds a spacious pixel home. Watch your friend wander through the garden and enter their room, follow the camera, zoom in or pause. Buy furniture in the shop and ask your friend to choose its placement.

**Choose an AI pixel character or a free default image on your first home visit.** Generation uses one image request; the free default converts the current portrait locally. Home and dungeons reuse the saved appearance. Browse 12 indoor and 36 garden objects by area and style, then ask your companion to decorate. [Home guide](anna/README.en.md)

## Keep their growth in an album

**Leveling up does not automatically evolve your companion.** Meet the level and activity requirements, then choose **Evolve** below the XP bar whenever you are ready to advance one stage at a time.

**Choose how your companion grows.** AI draws on care, training, walks, recent conversations and memories of earlier evolutions to suggest three paths. Keep the current element or choose a different direction, such as swift wind accents or a bright, healthy fairy aura. Each path describes its appearance and elemental change before you choose.

<p align="center">
  <img src="anna/store/10-evolution-en.png" width="960" alt="The real English evolution dialog with fulfilled requirements and three choices: keep water, become wind, or become nature">
</p>

| Next stage | Lifetime requirements |
| --- | --- |
| Growing | Lv.10 · 10 care actions · 3 walks |
| Mature | Lv.30 · 30 care actions · 10 training · 15 walks |
| Final form | Lv.50 · 60 care actions · 25 training · 30 walks · 3 completed story arcs |

Care includes feeding, treats, play and sleep. Finish any pending walk or dungeon choice first. **Explore three paths** uses one AI request; selecting **Draw the new appearance** adds one image request for the chosen path only. The current portrait's observed features guide a new text-to-image portrait. Drawing is optional; an image failure preserves the evolution and previous portrait.

The album keeps each growth stage and its saved artwork.

<p align="center">
  <img src="anna/store/03-care-and-album.png" width="900" alt="Daily quests, the growth album and pixel preparation for the same companion">
</p>

The first home visit with a new portrait offers an **AI pixel character or a free default image**. Home and dungeons reuse the saved appearance without generating again on movement or reopening.

## Choose what happens on your walk

A walk might bring an XP discovery, another creature, or a story with two choices. Pick what your friend does and see the outcome.

There are currently **six three-chapter story arcs**. Earlier choices and care/adventure experiences influence later events, preparation requirements and endings. Close a pending story and return through **Continue walk** when you are ready.

Walk charges currently recover **one every five minutes, up to five**.

## Discover five pixel dungeons

Dungeons can appear by chance during a walk. A discovery stays open for **24 hours**, with a countdown on screen. Another dungeon will not appear until the current one is cleared or expires.

| Dungeon | What awaits |
| --- | --- |
| **Hellgate** | Embers, lava and a journey toward a sealed gate |
| **Ice Kingdom** | A frozen kingdom surrounded by snow and ice |
| **Dream Forest** | A woodland filled with strange light and dreams |
| **Sunken Palace** | Coral, deep blue halls and the Crown Keeper of the Deep |
| **Forgotten Clockwork City** | Aged brass machinery and the Great Clockwork Golem |

<p align="center">
  <img src="anna/store/05-pixel-dungeon.png" width="960" alt="Hellgate preview before entry, showing Mori's actual pixel appearance, rooms, corridors, minimap and closing timer">
</p>

*Hellgate before entry. The Mori from the home screen appears here as the same friend's pixel portrait.*

Your companion moves automatically as the camera follows. Explore **3–6 rooms**, choose your way through forks and traps, find recovery opportunities on longer expeditions, and challenge the final guardian. Before entering, you can check species adaptation bonuses and elemental matchups.

Each stage costs one walk charge. Your first clear of each region per day awards 10 coins. You choose when to enter the next stage; movement playback supports pause, 3x speed and skip.

| Sunken Palace discovery | Forgotten Clockwork City discovery |
| :---: | :---: |
| <img src="docs/screenshots/sunkenpalace-card-111.png" width="440" alt="Sunken Palace illustration and discovery countdown in the actual app"> | <img src="docs/screenshots/clockworkcity-card-111.png" width="440" alt="Forgotten Clockwork City illustration and discovery countdown in the actual app"> |

*Actual 1.1.1 UI with separate test discoveries. Exploration follows the existing room-and-corridor maps; the final room features each region's illustrated boss.*

## Meet twenty-four little treasures

**The item book grows to twenty-four designs in 1.1.2.** Choose **Browse items** on the home screen to see four items each from everyday adventures, Hellgate, Ice Kingdom, Dream Forest, Sunken Palace and Forgotten Clockwork City. It opens from the home screen once you have met your companion.

<p align="center">
  <img src="docs/screenshots/items-catalog-112-ko.png" width="900" alt="Korean item book showing all twenty-four head, neck, back and surrounding-effect designs across six collections">
</p>

Filter by region or type, search by name, and open a design to see its art, story, rarity, **way to collect it** and attachment requirements. Discover the Little Traveler's Hat, Frost Crown, Butterfly Cape, Firefly Companions and more.

| Item details | On a narrow screen |
| :---: | :---: |
| <img src="docs/screenshots/item-detail-112-ko.png" width="420" alt="Coral Pearl Tiara detail with artwork, description, planned reward and fit requirements in Korean"> | <img src="docs/screenshots/items-mobile-112-ko.png" width="280" alt="Korean item book in two columns on a 360-pixel screen"> |

In 1.2.0, each final guardian clear grants one unowned regional item: three standard rewards, then the rare reward. Open **My inventory** to see owned items. There are no duplicate or retroactive grants; after all four regional items, clears retain their coin rewards. Common collectible items remain deferred; home shopping and owned-item fitting previews are available. Collection and browsing make no AI requests.

Future equipment will take each companion's body shape into account. A friend without hands may collect gloves, but wearing gloves will not invent hands. Ornaments such as floating starlight are planned to work without limbs.

## Where can I use it?

| Edition | Availability |
| --- | --- |
| **Anna app** | The approved **1.4.17 public release** is available now. [Get it on the Anna App Store](https://anna.partners/store/@kdkrkwhr/notebuddy) · [App user guide](anna/README.en.md) |
| **Open-source engine, Discord and AI agents** | Run or connect the project yourself. The Anna interface, continuing stories and item book have their own feature scope. [Setup and integration guide](docs/DEVELOPMENT.en.md) |

The Anna app supports **English, Korean, Japanese, Simplified Chinese and Traditional Chinese**. Choose a language in the header for the interface and new replies. Companion progress and recent conversations are stored separately for each user.

Chat, optional care reactions and walk narration, initial personality, reference analysis, portrait generation, the optional home pixel character and requested decoration use **your Anna AI allowance**. Turn off care AI above chat to keep actions, stats and rewards without AI care replies or walk narration; direct chat still uses AI. Random portraits are bundled, while initial personality uses AI. Purchases, browsing, movement and free pixel conversion do not call AI.

## What comes next?

Regional collection, inventory and the home/garden coin shop are available. Equipment is planned; identity-preserving fitted portraits require image-edit API support and quality validation.

The **Sunken Palace and Forgotten Clockwork City are now playable**. Future regions include a sky castle, library and desert. Equipment and those future regions are not available yet. [Item plans](anna/docs/ITEMS.md)

---

[Anna user guide](anna/README.en.md) · [Engine and Discord development](docs/DEVELOPMENT.en.md) · [Anna development](anna/DEVELOPMENT.en.md) · [Latest deployment](anna/releases/RELEASE_112.md) · [Privacy](anna/PRIVACY.md)

The evolution screenshot was supplied by the developer from actual 1.4.11 testing. Other gallery images use isolated demo data. Mori's portrait is an actual Anna-generated result. [Screenshot sources](docs/screenshots/README.md)

<p align="center"><img src="docs/screenshots/inventory-120-ko.png" width="280" alt="1.2.0 Korean inventory with isolated test ownership"></p>
