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
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    // No notebook, service, foreground input or user picture is used by this batch entry point.
    public static class WildEncounterChecks
    {
        private const string Key="NoteBuddy.WildEncounterChecks";
        private static readonly string[] Elements = {"fire","water","thunder","nature","wind","earth","light","dark"};
        private static readonly string[] Species = {"monster","plant","bird","machine","reptile","mammal","dragon","ghost","fairy"};

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run WildEncounterChecks in batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Register() => EditorApplication.update += Check;

        private static void Require(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException(detail);
        }

        private static void Check()
        {
            if (!Application.isPlaying || Time.frameCount < 2 || !SessionState.GetBool(Key,false)) return;
            SessionState.EraseBool(Key);
            try
            {
                string output=Environment.GetEnvironmentVariable("NOTEBUDDY_WILD_CAPTURES") ??
                    Path.GetFullPath(Path.Combine(Application.dataPath,"../../.local/village-release"));
                Directory.CreateDirectory(output);
                var sun=new GameObject("Fixture light").AddComponent<Light>();
                sun.type=LightType.Directional;
                sun.transform.rotation=Quaternion.Euler(48,-34,0);
                var home=new GameObject("Fixture home camera").AddComponent<Camera>();
                var parent=new GameObject("Encounter checks").transform;
                var record=new GameReply
                {
                    name="Pip",species="bird",element="water",
                    recipeJson="{\"gait\":\"biped\",\"parts\":[{\"name\":\"Body\",\"joint\":\"body\",\"shape\":\"oval\",\"color\":\"#65A6BC\",\"p\":[0,0.5,0],\"s\":[0.6,0.8,0.64]}]}",
                    adventure=new AdventureState{stage=1,element="water"}
                };
                var walk=new WalkEvent {kind="wild",species="plant",element="nature",level=4,title=GameLanguage.Text("식물족","Plant"),
                    attackMultiplier=.67f, enemyMultiplier=1.5f, choiceId="generic-walk"};
                var homeSun=RenderSettings.sun;
                var stage=WalkEncounterPresenter.Open(parent,home,record,walk);
                stage.View.aspect=16f/9f;
                var buddy=stage.GetComponentInChildren<RecipeBuddy>();
                var wild=stage.GetComponentInChildren<WildMonsterCatalog>();
                Require(!home.enabled && stage.View.enabled && buddy.Matches(record.recipeJson,record.species,1,"water"),
                    "The active camera and buddy should be specific to the encounter.");
                var key=RenderSettings.sun;
                Require(key && key.cullingMask==(1<<28) && key.shadows==LightShadows.Soft &&
                    wild.Figure.GetComponent<MeshRenderer>().shadowCastingMode==ShadowCastingMode.On &&
                    stage.transform.Find("Meadow and path").GetComponent<MeshRenderer>().receiveShadows,"Missing lit field or shadow caster.");
                Require(wild.GetComponentInChildren<EncounterHud>().transform.Find("Element icon"),"Missing elemental HUD icon.");
                stage.Animate(.34f);
                Require(wild.transform.localPosition.y>.55f,"The wild monster should jump into the clearing.");
                stage.Animate(.3f);
                Capture(stage.View,Path.Combine(output,"walk-arrival.png"),1280,720);
                stage.Animate(.55f);
                Require(stage.Ready && Mathf.Abs(Vector3.Distance(wild.transform.position,buddy.transform.position)-3)<.005f,
                    "The wild monster must land three metres in front of the companion.");
                foreach(var actor in new[]{wild.transform,buddy.transform})
                {
                    var p=stage.View.WorldToViewportPoint(actor.position+Vector3.up*.7f);
                    Require(p.z>0 && p.x>.07f && p.x<.93f && p.y>.22f && p.y<.88f,"Actor outside diagonal camera.");
                }
                Capture(stage.View,Path.Combine(output,"walk-encounter.png"),1280,720);
                var loss=new WildOutcome {choiceId=walk.choiceId,outcome="lose",xp=20,maxHp=10,maxEnemyHp=15,
                    turns=new[]{new DungeonTurn{round=1,hp=0,enemyHp=12,damage=10,enemyDamage=3}}};
                stage.Resolve(loss);
                stage.Resolve(new WildOutcome {choiceId=walk.choiceId,outcome="win"});
                stage.Animate(.39f);
                Require(buddy.transform.localPosition.z < -1.55f && wild.transform.localPosition.z > 1.55f,
                    "Recorded incoming and outgoing hits must push both figures back.");
                Capture(stage.View,Path.Combine(output,"walk-impact.png"),1280,720);
                stage.Animate(.6f);
                Require(stage.Result==loss && !stage.Playing,"Playback must retain the first recorded loss.");
                stage.Close();
                Require(home.enabled && !stage.gameObject.activeSelf,"Encounter camera leaked into the home.");
                Require(!key.isActiveAndEnabled && RenderSettings.sun==homeSun,"Encounter did not restore the previous sun.");
                var restored=WalkEncounterPresenter.Open(parent,home,record,walk);
                restored.Animate(1);
                Require(restored.ChoiceId==walk.choiceId,"Pending encounter changed on reopening.");
                restored.Resolve(new WildOutcome {choiceId=walk.choiceId,outcome="greet"});
                restored.Animate(.36f);
                Require(restored.GetComponentInChildren<PetCareEffects>().ActiveCount(PetCareEffects.Symbol.Heart)==2,"Greeting should show two hearts.");
                Capture(restored.View,Path.Combine(output,"walk-greeting.png"),1280,720);
                restored.Animate(1);
                Require(!restored.Playing,"Greeting did not finish.");
                restored.Close();
                var victory=WalkEncounterPresenter.Open(parent,home,record,walk);
                victory.Animate(1);
                victory.Resolve(new WildOutcome {choiceId=walk.choiceId,outcome="win",xp=86,food=1,maxHp=12,maxEnemyHp=10,
                    turns=new[]{new DungeonTurn{round=1,hp=8,enemyHp=0,damage=4,enemyDamage=10}}});
                victory.Animate(.88f);
                Require(victory.transform.Find("Wild battle rewards"),"Winning did not show the recorded reward.");
                Capture(victory.View,Path.Combine(output,"walk-rewards.png"),1280,720);
                victory.Animate(1);
                Require(!victory.Playing,"Victory presentation did not finish.");
                victory.Close();
                var escape=WalkEncounterPresenter.Open(parent,home,record,walk);
                escape.Animate(1);
                escape.Resolve(new WildOutcome{choiceId=walk.choiceId,outcome="flee"});
                escape.Animate(1);
                Require(!escape.Playing && !escape.GetComponentInChildren<RecipeBuddy>(),"Flee must leave the field.");
                escape.Close();
                Catalog(parent,output);
                Debug.Log("Wild encounter checks passed: 72 canonical references, 9 species, 3m camera, jump, loss, greeting, cleanup and resume. "+output);
                EditorApplication.Exit(0);
            }
            catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }

        private static void Catalog(Transform parent,string output)
        {
            var view=new GameObject("Catalog camera").AddComponent<Camera>();
            view.enabled=false;
            view.cullingMask=1<<28;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color32(228,221,202,255);
            view.orthographic=true; view.orthographicSize=8.05f; view.aspect=1.13f;
            view.transform.position=new Vector3(0,.68f,-19);
            var hashes=new HashSet<string>();
            for(int row=0; row<Species.Length; row++)
            for(int col=0; col<Elements.Length; col++)
            {
                var model=WildMonsterCatalog.Create(parent,28,Species[row],Elements[col]);
                model.transform.localPosition=new Vector3((col-3.5f)*2.12f,(4f-row)*1.77f,0);
                model.Drift(view,.72f);
                var mesh=model.Figure.GetComponent<MeshFilter>().sharedMesh;
                string path=Path.Combine(Application.dataPath,"../../assets/starters-v1",model.name+".png");
                using(var file=File.OpenRead(path))
                using(var sha=System.Security.Cryptography.SHA256.Create())
                {
                    string hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
                    Require(hash==model.SourceHash && hashes.Add(hash),"Wrong or repeated source portrait: "+model.name);
                }
                Require(mesh.vertexCount>200 && mesh.bounds.size.z>.35f && mesh.bounds.min.y>-.001f &&
                    model.Figure.GetComponent<MeshRenderer>().sharedMaterial.mainTexture.name==model.name,
                    "Incomplete painted 3D geometry for "+model.name);
            }
            Require(hashes.Count==72,"Missing species/element illustrations.");
            Capture(view,Path.Combine(output,"walk-wild-catalog-9x8.png"),1700,1500);
            // Separate reference views also expose the inferred volume in profile.
            for(int i=0;i<3;i++)
            {
                var model=WildMonsterCatalog.Create(parent,28,new[]{"plant","dragon","machine"}[i],
                    new[]{"nature","dark","fire"}[i]);
                var center=new Vector3(30+i*5,0,0);
                model.transform.localPosition=center;
                foreach(Transform child in model.transform)
                    if(child!=model.Figure) child.gameObject.SetActive(false);
                view.orthographicSize=.84f; view.aspect=1;
                view.transform.position=center+new Vector3(0,model.Height*.50f,-4);
                foreach(int angle in new[]{0,35,90})
                {
                    model.transform.localRotation=Quaternion.Euler(0,angle,0);
                    Capture(view,Path.Combine(output,model.name+"-"+angle+".png"),520,520);
                }
            }
        }

        private static void Capture(Camera view,string path,int width,int height)
        {
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var previous=RenderTexture.active;
            var frame=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(view,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                RenderTexture.active=rt;
                frame.ReadPixels(new Rect(0,0,width,height),0,0); frame.Apply();
                var pixels=frame.GetPixels32();
                Require(pixels.Distinct().Take(100).Count()==100 && pixels.Count(c=>c.r>230 && c.g<30 && c.b>230)<100,
                    "Empty frame or missing shader: "+path);
                File.WriteAllBytes(path,frame.EncodeToPNG());
            }
            finally { RenderTexture.active=previous; RenderTexture.ReleaseTemporary(rt); Object.Destroy(frame); }
        }
    }
}
#endif
