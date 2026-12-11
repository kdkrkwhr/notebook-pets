using System;
using System.Collections.Generic;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] CatalogRegions = {
            "all", "common", "hellgate", "icekingdom", "dreamforest", "sunkenpalace", "clockworkcity"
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
        private Texture2D catalogAtlas;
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
            => key == "all" ? "전 지역" : key == "common" ? "공용" : DungeonName(key);

        private static string CatalogSlotName(string key)
        {
            switch (key)
            {
                case "head": return "머리";
                case "neck": return "목";
                case "back": return "등";
                case "aura": return "주변 효과";
                case "hand": return "손";
                default: return key;
            }
        }

        private static string CatalogSource(CatalogItem item)
        {
            switch (item.source)
            {
                case "gift": return "버디와 처음 만났을 때 받는 선물이에요.";
                case "coins": return $"도감에서 {item.price} 코인으로 살 수 있어요.";
                case "regional": return CatalogRegionName(item.region) + " 수호자를 물리치면 받을 수 있어요.";
                case "milestone": return CatalogRegionName(item.region) + "의 일반 보상 세 가지를 모은 뒤 수호자를 물리치면 받아요.";
                default: return item.source;
            }
        }

        private void DrawItemCatalog()
        {
            Rect body = GrowthPage("아이템 도감", "catalog.back");
            if (adventurePanel != "catalog") return;
            var wardrobe = record?.adventure?.wardrobe;
            var items = wardrobe?.items;
            if (items == null || items.Length == 0)
            {
                ink.Text(body, AdventureBusy ? "도감을 펼치는 중…" : "아이템 정보를 불러오지 못했어요.",
                    16, Dim, anchor:TextAnchor.UpperCenter);
                return;
            }
            if (!catalogAtlas) catalogAtlas = Resources.Load<Texture2D>("ItemCatalog");
            int ownedCount = 0;
            foreach (var item in items) if (item != null && item.owned) ++ownedCount;
            float x = body.x, y = body.y, w = body.width;
            ink.Text(new Rect(x, y, w - 180, 34), $"보유 {ownedCount} / {items.Length}종", 19, Forest, true);
            ink.Text(new Rect(body.xMax - 170, y, 170, 34), $"{record.adventure.coins} 코인", 17, Green, true,
                anchor:TextAnchor.MiddleRight);
            y += 43;
            bool compact = w < 720;
            int columns = compact ? 4 : CatalogRegions.Length;
            float tab = (w - 5 * (columns - 1)) / columns;
            for (int i = 0; i < CatalogRegions.Length; ++i)
            {
                string key = CatalogRegions[i];
                if (Action("catalog.region." + key, new Rect(x + (tab + 5) * (i % columns), y + 38 * (i / columns), tab, 33),
                    CatalogRegionName(key), !AdventureBusy, selected:key == catalogRegion))
                {
                    catalogRegion = key;
                    catalogListScroll = Vector2.zero;
                    catalogSmallDetail = false;
                }
            }
            y += 38 * Mathf.CeilToInt(CatalogRegions.Length / (float)columns) + 8;
            if (Action("catalog.filter.all", new Rect(x, y, 97, 31), "전체 아이템", !AdventureBusy, selected:!catalogOwned))
            {
                catalogOwned = catalogSmallDetail = false;
                catalogListScroll = Vector2.zero;
            }
            if (Action("catalog.filter.owned", new Rect(x + 102, y, 97, 31), "보유 아이템", !AdventureBusy, selected:catalogOwned))
            {
                catalogOwned = true;
                catalogSmallDetail = false;
                catalogListScroll = Vector2.zero;
            }
            if (compact && catalogSmallDetail && Action("catalog.list", new Rect(body.xMax - 107, y, 107, 31), "목록 보기"))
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
                ink.Text(area, "이 지역에서 보유한 아이템이 아직 없어요.", 16, Dim, anchor:TextAnchor.UpperCenter);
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
                bool active = item.id == catalogSelected;
                Frame(card, active ? Green : Line, active ? Mint : Paper, 7, active ? 2 : 1);
                var icon = new Rect(card.x + 6, card.y + 7, 54, 55);
                DrawCatalogIcon(icon, item.id);
                float left = icon.xMax + 5, width = card.xMax - left - 4;
                ink.Text(new Rect(left, card.y + 4, width, 38), item.name, 15, Ink, true, wrap:true);
                string status = item.equipped ? "착용 중" : item.owned ? "보유" : "미보유";
                ink.Text(new Rect(left, card.y + 42, width, 23), CatalogSlotName(item.slot) + " · " + status,
                    12, item.owned ? Green : Dim);
                string id = "catalog.item." + item.id;
                Register(id, card);
                GUI.SetNextControlName(id);
                if (GUI.Button(card, GUIContent.none, GUIStyle.none) && !AdventureBusy)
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
            int index = Array.IndexOf(CatalogIcons, itemId);
            if (catalogAtlas && index >= 0 && Event.current.type == EventType.Repaint)
            {
                var uv = new Rect((index % 8) / 8f, 1f - (index / 8 + 1) / 4f, 1f / 8, 1f / 4);
                GUI.DrawTextureWithTexCoords(area, catalogAtlas, uv, true);
            }
        }

        private void DrawCatalogDetail(Rect area, WardrobeState wardrobe, CatalogItem item)
        {
            float inner = area.width - 18, w = inner - 26, x = 13;
            float previewHeight = Mathf.Clamp(area.height * .41f, 145, 264);
            string rarity = item.rarity == "rare" ? "희귀" : item.rarity == "standard" ? "일반" : item.rarity;
            string meta = CatalogRegionName(item.region) + " · " + CatalogSlotName(item.slot) + " · " + rarity;
            float descHeight = GrowthTextHeight(item.description, w, 14);
            string source = CatalogSource(item);
            string note = item.compatible ? "" : item.fitReason;
            float infoHeight = GrowthTextHeight(source, w, 14) + GrowthTextHeight(note, w, 14);
            string message = AdventureBusy ? "공책에 기록하는 중…" : adventureNotice;
            float noticeHeight = GrowthTextHeight(message, w, 14);
            float height = 160 + previewHeight + descHeight + infoHeight + noticeHeight;
            var previousOffset = registrationOffset;
            catalogDetailScroll = GUI.BeginScrollView(area, catalogDetailScroll,
                new Rect(0, 0, inner, Mathf.Max(height, area.height)), false, false);
            registrationOffset = previousOffset + area.position - catalogDetailScroll;
            Frame(new Rect(0, 0, inner, height), Line, Paper, 9);
            ink.Text(new Rect(x, 7, w - 117, 31), item.name, 21, Forest, true, true);
            if (Action("catalog.compare", new Rect(x + w - 110, 10, 110, 29),
                catalogShowWorn ? "미리 입혀 보기" : "현재 착용 보기", !AdventureBusy))
            {
                catalogShowWorn = !catalogShowWorn;
                catalogPreviewError = null;
            }
            ink.Text(new Rect(x, 40, w, 22), meta, 13, Dim);
            var pose = new Rect(x, 68, w, previewHeight);
            DrawCatalogModel(pose, wardrobe, item);
            float y = pose.yMax + 4;
            ink.Text(new Rect(x, y, w, 20), (catalogShowWorn ? "현재 착용" : "미리보기") + " · 좌우로 드래그해 돌려보기",
                12, Green, anchor:TextAnchor.MiddleCenter);
            y += 27;
            ink.Text(new Rect(x, y, w, descHeight), item.description, 14, Ink, wrap:true);
            y += descHeight + 3;
            float h = GrowthTextHeight(source, w, 14);
            ink.Text(new Rect(x, y, w, h), source, 14, Dim, wrap:true);
            y += h;
            if (!string.IsNullOrEmpty(note))
            {
                h = GrowthTextHeight(note, w, 14);
                ink.Text(new Rect(x, y, w, h), note, 14, Dim, wrap:true);
                y += h;
            }
            y += 7;
            if (item.equipped)
            {
                if (Action("catalog.unequip", new Rect(x, y, w, 34), "착용 해제", !AdventureBusy))
                {
                    catalogShowWorn = true;
                    RunAdventure("unequip", itemId:item.id);
                }
            }
            else if (item.owned)
            {
                if (Action("catalog.equip", new Rect(x, y, w, 34), "버디에게 착용", !AdventureBusy && item.compatible, primary:true))
                    RunAdventure("equip", itemId:item.id);
            }
            else if (item.price > 0)
            {
                bool affordable = record.adventure.coins >= item.price;
                string label = affordable ? $"{item.price} 코인으로 구매" : $"구매에 {item.price} 코인이 필요해요";
                if (Action("catalog.buy", new Rect(x, y, w, 34), label, !AdventureBusy && affordable, primary:true))
                    RunAdventure("buy", itemId:item.id);
            }
            else ink.Text(new Rect(x, y, w, 34), "획득하면 착용할 수 있어요.", 14, Dim);
            if (noticeHeight > 0)
                ink.Text(new Rect(x, y + 39, w, noticeHeight), message, 14, Green, wrap:true);
            GUI.EndScrollView();
            registrationOffset = previousOffset;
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
            DrawGraphPaper(pose, Hex("D1DECC"), 22);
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
                    else catalogPreviewError = "버디의 미리보기를 열 수 없어요.";
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("아이템 도감 미리보기: " + ex.Message);
                    catalogPreviewError = "버디의 미리보기를 열 수 없어요.";
                }
            }
            if (catalogPreviewError != null)
            {
                ink.Text(new Rect(pose.x, pose.center.y - 34, pose.width, 28), catalogPreviewError,
                    14, Ink, anchor:TextAnchor.MiddleCenter);
                if (Action("catalog.preview.retry", new Rect(pose.center.x - 56, pose.center.y, 112, 31), "다시 열기"))
                {
                    catalogTurntable?.Dispose();
                    catalogTurntable = null;
                    catalogPreviewError = null;
                }
            }
        }
    }
}
