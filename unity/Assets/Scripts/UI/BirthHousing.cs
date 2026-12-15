using System;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    [Serializable] public sealed class HousingItem
    {
        public string id, label, zone, kind, color;
        public int width, depth, price, count, variant, friendshipNeeded;
        public bool locked;
    }

    [Serializable] public sealed class HousingPlacement
    {
        public string key, itemId, zone;
        public int x, z, rotation;
    }

    [Serializable] public sealed class HousingState
    {
        public int revision, coins;
        public HousingItem[] items;
        public ResidentProgress[] residents;
        public HousingPlacement[] placements;
    }

    public sealed partial class BirthScreen
    {
        private Rect housingButton, housingPanel;
        private string housingMessage = "", selectedFurniture;
        private Vector2 housingScroll;
        private bool housingBusy, shop, villageShop;

        private bool HousingUiAt(Vector2 pixel)
        {
            var p = new Vector2(pixel.x, Screen.height - pixel.y) / Mathf.Max(scale, .01f);
            return housingBusy || housingPanel.Contains(p) || housingButton.Contains(p);
        }

        private void OpenHousing(bool fromCarpenter=false)
        {
            if (!world || world.Visiting || !InteractionFree || world.InteractionBusy || record?.housing == null) return;
            selectedFurniture = null;
            villageShop=fromCarpenter;
            shop=fromCarpenter;
            boughtFurniture = false;
            housingScroll = Vector2.zero;
            housingMessage = GameLanguage.Text("가구를 고른 뒤 원하는 칸에 놓으세요.", "Select a piece of furniture, then choose a square.");
            if(fromCarpenter)
            {
                housingMessage=GameLanguage.Text("가구를 사면 집의 보관함에 들어가요.","Purchases go into your home storage.");
                world.SetActivityPaused(true);
            }
            else world.BeginHousingEdit(p => {
                selectedFurniture = p.itemId;
                _ = ChangeHousing("place", p.itemId, p);
            });
            _ = ChangeHousing("status", null);
        }

        private async Task ChangeHousing(string action, string id, HousingPlacement p = null)
        {
            if (housingBusy || !world || (!world.HousingEditing && !villageShop)) return;
            housingBusy = true;
            var owner = record;
            try
            {
                var reply = await GameBridge.CallAsync(new GameRequest {
                    op = "housing", action = action, draftId = owner.draftId, notebookId = notebookId,
                    zone = villageShop && id != null ? Array.Find(owner.housing.items,i=>i.id==id).zone : world.Zone, revision = owner.housing.revision, itemId = id,
                    cellX = p?.x ?? 0, cellZ = p?.z ?? 0, rotation = p?.rotation ?? 0
                });
                if (!this || record != owner || !world) return;
                if (!reply.ok || reply.housing == null) throw new InvalidOperationException(reply.error);
                owner.housing = reply.housing;
                if (owner.adventure != null) owner.adventure.residents = reply.housing.residents;
                SyncWallet(reply.housing.coins);
                world.SetHousing(reply.housing);
                if (!string.IsNullOrEmpty(reply.line)) housingMessage = reply.line;
                if (reply.accepted && action == "place")
                {
                    world.LandFurniture(p);
                    AtelierAudio.Current?.PlaceFurniture();
                }
                if (reply.accepted && action == "buy" && villageShop) boughtFurniture = true;
                if (reply.accepted && action == "buy" && !villageShop)
                {
                    shop = false;
                    selectedFurniture = id;
                    housingScroll = Vector2.zero;
                    world.SelectHousingItem(id);
                }
            }
            catch (Exception e)
            {
                if (this && record == owner && world)
                {
                    housingMessage = e.Message;
                    world.SetHousing(owner.housing);
                }
            }
            finally { housingBusy = false; }
        }

        private void CloseFurnitureShop()
        {
            villageShop = false;
            housingPanel = Rect.zero;
            world.SetActivityPaused(false);
            if (boughtFurniture) world.VillageFarewell(VillageRole.Carpenter, true);
            boughtFurniture = false;
        }

        private void PlaceFromVillage(HousingItem item)
        {
            bool purchased = boughtFurniture;
            var owner = record;
            CloseFurnitureShop();
            world.VillageFarewell(VillageRole.Carpenter, purchased, () => {
                if (!this || owner != record || !HomeKeysAvailable || !world || !world.GoHomeForPlacement(item.zone)) return;
                OpenHousing();
                selectedFurniture = item.id;
                world.SelectHousingItem(item.id);
            });
        }

        private void DrawHousingButton()
        {
            housingButton = new Rect(homeInfo.x, Mathf.Max(homeInfo.yMax, homeSaveError.yMax) + 5, 109, 29);
            if (world.InVillage || world.Visiting || world.OnTrail) { housingButton = default; return; }
            if (HudButton("housing.open",housingButton,HudIcon.Brush,GameLanguage.Text("방 꾸미기","Decorate"),GameLanguage.Text("방 꾸미기","Decorate"),InteractionFree && !world.InteractionBusy))
                OpenHousing();
        }

        private void DrawHousingEditor()
        {
            housingButton = new Rect(14, 14, 131, 36);
            if (Action("housing.close", housingButton, villageShop?GameLanguage.Text("상점 닫기","Leave shop"):GameLanguage.Text("꾸미기 마치기", "Finish"), !housingBusy, primary:true))
            {
                if (villageShop) CloseFurnitureShop();
                else world.EndHousingEdit();
                housingPanel = Rect.zero;
                return;
            }
            var state = record.housing;
            float width = narrow ? 184 : 235;
            housingPanel = new Rect(vw - width - 14, 14, width, Mathf.Min(vh - 28, 440));
            using var motion = motions.Panel("housing.panel", housingPanel);
            Frame(housingPanel, DarkLine, Paper, 10);
            float x = housingPanel.x + 12, y = housingPanel.y + 8, inner = width - 24;
            ink.Text(new Rect(x, y, inner, 28), villageShop ? GameLanguage.Text("토리의 가구점","Tori’s Furniture") : world.Zone == "room" ? GameLanguage.Text("오두막 가구", "Cabin Furniture") : GameLanguage.Text("마당 가구", "Yard Furniture"), 19, Forest, true);
            ink.Text(new Rect(x, y + 32, inner, 20), state.coins + GameLanguage.Text(" 코인", " coins"), 13, Dim);
            float half = (inner - 5) / 2;
            if (Action("housing.owned", new Rect(x,y+57,half,30), GameLanguage.Text("보관함", "Storage"), !housingBusy, !shop) && shop)
            { shop = false; housingScroll = Vector2.zero; }
            if (Action("housing.shop", new Rect(x+half+5,y+57,half,30), GameLanguage.Text("상점", "Shop"), !housingBusy, shop) && !shop)
            { shop = true; housingScroll = Vector2.zero; }
            var items = Array.FindAll(state.items, i => (villageShop || i.zone == world.Zone) && (shop ? villageShop || i.count == 0 : i.count > 0));
            Rect list = new Rect(x, y + 94, inner, housingPanel.height - 225);
            housingScroll = GUI.BeginScrollView(list, housingScroll, new Rect(0,0,inner-17,Mathf.Max(list.height,items.Length*33)), false, false);
            registrationOffset = list.position - housingScroll;
            for (int i = 0; i < items.Length; i++)
            {
                HousingItem item = items[i];
                if (i*33+30 < housingScroll.y || i*33 > housingScroll.y+list.height) continue;
                if (Action("housing.item."+item.id, new Rect(0,i*33,inner-17,30),
                    shop ? item.label + "  ·  " + (item.locked ? GameLanguage.Text("잠김", "Locked") : item.count>0 ? GameLanguage.Text("보유","Owned") : item.price.ToString()) : item.label, !housingBusy, selectedFurniture == item.id))
                {
                    selectedFurniture = item.id;
                    if (!shop && !villageShop) world.SelectHousingItem(item.id);
                }
            }
            if (items.Length == 0) ink.Text(new Rect(0,0,inner-18,60), shop ? GameLanguage.Text("모두 보유하고 있어요.", "You own everything here.") : GameLanguage.Text("상점에서 가구를 골라 보세요.", "Visit the shop to choose some furniture."), 13, Dim, wrap:true);
            GUI.EndScrollView();
            registrationOffset = Vector2.zero;
            float bottom = list.yMax + 8;
            var selected = Array.Find(items, i => i.id == selectedFurniture);
            if (villageShop && selected != null && selected.count > 0)
            {
                if (Action("housing.placeHome", new Rect(x,bottom,inner,32), GameLanguage.Text("집에서 배치하기", "Place at home"), !housingBusy, primary:true))
                    PlaceFromVillage(selected);
            }
            else if (shop)
            {
                if (Action("housing.buy", new Rect(x,bottom,inner,32), GameLanguage.Text("구매하기", "Buy"),
                    !housingBusy && selected != null && selected.count==0 && !selected.locked && state.coins >= selected.price, primary:true))
                    _ = ChangeHousing("buy", selected.id);
            }
            else if (!villageShop)
            {
                if (Action("housing.rotate", new Rect(x,bottom,half,32), GameLanguage.Text("회전 (R)", "Rotate (R)"), !housingBusy))
                    world.RotateHousing();
                if (Action("housing.store", new Rect(x+half+5,bottom,half,32), GameLanguage.Text("보관하기", "Store"),
                    !housingBusy && selected != null && Array.Exists(state.placements, v => v.itemId == selected.id)))
                    _ = ChangeHousing("store", selected.id);
            }
            ink.Text(new Rect(x,bottom + 37,inner,37), selected != null && selected.locked ? GameLanguage.Text($"주민 호감도 {selected.friendshipNeeded}점 더 필요해요.", $"Earn {selected.friendshipNeeded} more friendship points.") : villageShop ? GameLanguage.Text("실내 16종 · 마당 36종","16 cabin pieces · 36 yard pieces") : GameLanguage.Text("드래그로 이동 · R로 90° 회전\n빨간 칸에는 놓을 수 없어요.", "Drag to move · R to turn 90°\nRed squares are blocked."), 12, Dim, wrap:true);
            ink.Text(new Rect(x,bottom + 76,inner,39), housingBusy ? GameLanguage.Text("공책을 확인하는 중…", "Checking notebook…") : housingMessage, 12, Forest, wrap:true);
        }
    }
}
