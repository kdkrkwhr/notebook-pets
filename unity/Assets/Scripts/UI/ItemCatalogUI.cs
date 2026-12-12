using System;
using System.Collections.Generic;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] CatalogRegions = {
            "all", "common", "hellgate", "icekingdom", "dreamforest", "sunkenpalace", "clockworkcity",
            "forestruins", "abandonedlab", "dragonnest"
        };
        // The atlas packs the original assets/items-v1 PNGs by filename, eight per row.
        private static readonly string[] CatalogIcons = {
            "aurora-cape", "blazing-cape", "brass-cape", "bubble-orbit", "butterfly-cape", "clockwork-locket",
            "coral-tiara", "dewdrop-necklace", "drifting-embers", "ember-horns", "firefly-orbit", "frost-crown",
            "gear-goggles", "gear-orbit", "little-starlight", "moonflower-crown", "pearl-pendant", "red-scarf",
            "sealstone-pendant", "snowfall", "snowflake-scarf", "tide-cape", "traveler-cape", "traveler-hat"
        };
        private string catalogRegion = "all", catalogSelected, catalogPreviewError;
        private bool catalogOwned, catalogSmallDetail, catalogShowWorn;
        private Vector2 catalogListScroll, catalogDetailScroll;
        private float catalogYaw;
        private int catalogDragId;
        private GrowthTurntable catalogTurntable;
        private Texture2D catalogAtlas, expeditionAtlas;
        private WardrobeState catalogPreviewWardrobe;
        private string catalogPreviewItem;
        private string[] catalogPreviewIds;

        private void CloseCatalogPreview()
        {
            if (catalogDragId != 0 && Event.current != null && GUIUtility.hotControl == catalogDragId)
                GUIUtility.hotControl = 0;
            catalogDragId = 0;
            catalogTurntable?.Dispose();
            catalogTurntable = null;
            catalogPreviewWardrobe = null;
            catalogSelected = catalogPreviewItem = catalogPreviewError = null;
            catalogPreviewIds = null;
            catalogRegion = "all";
            catalogOwned = catalogSmallDetail = catalogShowWorn = false;
            catalogDetailScroll = catalogListScroll = Vector2.zero;
            catalogYaw = 0;
        }

        private static string CatalogRegionName(string key)
            => key == "all" ? GameLanguage.Text("전 지역", "All regions") : key == "common" ? GameLanguage.Text("공용", "Shared") : DungeonName(key);

        private static string CatalogSlotName(string key)
        {
            switch (key)
            {
                case "head": return GameLanguage.Text("머리", "Head");
                case "neck": return GameLanguage.Text("목", "Neck");
                case "back": return GameLanguage.Text("등", "Back");
                case "aura": return GameLanguage.Text("주변 효과", "Aura");
                case "hand": return GameLanguage.Text("손", "Hand");
                default: return key;
            }
        }

        private static string CatalogSource(CatalogItem item)
        {
            string region = CatalogRegionName(item.region);
            switch (item.source)
            {
                case "gift": return GameLanguage.Text($"가격은 {item.price} 코인이에요. 버디와 처음 만난 선물로 받았어요.",
                    $"Priced at {item.price} coins. You received it as a welcome gift.");
                case "coins": return GameLanguage.Text($"도감에서 {item.price} 코인으로 살 수 있어요.", $"Buy this item from the catalog for {item.price} coins.");
                case "regional":
                    if (item.owned) return GameLanguage.Text($"{region} 수호자 보상 · 루나 상점 {item.price}코인",
                        $"{region} guardian · {item.price} coins at Luna’s shop");
                    return GameLanguage.Text($"{item.price} 코인으로 구매하거나 {region} 수호자를 물리쳐 받을 수 있어요.",
                        $"Buy for {item.price} coins or earn it by defeating the guardian in {region}.");
                case "milestone":
                    return GameLanguage.Text($"{item.price} 코인으로 구매할 수 있어요. {region}의 일반 보상 세 가지를 모은 뒤 수호자를 물리쳐도 받아요.",
                        $"Buy for {item.price} coins, or collect all three standard rewards in {region} and defeat its guardian.");
                default: return item.source;
            }
        }

        private void DrawItemCatalog()
        {
            Rect body = GrowthPage(GameLanguage.Text("아이템 도감", "Item Catalog"), "catalog.back");
            if (adventurePanel != "catalog") return;
            var wardrobe = record?.adventure?.wardrobe;
            var items = wardrobe?.items;
            if (items == null || items.Length == 0)
            {
                ink.Text(body, AdventureBusy ? GameLanguage.Text("도감을 펼치는 중…", "Opening the catalog…") : GameLanguage.Text("아이템 정보를 불러오지 못했어요.", "Couldn't load the item catalog."),
                    16, Dim, anchor:TextAnchor.UpperCenter);
                return;
            }
            int ownedCount = 0;
            foreach (var item in items) if (item != null && item.owned) ++ownedCount;
            float x = body.x, y = body.y, w = body.width;
            ink.Text(new Rect(x, y, w - 180, 34), GameLanguage.Text($"보유 {ownedCount} / {items.Length}종", $"Owned {ownedCount} / {items.Length}"), 19, Forest, true);
            ink.Text(new Rect(body.xMax - 170, y, 170, 34), GameLanguage.Text($"{record.adventure.coins} 코인", $"{record.adventure.coins} coins"), 17, JournalReward, true,
                anchor:TextAnchor.MiddleRight);
            y += 43;
            bool compact = w < 720;
            int columns = compact ? 3 : 5;
            float tab = (w - 5 * (columns - 1)) / columns;
            for (int i = 0; i < CatalogRegions.Length; ++i)
            {
                string key = CatalogRegions[i];
                if (Action("catalog.region." + key, new Rect(x + (tab + 5) * (i % columns), y + 38 * (i / columns), tab, 33),
                    key == "clockworkcity" ? GameLanguage.Text("잊혀진 태엽도시", "Clockwork City") :
                    key == "dragonnest" && compact ? GameLanguage.Text("용의 둥지", "Dragon’s Nest") : CatalogRegionName(key),
                    !AdventureBusy, selected:key == catalogRegion))
                {
                    catalogRegion = key;
                    catalogListScroll = Vector2.zero;
                    catalogSmallDetail = false;
                }
            }
            y += 38 * Mathf.CeilToInt(CatalogRegions.Length / (float)columns) + 8;
            if (Action("catalog.filter.all", new Rect(x, y, 97, 31), GameLanguage.Text("전체 아이템", "All items"), !AdventureBusy, selected:!catalogOwned))
            {
                catalogOwned = catalogSmallDetail = false;
                catalogListScroll = Vector2.zero;
            }
            if (Action("catalog.filter.owned", new Rect(x + 102, y, 97, 31), GameLanguage.Text("보유 아이템", "Owned"), !AdventureBusy, selected:catalogOwned))
            {
                catalogOwned = true;
                catalogSmallDetail = false;
                catalogListScroll = Vector2.zero;
            }
            if (compact && catalogSmallDetail && Action("catalog.list", new Rect(body.xMax - 107, y, 107, 31), GameLanguage.Text("목록 보기", "View list")))
                catalogSmallDetail = false;
            y += 43;
            var area = new Rect(x, y, w, Mathf.Max(60, body.yMax - y));
            var filtered = Array.FindAll(items, i => i != null && (!catalogOwned || i.owned)
                && (catalogRegion == "all" || i.region == catalogRegion));
            var selected = Array.Find(filtered, i => i.id == catalogSelected);
            if (selected == null && filtered.Length > 0) { selected = filtered[0]; SelectCatalogItem(selected.id); }
            if (filtered.Length == 0)
            {
                catalogSelected = null;
                ink.Text(area, GameLanguage.Text("이 지역에서 보유한 아이템이 아직 없어요.", "You don't own any items from this region yet."), 16, Dim, anchor:TextAnchor.UpperCenter);
                return;
            }
            float listWidth = compact ? w : (w - 14) * .52f;
            if (!compact || !catalogSmallDetail)
                DrawCatalogList(new Rect(area.x, area.y, listWidth, area.height), filtered);
            if (!compact || catalogSmallDetail)
            {
                selected = Array.Find(filtered, i => i.id == catalogSelected) ?? selected;
                var detail = compact ? area : Rect.MinMaxRect(area.x + listWidth + 14, area.y, area.xMax, area.yMax);
                DrawCatalogDetail(detail, wardrobe, selected);
            }
        }

        private void SelectCatalogItem(string id)
        {
            catalogShowWorn = false;
            if (catalogSelected == id) return;
            catalogSelected = id;
            catalogYaw = EquipmentModels.Slot(id) == "back" ? 180f : 0f;
            catalogPreviewError = null;
            catalogDetailScroll = Vector2.zero;
            adventureNotice = "";
        }

        private void DrawCatalogList(Rect area, CatalogItem[] items)
        {
            float w = area.width - 18;
            int columns = w >= 416 ? 2 : 1;
            float cardWidth = (w - 7 * (columns - 1)) / columns;
            var previousOffset = registrationOffset;
            int rows = (items.Length + columns - 1) / columns;
            catalogListScroll = GUI.BeginScrollView(area, catalogListScroll,
                new Rect(0, 0, w, Mathf.Max(area.height, rows * 78)), false, false);
            registrationOffset = previousOffset + area.position - catalogListScroll;
            for (int i = 0; i < items.Length; ++i)
            {
                var item = items[i];
                var card = new Rect(i % columns * (cardWidth + 7), i / columns * 78, cardWidth, 71);
                string id = "catalog.item." + item.id;
                using var motion = motions.Button(id, card, !AdventureBusy);
                bool active = item.id == catalogSelected;
                Frame(card, active ? Green : Line, active ? Mint : Paper, 7, active ? 2 : 1);
                var icon = new Rect(card.x + 6, card.y + 7, 54, 55);
                DrawCatalogIcon(icon, item.id);
                float left = icon.xMax + 5, width = card.xMax - left - 4;
                ink.Text(new Rect(left, card.y + 4, width, 38), item.name, 15, Ink, true, wrap:true);
                string status = item.equipped ? GameLanguage.Text("착용 중", "Equipped") : item.owned ? GameLanguage.Text("보유", "Owned")
                    : GameLanguage.Text($"{item.price} 코인", $"{item.price} coins");
                ink.Text(new Rect(left, card.y + 42, width, 23), CatalogSlotName(item.slot) + " · " + status,
                    12, item.owned ? JournalReward : JournalNote);
                Register(id, card);
                GUI.SetNextControlName(id);
                if (!AdventureBusy && BookButton(card))
                {
                    SelectCatalogItem(item.id);
                    catalogSmallDetail = true;
                }
            }
            GUI.EndScrollView();
            registrationOffset = previousOffset;
        }

        private void DrawCatalogIcon(Rect area, string itemId)
        {
            if (Event.current.type != EventType.Repaint) return;
            int index = Array.IndexOf(CatalogIcons, itemId);
            if (index >= 0)
            {
                if (!catalogAtlas) catalogAtlas = Resources.Load<Texture2D>("ItemCatalog");
                var uv = new Rect((index % 8) / 8f, 1f - (index / 8 + 1) / 4f, 1f / 8, 1f / 4);
                if (catalogAtlas) GUI.DrawTextureWithTexCoords(area, catalogAtlas, uv, true);
                return;
            }
            index = Array.IndexOf(EquipmentModels.ExpeditionItems, itemId);
            if (index < 0) return;
            if (!expeditionAtlas) expeditionAtlas = Resources.Load<Texture2D>("ExpeditionItems");
            var tile = new Rect(index % 4 / 4f, (2 - index / 4) / 3f, .25f, 1f / 3f);
            if (expeditionAtlas) GUI.DrawTextureWithTexCoords(area, expeditionAtlas, tile, true);
        }

        private void DrawCatalogDetail(Rect area, WardrobeState wardrobe, CatalogItem item)
        {
            float inner = area.width - 18, w = inner - 26, x = 13;
            string rarity = item.rarity == "rare" ? GameLanguage.Text("희귀", "Rare") : item.rarity == "standard" ? GameLanguage.Text("일반", "Standard") : item.rarity;
            string meta = CatalogRegionName(item.region) + " · " + CatalogSlotName(item.slot) + " · " + rarity;
            float descHeight = GrowthTextHeight(item.description, w, 14);
            string source = CatalogSource(item);
            string note = item.compatible ? "" : item.fitReason;
            float infoHeight = GrowthTextHeight(source, w, 14) + GrowthTextHeight(note, w, 14);
            string message = AdventureBusy ? GameLanguage.Text("공책에 기록하는 중…", "Saving to your notebook…") : adventureNotice;
            float noticeHeight = GrowthTextHeight(message, w, 14);
            float titleWidth = w - 117;
            float titleHeight = Mathf.Max(31, GrowthTextHeight(item.name, titleWidth, 21, true));
            // Keep the explicit purchase/equip action in reach even with two rows of tabs and long translations.
            var previousOffset = registrationOffset;
            var contents = area;
            contents.height = Mathf.Max(48, area.height - 46 - noticeHeight);
            float textHeight = 82 + titleHeight + descHeight + infoHeight;
            float previewHeight = Mathf.Clamp(Mathf.Min(area.height * .41f, contents.height - textHeight), 138, 264);
            float height = textHeight + previewHeight;
            catalogDetailScroll = GUI.BeginScrollView(contents, catalogDetailScroll,
                new Rect(0, 0, inner, Mathf.Max(height, contents.height)), false, false);
            registrationOffset = previousOffset + area.position - catalogDetailScroll;
            Frame(new Rect(0, 0, inner, height), Line, Paper, 9);
            ink.Text(new Rect(x, 7, titleWidth, titleHeight), item.name, 21, Forest, true, true, wrap:true);
            if (Action("catalog.compare", new Rect(x + w - 110, 10, 110, 29),
                catalogShowWorn ? GameLanguage.Text("미리 입혀 보기", "Try on") : GameLanguage.Text("현재 착용 보기", "View outfit"), !AdventureBusy))
            {
                catalogShowWorn = !catalogShowWorn;
                catalogPreviewError = null;
            }
            ink.Text(new Rect(x, titleHeight + 9, w, 22), meta, 13, JournalNote);
            var pose = new Rect(x, titleHeight + 37, w, previewHeight);
            DrawCatalogModel(pose, wardrobe, item);
            float y = pose.yMax + 4;
            ink.Text(new Rect(x, y, w, 20), (catalogShowWorn ? GameLanguage.Text("현재 착용", "Current outfit") : GameLanguage.Text("미리보기", "Preview")) + GameLanguage.Text(" · 좌우로 드래그해 돌려보기", " · Drag to rotate"),
                12, JournalReward, anchor:TextAnchor.MiddleCenter);
            y += 27;
            ink.Text(new Rect(x, y, w, descHeight), item.description, 14, Ink, wrap:true);
            y += descHeight + 3;
            float h = GrowthTextHeight(source, w, 14);
            ink.Text(new Rect(x, y, w, h), source, 14, JournalNote, wrap:true);
            y += h;
            if (!string.IsNullOrEmpty(note))
            {
                h = GrowthTextHeight(note, w, 14);
                ink.Text(new Rect(x, y, w, h), note, 14, JournalNote, wrap:true);
                y += h;
            }
            GUI.EndScrollView();
            registrationOffset = previousOffset;
            x += area.x;
            y = contents.yMax + 5;
            if (item.equipped)
            {
                if (Action("catalog.unequip", new Rect(x, y, w, 34), GameLanguage.Text("착용 해제", "Unequip"), !AdventureBusy))
                {
                    catalogShowWorn = true;
                    RunAdventure("unequip", itemId:item.id);
                }
            }
            else if (item.owned)
            {
                if (Action("catalog.equip", new Rect(x, y, w, 34), GameLanguage.Text("버디에게 착용", "Equip"), !AdventureBusy && item.compatible, primary:true))
                    RunAdventure("equip", itemId:item.id);
            }
            else
            {
                bool affordable = record.adventure.coins >= item.price;
                int shortfall = item.price - record.adventure.coins;
                string label = affordable ? GameLanguage.Text($"{item.price} 코인으로 구매", $"Buy for {item.price} coins")
                    : GameLanguage.Text($"구매 · {shortfall} 코인 부족", $"Buy · Need {shortfall} more coins");
                if (Action("catalog.buy", new Rect(x, y, w, 34), label, !AdventureBusy && affordable, primary:true))
                    RunAdventure("buy", itemId:item.id);
            }
            if (noticeHeight > 0)
                ink.Text(new Rect(x, y + 39, w, noticeHeight), message, 14, JournalReward, wrap:true);
        }

        private string[] CatalogPreviewEquipment(WardrobeState wardrobe, CatalogItem selected)
        {
            if (catalogPreviewWardrobe == wardrobe && catalogPreviewItem == selected.id) return catalogPreviewIds;
            var ids = new List<string>();
            foreach (string id in wardrobe.equippedIds ?? Array.Empty<string>())
            {
                var worn = Array.Find(wardrobe.items, i => i != null && i.id == id);
                if (worn != null && (!selected.compatible || worn.slot != selected.slot)) ids.Add(id);
            }
            if (selected.compatible) ids.Add(selected.id);
            catalogPreviewWardrobe = wardrobe;
            catalogPreviewItem = selected.id;
            return catalogPreviewIds = ids.ToArray();
        }

        private void DrawCatalogModel(Rect area, WardrobeState wardrobe, CatalogItem item)
        {
            Frame(area, Line, Mint, 7);
            var pose = Inset(area, 3);
            DrawGraphPaper(pose, NotebookTheme.Current.Grid, 22);
            Register("catalog.preview", pose);
            var e = Event.current;
            int id = GUIUtility.GetControlID("catalog.preview".GetHashCode(), FocusType.Passive, pose);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (GUI.enabled && catalogPreviewError == null && e.button == 0 && pose.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = catalogDragId = id;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        catalogYaw = Mathf.Repeat(catalogYaw + e.delta.x * 360f / Mathf.Max(1, pose.width), 360f);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = catalogDragId = 0;
                        e.Use();
                    }
                    break;
            }
            if (e.type == EventType.Repaint && catalogPreviewError == null)
            {
                try
                {
                    if (catalogTurntable == null) catalogTurntable = new GrowthTurntable();
                    var view = catalogTurntable.Render(record.recipeJson, record.species, record.adventure.stage,
                        record.element, catalogYaw, catalogShowWorn ? wardrobe.equippedIds : CatalogPreviewEquipment(wardrobe, item));
                    if (view) GUI.DrawTexture(pose, view, ScaleMode.ScaleToFit, true);
                    else catalogPreviewError = GameLanguage.Text("버디의 미리보기를 열 수 없어요.", "Couldn't load your buddy's preview.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("아이템 도감 미리보기: " + ex.Message);
                    catalogPreviewError = GameLanguage.Text("버디의 미리보기를 열 수 없어요.", "Couldn't load your buddy's preview.");
                }
            }
            if (catalogPreviewError != null)
            {
                ink.Text(new Rect(pose.x, pose.center.y - 34, pose.width, 28), catalogPreviewError,
                    14, Ink, anchor:TextAnchor.MiddleCenter);
                if (Action("catalog.preview.retry", new Rect(pose.center.x - 56, pose.center.y, 112, 31), GameLanguage.Text("다시 열기", "Try again")))
                {
                    catalogTurntable?.Dispose();
                    catalogTurntable = null;
                    catalogPreviewError = null;
                }
            }
        }
    }
}
