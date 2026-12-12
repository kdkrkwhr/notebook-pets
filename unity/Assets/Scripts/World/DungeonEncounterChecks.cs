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
                Debug.Log("Dungeon encounter checks passed: ten region models, actual HP, flashes, pause, skip, 3x and rewards.");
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
            foreach(string region in new[]{"hellgate","icekingdom","dreamforest","sunkenpalace","clockworkcity"})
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
                    explorer.Resolve(run,()=>callbacks++);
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
                stage=stage%4+1;
            }
            UnityEngine.Object.Destroy(root);
        }

        private static void Capture(Camera camera,string path)
        {
            const int w=1120,h=630;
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
