using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        [Serializable]
        private sealed class FloorGrid { public string[] room, yard; }

        private const float Tile = .5f;
        private const float BodyMargin = .16f;
        private FloorGrid floorGrid;
        private HousingState housing;
        private readonly Dictionary<string,HousingItem> catalog = new Dictionary<string,HousingItem>();
        private readonly Dictionary<string,Mesh> furnitureMeshes = new Dictionary<string,Mesh>();
        private readonly Dictionary<string,MeshRenderer> furnitureViews = new Dictionary<string,MeshRenderer>();
        private GameObject furnitureRoot, gridView, ghost, tileView;
        private Mesh gridMesh, tileMesh;
        private Material furniturePaint, gridPaint, footprintPaint;
        private Action<HousingPlacement> onHousingDrop;
        private MaterialPropertyBlock ghostTint;
        private AtelierMotes landingDust;
        private Transform landingFurniture;
        private float landingAge, turnAge;
        private bool turningFurniture;
        private Vector3 landingScale, landingFloor, previewFloor;
        private Quaternion turnFrom;
        private HousingPlacement selection;
        private Vector2 grabOffset, pressPixel;
        private bool validSelection, pressedInWorld, pickedOnPress, selectionChecked;

        public bool HousingEditing => onHousingDrop != null;
        public event Action<string> HousingHint;
        public Func<Vector2,bool> HousingPointerOverUI { private get; set; }

        private string[] GridRows => Zone == "yard" ? floorGrid.yard : floorGrid.room;
        private static Vector2 GridOrigin(string zone) =>
            zone == "yard" ? new Vector2(-7,-4.5f) : new Vector2(-4,-3);

        public Vector2 HousingCellScreenPoint(int x, int z)
        {
            if (!view || Zone == null) return default;
            var point = GridOrigin(Zone) + new Vector2(x+.5f, z+.5f)*Tile;
            return view.WorldToScreenPoint(transform.TransformPoint(Place(point,0f)));
        }

        private void LoadHousingResources()
        {
            if (floorGrid != null) return;
            var asset = Resources.Load<TextAsset>("Hideout/HousingGrid");
            floorGrid = JsonUtility.FromJson<FloorGrid>(asset.text);
            ghostTint = new MaterialPropertyBlock();
            furniturePaint = Scenery.Paint();
            gridPaint = Scenery.Paint();
            footprintPaint = Scenery.Paint();
            Scenery.Transparent(gridPaint);
            Scenery.Transparent(footprintPaint);
            gridPaint.SetColor("_Tint",new Color(.53f,.91f,.83f,.72f));
            footprintPaint.renderQueue = gridPaint.renderQueue + 1;
            var shape = new DungeonMesh();
            shape.Block(Vector3.zero,.98f,.012f,.98f,new Color(1f,1f,1f,.58f));
            foreach (int side in new[] { -1, 1 })
            {
                shape.Block(new Vector3(side*.49f,.012f,0), .035f,.018f,1,Color.white);
                shape.Block(new Vector3(0,.012f,side*.49f), 1,.018f,.035f,Color.white);
            }
            tileMesh = shape.Bake("배치 영역");
        }

        public void SetHousing(HousingState state)
        {
            CancelHousingSelection();
            housing = state;
            catalog.Clear();
            if (state?.items != null)
                foreach (var item in state.items)
                    if (item != null && !string.IsNullOrEmpty(item.id)) catalog[item.id] = item;
            RenderHousing();
            if (!pet || Zone == null || desktop) return;
            // Loaded notebooks can contain a character position saved independently of the furniture revision.
            if (!Paths.Walkable(location))
            {
                EndManualMovement();
                location = Paths.Spawn;
                dirty = true;
                PlacePet();
                SavePosition();
            }
            var from = location;
            foreach (var stop in route)
            {
                if (!Paths.Visible(from,stop)) { StopWalking(); break; }
                from = stop;
            }
        }

        private static Vector2Int SizeOf(HousingItem item, int rotation)
        {
            return rotation == 90 || rotation == 270 ? new Vector2Int(item.depth,item.width) :
                new Vector2Int(item.width,item.depth);
        }

        private static RectInt Footprint(HousingPlacement p, HousingItem item) =>
            new RectInt(new Vector2Int(p.x,p.z),SizeOf(item,p.rotation));

        private static bool BlocksFeet(string itemId) => itemId != "rug" && itemId != "yard-picnic";

        private static Vector4 RouteBounds(HousingPlacement p, HousingItem item)
        {
            var origin = GridOrigin(p.zone);
            var rect = Footprint(p,item);
            return new Vector4(origin.x+rect.xMin*Tile-BodyMargin, origin.x+rect.xMax*Tile+BodyMargin,
                origin.y+rect.yMin*Tile-BodyMargin, origin.y+rect.yMax*Tile+BodyMargin);
        }

        private List<Vector4> FurnitureObstacles(string zone, string exceptKey = null)
        {
            var result = new List<Vector4>();
            if (housing?.placements != null)
                foreach (var p in housing.placements)
                    if (p.zone == zone && p.key != exceptKey && BlocksFeet(p.itemId) && catalog.TryGetValue(p.itemId,out var item))
                        result.Add(RouteBounds(p,item));
            return result;
        }

        private void RenderHousing()
        {
            landingFurniture = null;
            if (furnitureRoot) { furnitureRoot.SetActive(false); Destroy(furnitureRoot); furnitureRoot = null; }
            furnitureViews.Clear();
            yardPaths.SetFurniture(FurnitureObstacles("yard"));
            roomPaths.SetFurniture(FurnitureObstacles("room"));
            var scenery = Zone == "yard" ? yard : room;
            if (!scenery || Visiting || housing?.placements == null) return;
            LoadHousingResources();
            furnitureRoot = new GameObject("소유한 가구");
            furnitureRoot.transform.SetParent(scenery.transform,false);
            foreach (var p in housing.placements)
            {
                if (p.zone != Zone || !catalog.TryGetValue(p.itemId,out var item)) continue;
                var obj = FurnitureObject(item,furnitureRoot.transform);
                PoseFurniture(obj.transform,p,item);
                furnitureViews[p.key] = obj.GetComponent<MeshRenderer>();
            }
        }

        private GameObject FurnitureObject(HousingItem item, Transform parent)
        {
            if (!furnitureMeshes.TryGetValue(item.id,out var mesh))
                furnitureMeshes[item.id] = mesh = HousingFurnitureModels.Build(item);
            var obj = new GameObject(item.label);
            obj.transform.SetParent(parent,false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = furniturePaint;
            obj.transform.localScale = new Vector3(item.width*Tile,.76f,item.depth*Tile);
            return obj;
        }

        private Vector3 HousingFloor(Vector2 point)
        {
            var scene = Zone == "yard" ? yard : room;
            return scene.SampleFloor(Place(point,Paths.Height(point)),out _);
        }

        private void PoseFurniture(Transform handle, HousingPlacement p, HousingItem item)
        {
            var rect = Footprint(p,item);
            var center = GridOrigin(Zone) + rect.center * Tile;
            handle.localPosition = HousingFloor(center) + Vector3.up*.006f;
            handle.localRotation = Quaternion.Euler(0,p.rotation,0);
        }

        public bool CanPlaceHousing(HousingPlacement p)
        {
            if (p == null || p.zone != Zone || !catalog.TryGetValue(p.itemId,out var item) ||
                item.zone != Zone || item.count < 1 || (p.rotation != 0 && p.rotation != 90 &&
                p.rotation != 180 && p.rotation != 270)) return false;
            LoadHousingResources();
            var rect = Footprint(p,item);
            var rows = GridRows;
            if (rect.xMin < 0 || rect.yMin < 0 || rect.yMax > rows.Length || rect.xMax > rows[0].Length) return false;
            for (int z=rect.yMin; z<rect.yMax; z++)
                for (int x=rect.xMin; x<rect.xMax; x++) if (rows[z][x] != '1') return false;
            if (housing?.placements != null)
            {
                foreach (var other in housing.placements)
                    if (other.zone == Zone && other.key != p.key && catalog.TryGetValue(other.itemId,out var otherItem) &&
                        rect.Overlaps(Footprint(other,otherItem))) return false;
            }
            if (!BlocksFeet(p.itemId)) return true;
            var obstacles = FurnitureObstacles(Zone,p.key);
            obstacles.Add(RouteBounds(p,item));
            var trial = new HideoutPaths(Zone == "yard");
            trial.SetFurniture(obstacles);
            return trial.Walkable(location) && trial.Route(location,trial.Door) != null;
        }

        public void BeginHousingEdit(Action<HousingPlacement> onDrop)
        {
            if (!pet || !view || Zone == null || desktop || InteractionBusy || evolution != null || onDrop == null) return;
            if (Visiting) return;
            EndTrail();
            EndHousingEdit();
            LoadHousingResources();
            StopWalking();
            touch.Clear();
            onHousingDrop = onDrop;
            ShowHousingGrid();
            HousingHint?.Invoke(GameLanguage.Text("보관함에서 고르거나, 놓인 가구를 잡아 옮기세요.", "Pick an item from storage or drag furniture to move it."));
        }

        private void ShowHousingGrid()
        {
            var rows = GridRows;
            var origin = GridOrigin(Zone);
            var shape = new DungeonMesh();
            void Edge(Vector2 a, Vector2 b)
            {
                var center = HousingFloor((a+b)*.5f);
                center.y += .074f;
                shape.Block(center,Mathf.Abs(a.x-b.x)+.017f,.008f,Mathf.Abs(a.y-b.y)+.017f,Color.white);
            }
            for (int z=0;z<rows.Length;z++)
                for (int x=0;x<rows[z].Length;x++)
                {
                    if (rows[z][x] != '1') continue;
                    var corner = origin + new Vector2(x,z)*Tile;
                    var right = corner + Vector2.right*Tile;
                    var front = corner + Vector2.up*Tile;
                    if (x == 0 || rows[z][x-1] != '1') Edge(corner,front);
                    if (z == 0 || rows[z-1][x] != '1') Edge(corner,right);
                    Edge(right,right+Vector2.up*Tile);
                    Edge(front,front+Vector2.right*Tile);
                }
            gridMesh = shape.Bake("배치 가능한 바닥선");
            gridView = Overlay("가구 배치 격자",gridMesh,gridPaint);
        }

        private GameObject Overlay(string label, Mesh mesh, Material paint)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj;
        }

        public void SelectHousingItem(string itemId)
        {
            if (!HousingEditing || !catalog.TryGetValue(itemId,out var item) || item.zone != Zone || item.count < 1) return;
            HousingPlacement existing = null;
            if (housing.placements != null)
                foreach (var p in housing.placements) if (p.zone == Zone && p.itemId == itemId) { existing = p; break; }
            SelectFurniture(item,existing);
        }

        private void SelectFurniture(HousingItem item, HousingPlacement existing)
        {
            CancelHousingSelection();
            selection = new HousingPlacement { key=existing?.key ?? "", itemId=item.id, zone=Zone,
                x=existing?.x ?? 0, z=existing?.z ?? 0, rotation=existing?.rotation ?? 0 };
            if (existing != null && furnitureViews.TryGetValue(existing.key,out var original)) original.enabled = false;
            ghost = FurnitureObject(item,transform);
            ghost.name = item.label + " 배치 미리보기";
            tileView = Overlay("가구가 차지할 칸",tileMesh,footprintPaint);
            if (existing != null) RefreshHousingPreview();
            else { ghost.SetActive(false); tileView.SetActive(false); }
            HousingHint?.Invoke(item.label + GameLanguage.Text(" · R로 회전하고 원하는 칸에 놓으세요.", " · Press R to rotate, then place it on a tile."));
        }

        public void RotateHousing()
        {
            if (selection == null) return;
            turnFrom = ghost.transform.localRotation;
            turnAge = 0;
            turningFurniture = ghost.activeSelf;
            selection.rotation = (selection.rotation + 90) % 360;
            AtelierAudio.Current?.TurnFurniture();
            grabOffset = Vector2.zero;
            RefreshHousingPreview();
        }

        private void RefreshHousingPreview()
        {
            var item = catalog[selection.itemId];
            bool wasValid = validSelection;
            validSelection = CanPlaceHousing(selection);
            if (!selectionChecked || wasValid != validSelection)
                HousingHint?.Invoke(validSelection ? GameLanguage.Text("이 칸에 놓으려면 클릭하거나 드래그를 마치세요.", "Click or release to place the furniture here.") :
                    GameLanguage.Text("빨간 칸에는 놓을 수 없어요. 가구와 버디의 출입길을 비워 주세요.", "Red tiles are blocked. Keep the doorway clear and leave room for other furniture."));
            selectionChecked = true;
            var color = validSelection ? new Color(.30f,.93f,.68f,.66f) : new Color(.96f,.16f,.13f,.83f);
            footprintPaint.SetColor("_Tint",color);
            ghostTint.SetColor("_Tint",validSelection ? new Color(.88f,1f,.94f) : new Color(1f,.24f,.21f));
            ghost.GetComponent<MeshRenderer>().SetPropertyBlock(ghostTint);
            ghost.SetActive(true);
            tileView.SetActive(true);
            PoseFurniture(ghost.transform,selection,item);
            previewFloor = ghost.transform.localPosition;
            var size = SizeOf(item,selection.rotation);
            tileView.transform.localPosition = ghost.transform.localPosition + Vector3.up*.080f;
            tileView.transform.localScale = new Vector3(size.x*Tile,1,size.y*Tile);
        }

        private HousingPlacement HitFurniture(Ray ray)
        {
            HousingPlacement hit = null;
            float nearest = float.PositiveInfinity;
            if (housing?.placements == null) return null;
            foreach (var p in housing.placements)
            {
                if (!furnitureViews.TryGetValue(p.key,out var renderer) || !renderer.enabled ||
                    !renderer.bounds.IntersectRay(ray,out float distance) || distance >= nearest) continue;
                nearest = distance;
                hit = p;
            }
            return hit;
        }

        // Called only after an accepted drop. Reloading the same revision is silent.
        internal void LandFurniture(HousingPlacement requested)
        {
            if (requested == null || housing?.placements == null || requested.zone != Zone) return;
            foreach (var placed in housing.placements)
            {
                if (placed.zone != Zone || placed.itemId != requested.itemId ||
                    placed.x != requested.x || placed.z != requested.z || placed.rotation != requested.rotation ||
                    !furnitureViews.TryGetValue(placed.key, out var renderer)) continue;
                landingFurniture = renderer.transform;
                landingScale = landingFurniture.localScale;
                landingFloor = landingFurniture.localPosition;
                landingAge = 0;
                if (!landingDust) landingDust = AtelierMotes.Create(transform, "Placement dust", 36);
                AnimateHousing(0);
                break;
            }
        }

        private void AnimateHousing(float dt)
        {
            if (ghost && tileView && ghost.activeSelf && selection != null)
            {
                float pulse = .5f + .5f * Mathf.Sin(6f * Time.unscaledTime);
                var tint = validSelection ? new Color(.30f,.93f,.68f,.68f) : new Color(.96f,.16f,.13f,.79f);
                tint.a += pulse * .15f;
                footprintPaint.SetColor("_Tint", tint);
                if (turningFurniture)
                {
                    turnAge += dt;
                    float t = Mathf.Clamp01(turnAge / .21f);
                    ghost.transform.localRotation = Quaternion.Slerp(turnFrom, Quaternion.Euler(0,selection.rotation,0),
                        Mathf.SmoothStep(0, 1, t));
                    ghost.transform.localPosition = previewFloor + Vector3.up * (.13f * Mathf.Sin(Mathf.PI * t));
                    if (t >= 1f) turningFurniture = false;
                }
            }
            if (!landingFurniture) return;
            const float contact = .125f;
            float before = landingAge;
            landingAge += dt;
            if (before < contact && landingAge >= contact)
            {
                for (int i = 0; i < 14; i++)
                {
                    float angle = i * Mathf.PI / 7;
                    var ray = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    var point = landingFurniture.TransformPoint(ray * .46f);
                    var here = transform.InverseTransformPoint(point);
                    var outwards = transform.InverseTransformDirection(landingFurniture.TransformDirection(ray));
                    landingDust.Emit(here + Vector3.up * .04f, outwards * .53f + Vector3.up * .25f,
                        new Color(1f,.79f,.53f,.48f), .22f + .03f*(i%3), .42f + .04f*(i%4));
                }
            }
            if (landingAge >= .58f)
            {
                landingFurniture.localPosition = landingFloor;
                landingFurniture.localScale = landingScale;
                landingFurniture = null;
                return;
            }
            float fall = Mathf.Clamp01(landingAge / contact);
            float after = Mathf.Max(0, landingAge - contact);
            float rebound = Mathf.Exp(-10 * after);
            float bounce = Mathf.Max(0, Mathf.Sin(24 * after)) * rebound;
            float height = 1f - .14f * Mathf.Pow(fall, 4) * Mathf.Cos(29 * after) * rebound;
            float side = 1f / Mathf.Sqrt(height);
            landingFurniture.localPosition = landingFloor + Vector3.up * (.19f * (1 - fall*fall) + .095f * bounce);
            landingFurniture.localScale = Vector3.Scale(landingScale, new Vector3(side, height, side));
        }

        private void UpdateHousing()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && selection != null) { CancelHousingSelection(); return; }
            if (Input.GetKeyDown(KeyCode.R)) RotateHousing();
            Vector2 pixel = Input.mousePosition;
            bool over = HousingPointerOverUI?.Invoke(pixel) ?? BirthScreen.PointerOverUi;
            if (over)
            {
                if (Input.GetMouseButtonUp(0)) { pressedInWorld=false; pickedOnPress=false; }
                return;
            }
            var ray = view.ScreenPointToRay(pixel);
            var floor = new Plane(transform.up,transform.position);
            if (!floor.Raycast(ray,out float distance)) return;
            var hitFloor = transform.InverseTransformPoint(ray.GetPoint(distance));
            var cursor = new Vector2(hitFloor.x,-hitFloor.z);
            if (Input.GetMouseButtonDown(0))
            {
                pressPixel = pixel;
                if (selection == null)
                {
                    var picked = HitFurniture(ray);
                    if (picked != null)
                    {
                        SelectFurniture(catalog[picked.itemId],picked);
                        pickedOnPress = true;
                        grabOffset = GridOrigin(Zone) + Footprint(picked,catalog[picked.itemId]).center*Tile - cursor;
                    }
                }
                pressedInWorld = true;
            }
            if (selection == null) return;
            var size = SizeOf(catalog[selection.itemId],selection.rotation);
            Vector2 grid = (cursor+grabOffset-GridOrigin(Zone))/Tile - (Vector2)size*.5f;
            int x = Mathf.RoundToInt(grid.x), z = Mathf.RoundToInt(grid.y);
            if (!selectionChecked || x != selection.x || z != selection.z)
            {
                selection.x=x; selection.z=z;
                RefreshHousingPreview();
            }
            if (!Input.GetMouseButtonUp(0) || !pressedInWorld) return;
            pressedInWorld = false;
            bool pickedOnly = pickedOnPress && (pixel-pressPixel).sqrMagnitude < 25f;
            pickedOnPress = false;
            if (pickedOnly) return;
            if (!validSelection)
            {
                HousingHint?.Invoke(GameLanguage.Text("빨간 칸에는 놓을 수 없어요. 가구와 버디의 출입길을 비워 주세요.", "Red tiles are blocked. Keep the doorway clear and leave room for other furniture."));
                return;
            }
            var saved = selection;
            CancelHousingSelection();
            onHousingDrop?.Invoke(saved);
        }

        private static void RemoveHousingObject(ref GameObject obj)
        {
            if (obj) { obj.SetActive(false); Destroy(obj); }
            obj = null;
        }

        private void CancelHousingSelection()
        {
            if (selection != null && furnitureViews.TryGetValue(selection.key,out var original) && original)
                original.enabled = true;
            selection = null;
            turningFurniture = false;
            selectionChecked = false;
            grabOffset = Vector2.zero;
            pressedInWorld = false;
            pickedOnPress = false;
            RemoveHousingObject(ref ghost);
            RemoveHousingObject(ref tileView);
        }

        public void EndHousingEdit()
        {
            onHousingDrop = null;
            CancelHousingSelection();
            RemoveHousingObject(ref gridView);
            if (gridMesh) { Destroy(gridMesh); gridMesh = null; }
            touch.Clear();
        }

        private void DisposeHousing()
        {
            EndHousingEdit();
            foreach(var mesh in furnitureMeshes.Values) if (mesh) Destroy(mesh);
            if (furniturePaint) Destroy(furniturePaint);
            if (gridPaint) Destroy(gridPaint);
            if (footprintPaint) Destroy(footprintPaint);
            if (tileMesh) Destroy(tileMesh);
        }
    }
}
