#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NoteBuddy.UnityGame
{
    public static class DungeonFieldChecks
    {
        private const string Pending="NoteBuddy.DungeonFieldChecks";
        private const string Recipe="{\"gait\":\"biped\",\"parts\":[{\"name\":\"Body\",\"joint\":\"body\",\"shape\":\"oval\",\"color\":\"#7895BB\",\"p\":[0,0.5,0],\"s\":[0.7,1,0.7]}],\"designSource\":\"modular-v1\",\"modular\":{\"baseBody\":\"ChibiBiped\",\"headPart\":\"BabyHorns\",\"backPart\":\"BackSpines\",\"tailPart\":\"DragonTail\",\"primaryColor\":\"#7895BB\",\"accentColor\":\"#F4D089\",\"marking\":\"BellyPatch\",\"sourceSpecies\":\"dragon\",\"sourceElement\":\"wind\"}}";
        private static readonly string[] Regions={"hellgate","icekingdom","dreamforest","sunkenpalace",
            "clockworkcity","forestruins","abandonedlab","dragonnest"};
        [Serializable] private sealed class Batch { public Scenario[] cases=Array.Empty<Scenario>(); }
        [Serializable] private sealed class Scenario
        {
            public DungeonField start=null, expected=null;
            public int[] inputs=Array.Empty<int>();
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetBool(Pending,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.update+=Check;

        private static int tests, ticks, finished;

        private static void Check()
        {
            if (!SessionState.GetBool(Pending,false) || !Application.isPlaying || Time.frameCount<2) return;
            try
            {
                if (finished==0)
                {
                    CompareEngine();
                    string output=Environment.GetEnvironmentVariable("NOTEBUDDY_FIELD_CAPTURES");
                    if (!string.IsNullOrEmpty(output)) Directory.CreateDirectory(output);
                    foreach (var id in Regions)
                    {
                        Scene(id,false,output);
                        Scene(id,true,output);
                    }
                    finished=Time.frameCount;
                    return;
                }
                if (Time.frameCount<=finished+1) return;
                SessionState.EraseBool(Pending);
                Require(!Resources.FindObjectsOfTypeAll<DungeonAutoExplorer>().Any(t=>t.gameObject.scene.IsValid()),"Explorer left in scene");
                Require(!Resources.FindObjectsOfTypeAll<DungeonEnemyActor>().Any(t=>t.gameObject.scene.IsValid()),"Enemy left in scene");
                Require(!Resources.FindObjectsOfTypeAll<Mesh>().Any(m=>m.name=="Inlaid floor" || m.name=="Danger"),"Unreleased field mesh");
                Debug.Log($"Dungeon field checks passed: 16 fields, {tests} input batches / {ticks} matching ticks, movement, skill, camera, pause and cleanup.");
                EditorApplication.Exit(0);
            }
            catch(Exception error)
            {
                SessionState.EraseBool(Pending);
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void Require(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException(detail);
        }

        private static void CompareEngine()
        {
            string path=Environment.GetEnvironmentVariable("NOTEBUDDY_FIELD_ORACLE");
            if (!string.IsNullOrEmpty(path))
            {
                var batch=JsonUtility.FromJson<Batch>(File.ReadAllText(path));
                Require(batch.cases.Length>100,"Missing shared field scenarios");
                foreach (var test in batch.cases)
                {
                    ++tests;
                    foreach (int input in test.inputs) { test.start.Step(input); ++ticks; }
                    string actual=JsonUtility.ToJson(test.start), expected=JsonUtility.ToJson(test.expected);
                    Require(actual==expected,$"Prediction mismatch in batch {tests}\n{actual}\n{expected}");
                }
            }
            var tape=new DungeonInputTape();
            for(int i=0;i<12;++i) tape.Append(DungeonField.Up);
            for(int i=0;i<7;++i) tape.Append(DungeonField.Attack);
            Require(tape.Encode()=="020b0406","Input wire encoding");
            tape.Clear();
            for(int i=0;i<2400;++i) tape.Append(1023);
            Require(tape.Full && tape.Encode().Length==152,"Checkpoint bound");
        }

        private static DungeonField.Foe Enemy(int x,int z,int role) =>
            new DungeonField.Foe{x=x,z=z,hp=900,maximum=900,aimX=x,aimZ=z,role=role};

        private static void Scene(string id,bool boss,string output)
        {
            var root=new GameObject("Field check");
            var explorer=root.AddComponent<DungeonAutoExplorer>();
            var f=new DungeonField{version=1,boss=boss,hp=1200,maximum=1200,hit=85,harm=80,z=-565,
                blocks=new[]{new DungeonField.Point{x=446,z=-328},new DungeonField.Point{x=-463,z=312}},
                foes=boss ? new[]{Enemy(0,228,2)} : new[]{Enemy(-288,-55,0),Enemy(333,144,1)}};
            var ex=new ExpeditionState {choiceId="abc",field=f,bossElement="water",eventName="fork"};
            try
            {
                explorer.Open(Recipe,"dragon",1,"wind",id,3,"field",boss?2:0,null,ex);
                var cam=explorer.FieldCamera;
                var start=cam.transform.position;
                explorer.SetFieldKeys(DungeonField.Up,0);
                for (int i=0;i<24;++i) explorer.Advance(.05f);
                Require(explorer.Field.z==-37 && f.z==-565 && explorer.Tape.Length==24,"Movement or snapshot alias");
                Require((cam.transform.position-start).sqrMagnitude>1f,"Camera did not follow");
                explorer.PauseField(true);
                explorer.Advance(.12f);
                Require(explorer.Field.tick==24,"Simulation ran while paused");
                explorer.PauseField(false);
                explorer.SetFieldKeys(0,DungeonField.Pulse);
                explorer.Advance(.05f);
                Require(explorer.Field.pulse==64 && explorer.Field.foes[0].hp==688,"Area attack did not hit");
                explorer.Advance(.05f);
                if (!string.IsNullOrEmpty(output)) Capture(cam,Path.Combine(output,id+(boss?"-boss":"-hunt")+".png"));
                Require(explorer.Field.foes.All(e=>e.hp>0) && !explorer.Field.Open,"Gate opened too early");
            }
            finally
            {
                root.SetActive(false);
                Require(!explorer.Direct && explorer.Field==null && explorer.Tape.Length==0,"Lingering direct scene");
                UnityEngine.Object.Destroy(root);
            }
        }

        private static void Capture(Camera camera,string path)
        {
            const int w=1280,h=800;
            var dest=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var old=RenderTexture.active;
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                camera.aspect=(float)w/h;
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=dest});
                RenderTexture.active=dest;
                image.ReadPixels(new Rect(0,0,w,h),0,0); image.Apply();
                var pixels=image.GetPixels32();
                Require(pixels.Distinct().Take(90).Count()==90 && !pixels.Any(c=>c.r>240 && c.g<15 && c.b>240),"Render failed "+path);
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(dest);
                UnityEngine.Object.Destroy(image);
            }
        }
    }
}
#endif
