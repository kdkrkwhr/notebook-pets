#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NoteBuddy.UnityGame
{
    public static class ModularFigurineChecks
    {
        private const string Key="NoteBuddy.ModularChecks";
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode required.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Subscribe() => EditorApplication.update += Check;

        private static void Check()
        {
            if (!SessionState.GetBool(Key,false) || !Application.isPlaying || Time.frameCount<2) return;
            SessionState.EraseBool(Key);
            try
            {
                var folder=Environment.GetEnvironmentVariable("NOTEBUDDY_CATALOG_CHECKS");
                var library=JObject.Parse(Resources.Load<TextAsset>("ModularBuddyCatalog").text);
                var paths=Directory.GetFiles(folder,"*.json").OrderBy(x=>x).ToArray();
                if (paths.Length<4) throw new InvalidDataException("Expected four body fixtures.");
                var covered=new System.Collections.Generic.HashSet<string>();
                using (var studio=new GrowthTurntable())
                {
                    foreach (var path in paths)
                    {
                        var row=JObject.Parse(File.ReadAllText(path));
                        string json=(string)row["recipeJson"], species=(string)row["species"], element=(string)row["element"];
                        var doc=JObject.Parse(json);
                        var design=(JObject)doc["modular"];
                        string body=(string)design["baseBody"];
                        if (covered.Add(body))
                        {
                            CheckReferencePostures(design, species);
                            // Exercise every socket option on this body, with no provider or foreground window.
                            foreach (string slot in new[]{"headPart","backPart","tailPart"})
                            {
                                var original=design[slot];
                                foreach (var id in library[slot])
                                {
                                    design[slot]=(string)id;
                                    VerifyBuddy(doc.ToString(),species,element,body,slot,(string)id);
                                }
                                design[slot]=original;
                            }
                        }
                        VerifyBuddy(json,species,element,body,"headPart",(string)design["headPart"]);
                        foreach (var preset in ((JObject)library["presets"]).Properties())
                        {
                            if (preset.Name==species) continue;
                            VerifyBuddy(json,preset.Name,"fire",(string)preset.Value[0],"headPart",(string)preset.Value[1]);
                        }
                        foreach (string badge in new[]{"earth","fire","water","wind","light","dark","thunder","nature"})
                            VerifyBuddy(json,species,badge,body,"headPart",(string)design["headPart"]);
                        foreach (int yaw in new[]{0,65,160})
                        {
                            var frame=studio.Render(json,species,1,element,yaw);
                            Save(frame,Path.Combine(folder,Path.GetFileNameWithoutExtension(path)+"-"+yaw+".png"));
                        }
                        studio.Render(json,species,2,element,45);
                    }
                }
                if (covered.Count!=4) throw new InvalidDataException("Incomplete body coverage.");
                Debug.Log("Modular figurines passed: four bodies, all socket IDs, nine species, element swaps and growth.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }

        private static void CheckReferencePostures(JObject design, string species)
        {
            var copy = (JObject)design.DeepClone();
            var profile = new JObject { ["face"]="Soft", ["fringe"]="None", ["whiskers"]="None",
                ["irisColor"]="#596467", ["detailColor"]="#7C5640", ["markColor"]="#554433" };
            copy["likeness"] = profile;
            profile["posture"] = "Compact";
            var compact = new ModularBuddyCatalog(copy,species);
            profile["posture"] = "LowSlung";
            var low = new ModularBuddyCatalog(copy,species);
            if (low.Surface(0,low.EyeY).z >= compact.Surface(0,compact.EyeY).z)
                throw new InvalidDataException("Low torso lost its depth.");
            profile["posture"] = "UprightCoil";
            var coil = new ModularBuddyCatalog(copy,species);
            if (coil.Surface(0,.65f).x - coil.Surface(0,.26f).x < .55f ||
                Mathf.Abs(coil.Surface(90,.51f).y-coil.Surface(-90,.51f).y) < .18f)
                throw new InvalidDataException("Coil lost its lateral bends or banked cross-section.");
        }

        private static void VerifyBuddy(string json,string species,string element,string body,string slot,string id)
        {
            var model=RecipeBuddy.Spawn(null,json,species,0,false,1,element);
            try
            {
                var parts=model.GetComponentsInChildren<Transform>();
                var shell=parts.Single(t=>t.name==body);
                var mesh=shell.GetComponent<MeshFilter>().sharedMesh;
                var shape=mesh.bounds;
                if (mesh.vertexCount<2000 || shape.size.y<.6f || shape.size.y>2f ||
                    mesh.normals.Any(n=>n.sqrMagnitude<.95f))
                    throw new InvalidDataException("Unexpected body silhouette "+body);
                var sockets=parts.Where(t=>t.name.StartsWith("Module socket ")).ToArray();
                var selected=sockets.Single(t=>t.name=="Module socket "+slot.Replace("Part",""));
                foreach (var socket in sockets.Where(t=>!t.name.EndsWith("head")))
                {
                    var anchor=shell.InverseTransformPoint(socket.position);
                    float rear=mesh.vertices.Where(v=>Mathf.Abs(v.y-anchor.y)<.022f).Max(v=>v.z);
                    if (Mathf.Abs(anchor.z-rear)>.13f)
                        throw new InvalidDataException(body+" buries "+socket.name+" inside the body.");
                }
                if (sockets.Length!=3 || (id=="None" ? selected.childCount!=0 :
                    selected.childCount==0 || !selected.GetChild(0).name.StartsWith(id+" ")))
                    throw new InvalidDataException("Socket mismatch "+slot+"/"+id);
                if (!parts.Any(t=>t.name=="Eye L sclera") || !parts.Any(t=>t.name=="Eye R catchlight") ||
                    !parts.Any(t=>t.name=="Element "+element) ||
                    !model.Matches(json,species,1,element) || model.Matches(json,species,1,element=="fire"?"wind":"fire"))
                    throw new InvalidDataException("Face, element or preview cache mismatch.");
                model.Pose(.016f,Vector3.forward);
            }
            finally { Object.DestroyImmediate(model.gameObject); }
        }

        private static void Save(Texture texture,string path)
        {
            var temp=RenderTexture.GetTemporary(400,400,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var previous=RenderTexture.active;
            var frame=new Texture2D(400,400,TextureFormat.RGBA32,false);
            try
            {
                Graphics.Blit(texture,temp); RenderTexture.active=temp;
                frame.ReadPixels(new Rect(0,0,400,400),0,0); frame.Apply();
                if (frame.GetPixels32().Count(p=>p.a>240)<2000) throw new InvalidDataException("Empty preview.");
                File.WriteAllBytes(path,frame.EncodeToPNG());
            }
            finally { RenderTexture.active=previous; RenderTexture.ReleaseTemporary(temp); Object.DestroyImmediate(frame); }
        }
    }
}
#endif
