#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    public static class DungeonEncounterChecks
    {
        private const string Pending = "NoteBuddy.DungeonEncounterChecks";
        private const string Recipe = "{\"gait\":\"biped\",\"parts\":[{\"name\":\"Body\",\"joint\":\"body\",\"shape\":\"oval\",\"color\":\"#7895BB\",\"p\":[0,0.5,0],\"s\":[0.7,1,0.7]}],\"designSource\":\"modular-v1\",\"modular\":{\"baseBody\":\"ChibiBiped\",\"headPart\":\"BabyHorns\",\"backPart\":\"BackSpines\",\"tailPart\":\"DragonTail\",\"primaryColor\":\"#7895BB\",\"accentColor\":\"#F4D089\",\"marking\":\"BellyPatch\",\"sourceSpecies\":\"dragon\",\"sourceElement\":\"wind\"}}";

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run in Unity batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetBool(Pending,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.update += CheckInPlayMode;

        private static void CheckInPlayMode()
        {
            if (!SessionState.GetBool(Pending,false) || !Application.isPlaying || Time.frameCount<2) return;
            SessionState.EraseBool(Pending);
            try
            {
                string folder = Environment.GetEnvironmentVariable("NOTEBUDDY_DUNGEON_CAPTURES");
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                CheckAll(folder);
                if (!string.IsNullOrEmpty(folder)) ExpeditionIcons.Capture(folder);
                Debug.Log("Dungeon encounter checks passed: 16 models, eight outfits, actual HP, flashes, pause, skip, 3x and rewards.");
                EditorApplication.Exit(0);
            }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void Require(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static void CheckAll(string folder)
        {
            var names = new HashSet<string>();
            var sizes = new HashSet<int>();
            var root = new GameObject("Dungeon encounter checks");
            var explorer = root.AddComponent<DungeonAutoExplorer>();
            int stage = 1;
            var data = File.ReadAllText(Path.Combine(Application.dataPath,"..","service","catalog_en.json"));
            var catalog = JsonUtility.FromJson<WardrobeState>(data).items;
            Require(catalog.Length == 36, "Incomplete wearable catalog");
            Require(EquipmentModels.ExpeditionItems.Distinct().Count() == 12 &&
                    catalog.Skip(24).Select(item => item.id).OrderBy(id => id)
                        .SequenceEqual(EquipmentModels.ExpeditionItems.OrderBy(id => id)),
                    "The expedition atlas does not cover the new catalog entries");
            foreach(string region in new[]{"hellgate","icekingdom","dreamforest","sunkenpalace","clockworkcity",
                                           "forestruins","abandonedlab","dragonnest"})
            {
                explorer.Open(Recipe,"dragon",stage,"fire",region,3,"catalog",0);
                var dungeon = root.GetComponentInChildren<DungeonGenerator3D>();
                var buddy = root.GetComponentInChildren<RecipeBuddy>();
                var view = root.GetComponentInChildren<Camera>();
                view.aspect=16f/9f;
                float height=buddy.VisibleBounds().size.y;
                foreach(bool boss in new[]{false,true})
                {
                    int index = boss ? 2 : 0;
                    var target=dungeon.RoomEnemy(index).GetComponent<DungeonEnemyActor>();
                    var body=target.Model.GetComponent<MeshRenderer>();
                    var detail=target.Model.GetChild(0);
                    var bar=(RectTransform)target.Hud.transform.Find("HP");
                    Require(target.Guardian==boss && names.Add(target.name) && sizes.Add(body.GetComponent<MeshFilter>().sharedMesh.vertexCount),
                        "Reused regional silhouette or name for "+region);
                    Require(target.Hud.GetComponent<Canvas>().renderMode==RenderMode.WorldSpace &&
                        target.Hud.GetComponentInChildren<Text>(true).text==target.name &&
                        body.sharedMaterial.GetFloat("_VertexPigment")==1 && body.sharedMaterial.GetFloat("_OutlinePixels")>0 &&
                        target.transform.Find("Pet contact shadow"),"Missing world presentation for "+target.name);
                    Bounds bounds=body.bounds;
                    bounds.Encapsulate(detail.GetComponent<MeshRenderer>().bounds);
                    float ratio=bounds.size.y/height;
                    Require(boss ? ratio>1.8f && ratio<2.2f : ratio>.7f && ratio<1,
                        "Enemy-to-buddy height ratio for "+target.name+" = "+ratio);
                    var run=new DungeonRun{roomIndex=index,roomKind=boss ? "boss" : "enemy",enemy="beetle",bossElement="water",
                        startHp=90,maxHp=100,maxEnemyHp=80,hp=73,enemyHp=0,outcome="win",
                        complete=boss,coins=boss?10:0,turns=new[]{
                            new DungeonTurn{round=1,hp=90,enemyHp=52,damage=0,enemyDamage=28,dodged=true},
                            new DungeonTurn{round=2,hp=73,enemyHp=0,damage=17,enemyDamage=52}}};
                    int callbacks=0;
                    explorer.Travel(index,null,"fork"); explorer.Skip();
                    explorer.PlaybackSpeed=1;
                    explorer.Resolve(run,()=>callbacks++, hasNextRoom: !boss);
                    Require(explorer.EnemyHp==80 && bar.gameObject.activeSelf, "Initial HP for "+target.name);
                    for(int i=0;i<45;i++) explorer.Advance(.02f);
                    if (!string.IsNullOrEmpty(folder)) Capture(view,Path.Combine(folder,region+(boss?"-guardian":"-normal")+".png"));
                    var partPose=detail.localRotation;
                    for(int i=0;i<28;i++) explorer.Advance(.02f);
                    // At 1.46 s the first projectile is just short of contact at 1.4656 s.
                    Require(explorer.EnemyHp==80,"HP changed before contact");
                    explorer.Advance(.02f);
                    Require(explorer.EnemyHp==52 && explorer.PlayerHp==90 &&
                        Mathf.Abs(Mathf.InverseLerp(.05f,.95f,bar.anchorMax.x)-52f/80f)<.001f,
                        "Stored hit did not reach the world bar for "+target.name);
                    var block=new MaterialPropertyBlock(); body.GetPropertyBlock(block);
                    Require(block.GetFloat("_HitFlash")>.9f,"Missing white impact for "+target.name);
                    if(region=="clockworkcity") Require(Quaternion.Angle(partPose,detail.localRotation)>8,"Static clockwork cog");
                    Require(explorer.ImpactHold >= .04f && explorer.ImpactHold <= .08f, "Hit-stop duration outside budget");
                    var values = root.GetComponentInChildren<DungeonDamageNumbers>();
                    Require(values.GetComponentInChildren<UnityEngine.UI.Text>().text == "-28", "Wrong outgoing damage popup");
                    if (region == "hellgate" && !string.IsNullOrEmpty(folder))
                        Capture(view, Path.Combine(folder, boss ? "boss-hit.png" : "normal-hit.png"));
                    var paused=target.transform.position;
                    explorer.Paused=true; explorer.Advance(.12f); explorer.Paused=false;
                    Require(target.transform.position==paused && explorer.EnemyHp==52,"Pause advanced the encounter");
                    explorer.Advance(.02f);
                    Require(target.transform.position==paused && explorer.EnemyHp==52,"Impact did not hold the hit pose");
                    for (int i=0;i<3;i++) explorer.Advance(.02f);
                    body.GetPropertyBlock(block);
                    Require(block.GetFloat("_HitFlash") > 0 && block.GetFloat("_HitFlash") < .8f, "Flash did not fade");
                    for (int i=0;i<3;i++) explorer.Advance(.02f);
                    body.GetPropertyBlock(block);
                    Require(block.GetFloat("_HitFlash")==0,"White flash outlasted impact");
                    explorer.PlaybackSpeed=3;
                    if(boss)
                    {
                        bool sawHit = false;
                        for (int i=0;i<75 && callbacks==0;i++)
                        {
                            explorer.Advance(.025f);
                            if (sawHit || explorer.PlayerHp != 73 || explorer.ImpactHold <= 0) continue;
                            var icons = values.GetComponent<PetCareEffects>();
                            sawHit = icons.ActiveCount(PetCareEffects.Symbol.Star) == 1 &&
                                icons.ActiveCount(PetCareEffects.Symbol.Sweat) == 1 &&
                                Array.Exists(values.GetComponentsInChildren<UnityEngine.UI.Text>(), label => label.text == "-17");
                            if (region == "hellgate" && !string.IsNullOrEmpty(folder))
                                Capture(view, Path.Combine(folder, "buddy-hit.png"));
                        }
                        Require(sawHit, "3x playback missed the stored incoming hit and reactions");
                    }
                    else explorer.Skip();
                    explorer.Skip();
                    Require(!values.GetComponentInChildren<UnityEngine.UI.Text>() && explorer.ImpactHold == 0,
                        "Damage feedback survived skip or the result");
                    Require(callbacks==1 && explorer.PlayerHp==run.hp && explorer.EnemyHp==run.enemyHp &&
                        explorer.Phase==(boss?"reward":"result") && !target.gameObject.activeSelf,
                        "Wrong final state at "+target.name);
                    if(boss) Debug.Log($"{region}: visible guardian / buddy height = {ratio:F3}, {target.name}");
                }
                var set = catalog.Where(item => item.region == region).ToArray();
                Require(set.Length == 4 && set.All(item => EquipmentModels.Slot(item.id) == item.slot),
                        "Catalog and sockets disagree for " + region);
                var outfit = set.Select(item => item.id).ToArray();
                Require(buddy.Equipment.Apply(outfit, buddy.gameObject.layer), "No equipment attached for " + region);
                foreach (var item in set)
                {
                    var renderer = buddy.GetComponentsInChildren<MeshRenderer>().SingleOrDefault(r => r.name == item.id);
                    Require(renderer && renderer.transform.parent.name.Equals(item.slot + "Socket", StringComparison.OrdinalIgnoreCase)
                            && renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount > 60 && renderer.bounds.size.y > .01f,
                            "Missing regional wearable " + item.id);
                }
                Require(!buddy.Equipment.Apply(outfit, buddy.gameObject.layer), "Same outfit was recreated for " + region);
                buddy.Equipment.Apply(Array.Empty<string>(), buddy.gameObject.layer);
                Require(!buddy.GetComponentsInChildren<MeshRenderer>().Any(r => outfit.Contains(r.name)),
                        "Unequipped meshes remain visible in " + region);
                stage=stage%4+1;
            }
            CheckGuardianFraming(root, explorer);
            CheckResultFraming(root, explorer, folder);
            UnityEngine.Object.Destroy(root);
        }

        private static void CheckGuardianFraming(GameObject root, DungeonAutoExplorer explorer)
        {
            foreach (float aspect in new[] { 1.6f, 16f / 9f, .7f })
            {
                explorer.Open(Recipe, "dragon", 1, "fire", "dragonnest", 5, "framing", 4);
                var view = root.GetComponentInChildren<Camera>();
                var buddy = root.GetComponentInChildren<RecipeBuddy>();
                var stage = root.GetComponentInChildren<DungeonGenerator3D>();
                view.aspect = aspect;
                explorer.PlaybackSpeed = 1;
                explorer.HeaderInset = aspect < 1 ? .145f : .105f;
                explorer.Travel(4, null, "trial");
                explorer.Skip();
                // A real player reads the choice card before committing. The buddy turns to face them.
                for (int i = 0; i < 55; ++i) explorer.Advance(.02f);
                var guardian = stage.RoomEnemy(4);
                var plate = (RectTransform)guardian.GetComponent<DungeonEnemyActor>().Hud.transform;
                float choiceTop = view.WorldToViewportPoint(plate.TransformPoint(0, plate.rect.yMax, 0)).y;
                Require(choiceTop <= 1f - explorer.HeaderInset + .001f,
                    $"Guardian name behind choice controls at {aspect}: {choiceTop:F3}");
                float feet = view.WorldToViewportPoint(buddy.transform.position).y;
                Require(feet >= .26f, $"Buddy behind bottom choice card at {aspect}: {feet:F3}");
                Debug.Log($"Guardian choice {aspect:F3} : name top={choiceTop:F3}, feet={feet:F3}");
                explorer.Resolve(new DungeonRun { roomIndex = 4, roomKind = "boss", maxHp = 80, startHp = 80,
                    maxEnemyHp = 50, turns = new[] { new DungeonTurn { round = 1, hp = 70, enemyHp = 40 } } }, null);
                for (int i = 0; i < 40; ++i) explorer.Advance(.02f);
                float top = view.WorldToViewportPoint(plate.TransformPoint(0, plate.rect.yMax, 0)).y;
                Vector3 heading = Quaternion.Euler(0, buddy.Animator.FacingYaw, 0) * Vector3.back;
                Vector3 direction = Vector3.ProjectOnPlane(guardian.position - buddy.transform.position, Vector3.up);
                float facing = Vector3.Dot(heading, direction.normalized);
                Require(top <= 1f - explorer.HeaderInset + .001f && facing > .98f,
                    $"Guardian framing at {aspect}: name top={top:F3}, facing={facing:F3}");
            }
        }

        private static void CheckResultFraming(GameObject root, DungeonAutoExplorer explorer, string folder)
        {
            var outfit = new[] { "prism-goggles", "moon-egg-locket", "starwing-mantle", "comet-orbit" };
            foreach (float aspect in new[] { 1.6f, 16f / 9f, 1.05f, .7f })
            foreach (var (outcome, room, growth) in new[] { ("draw", 4, 1), ("win", 4, 1), ("lose", 4, 4), ("lose", 0, 1), ("win", 0, 1) })
            {
                bool won = outcome == "win", boss = room == 4;
                explorer.Open(Recipe, "dragon", growth, "fire", "dragonnest", 5, "ending", room, outfit);
                var view = root.GetComponentInChildren<Camera>();
                var buddy = root.GetComponentInChildren<RecipeBuddy>();
                var stage = root.GetComponentInChildren<DungeonGenerator3D>();
                var foe = stage.RoomEnemy(room).GetComponent<DungeonEnemyActor>();
                view.aspect = aspect;
                explorer.HeaderInset = aspect < 1.1f ? 106f * aspect / 480f : 70f / 680f;
                float edge = BirthScreen.ResultBand(aspect < 1.1f ? 480 : 1024) /
                             (aspect < 1.1f ? 480f / aspect : 680f);
                explorer.ResultInset = edge;
                explorer.PlaybackSpeed = won ? 3 : 1;
                explorer.Travel(room, null, "trial");
                explorer.Skip();
                int callbacks = 0;
                var result = new DungeonRun { roomIndex = room, roomKind = boss ? "boss" : "enemy", enemy = "beetle", roomCount = 5,
                    hp = won ? 19 : 0, maxHp = 80, startHp = 80, maxEnemyHp = 50,
                    enemyHp = outcome == "lose" ? 16 : 0, outcome = outcome, complete = won && boss,
                    turns = new[] { new DungeonTurn { round = 1, enemyDamage = 50, damage = 80 } } };
                explorer.Resolve(result, () => callbacks++);
                if (boss && outcome == "lose") explorer.Skip();
                for (int tick = 0; tick < 230 && callbacks == 0; tick++)
                {
                    explorer.Advance(.02f);
                    if (aspect < 1f && explorer.Phase == "result") explorer.Skip();
                }
                Require(callbacks == 1 && explorer.PlayerHp == result.hp && explorer.EnemyHp == result.enemyHp,
                        "Presentation changed the settlement for " + outcome);
                // The result replaces combat controls immediately, including when a user skips.
                float arrival = view.WorldToViewportPoint(buddy.transform.position).y;
                Require(arrival > edge, $"Result covers the buddy on arrival at {aspect} ({outcome}): {arrival:F3}");
                Require(!foe.Hud.gameObject.activeInHierarchy && foe.gameObject.activeSelf == !won,
                        "Combat bar or guardian survived the wrong ending");
                for (int i = 0; i < 75; i++) explorer.Advance(.02f);
                var body = ProjectMeshes(view, buddy.transform);
                bool solo = won && !boss; // A pending choice can outlast the entrance.
                var companion = solo ? body : ProjectMeshes(view, won ? stage.Chest : foe.Model);
                Debug.Log($"Result {outcome}, room {room} at {aspect:F3}: buddy {body:F3}, other {companion:F3}, floor {arrival:F3}");
                if (aspect == 1.6f && !string.IsNullOrEmpty(folder))
                    Capture(view, Path.Combine(folder, "ending-" + (boss ? outcome : solo ? "expired" : "first-room") + ".png"));
                // Measure size on the shorter screen edge so portrait and landscape stay comparable.
                Require(body.yMin > edge && body.yMax < .98f && body.xMin > .01f && body.xMax < .99f &&
                        body.height > .22f * Mathf.Min(aspect, 1f),
                        $"Incomplete or tiny dressed buddy at {aspect}, {outcome}: {body:F3}");
                if (solo)
                    Require(explorer.Phase == "result" && !stage.Chest.gameObject.activeSelf && Mathf.Abs(body.center.x - .5f) < .06f &&
                            BirthScreen.ResultTitle(result) == GameLanguage.Text("방 클리어", "Room cleared"), "Incorrect solo room ending");
                else
                    Require(companion.yMin > edge && companion.yMax < .995f && companion.xMin > .005f && companion.xMax < .995f &&
                            body.center.x < companion.center.x, $"Cropped chest or opponent at {aspect}: {companion:F3}");
                if (aspect < 1f)
                {
                    float center = (Mathf.Min(body.yMin, companion.yMin) + Mathf.Max(body.yMax, companion.yMax)) * .5f;
                    Require(Mathf.Abs(center - (1f + edge) * .5f) < .09f, $"Unbalanced portrait ending at {center:F3}");
                }
                var facing = Quaternion.Euler(0, buddy.Animator.FacingYaw, 0) * Vector3.back;
                var gaze = Vector3.ProjectOnPlane(view.transform.position - buddy.transform.position, Vector3.up);
                Require(Vector3.Dot(facing, gaze.normalized) > .92f, "The buddy should show its face at the end");
                explorer.Skip();
                Require(callbacks == 1, "Skipping a finished encounter delivered it again");
            }
        }

        private static Rect ProjectMeshes(Camera view, Transform subject)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var filter in subject.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                // The transparent corner vertices of the ground shadow are outside the character.
                if (filter.name == "Pet contact shadow") continue;
                foreach (var v in filter.sharedMesh.vertices)
                {
                    Vector2 point = view.WorldToViewportPoint(filter.transform.TransformPoint(v));
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void Capture(Camera camera,string path)
        {
            const int h=630;
            int w=Mathf.RoundToInt(h*camera.aspect);
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var previous=RenderTexture.active;
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,w,h),0,0); image.Apply();
                var pixels=image.GetPixels32();
                Require(pixels.Distinct().Take(100).Count()==100 &&
                    pixels.Count(c=>c.r>235 && c.g<30 && c.b>235)<100,"Empty frame or shader error: "+path);
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(image);
            }
        }
    }
}
#endif
