using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed partial class RecipeBuddy
    {
        private readonly Dictionary<string,List<Transform>> modulePieces = new Dictionary<string,List<Transform>>();

        private Transform Sculpt(int layer, string name, string bone, Color color, Mesh mesh, Vector3 center,
                                 bool vertexPaint = false)
        {
            return BuildPart(new RecipePiece { Name=name, Bone=bone, Shape="sculpt", Color=color, Geometry=mesh,
                VertexPaint=vertexPaint, Position=center, Size=Vector3.one, Rotation=Quaternion.identity },layer);
        }

        private void BuildModular(int layer)
        {
            var skin = Sculpt(layer, modular.BodyId, "body", modular.Primary, modular.Skin(), Vector3.zero);
            // Keep the skin's surface pattern independent of other pieces with the same pigment.
            var material = new Material(skin.GetComponent<MeshRenderer>().sharedMaterial);
            owned.Add(material);
            material.SetColor("_CoatAccent", modular.MarkColor);
            var fit = modular.Fit;
            if (fit.Strength > 0)
            {
                var coat = fit.Coat();
                owned.Add(coat);
                material.SetTexture("_ReferenceField",coat);
                material.SetVector("_ReferenceFit",new Vector4(fit.Strength,fit.EyeLine,
                    modular.HeightFraction(modular.EyeY),fit.Ink ? 2f : fit.Portrait ? 1f : 0f));
            }
            material.SetFloat("_ReferenceCoat", modular.HasLikeness ? 1f : 0f);
            material.SetFloat("_CoiledCoat", modular.Posture == "UprightCoil" ? 1f : 0f);
            material.SetFloat("_CoatPattern", System.Array.IndexOf(
                new[]{"Plain","BellyPatch","Blaze","Stripes","Spots","Mask"}, modular.Marking));
            if (modular.HasLikeness ? modular.Face == "ShortMuzzle" : modular.BodyId == "QuadrupedCute")
                material.SetFloat("_MuzzleHeight",modular.HeightFraction(modular.EyeY-.103f));
            skin.GetComponent<MeshRenderer>().sharedMaterial = material;
            foreach (var limb in modular.Body["limbs"])
            {
                if (modular.Posture == "UprightCoil")
                {
                    BuildCoiledLimb(layer,limb);
                    continue;
                }
                bool paw = ((string)limb["joint"]).StartsWith("leg");
                var size = ModularBuddyCatalog.Point(limb["s"]);
                if (paw) size.y *= fit.Legs;
                BabyPart(layer, (string)limb["name"], (string)limb["joint"], paw ? fit.Paws : modular.Primary,
                    modular.LimbCenter(limb), size, paw ? "Chibi paw" : "Chibi egg");
            }
            BuildCatalogFace(layer);
            if (modular.HasLikeness) BuildReferenceFeatures(layer);
            BuildModules(layer);
        }

        private void BuildCatalogFace(int layer)
        {
            bool observed = modular.HasLikeness;
            var iris = observed ? modular.Iris : Color.Lerp(modular.Accent, Ink, .48f);
            bool taperedEyes = modular.Face == "ShortMuzzle" || modular.Face == "LongMuzzle";
            var rose = Color.Lerp(new Color32(246,146,156,255), modular.Primary,.14f);
            foreach (int side in new[]{-1,1})
            {
                bool fitted = modular.Fit.Field != null;
                float azimuth = side * (fitted ? 27f : observed ? 32f : 24f) * modular.Fit.Spacing;
                if (modular.Fit.Field != null) iris = side < 0 ? modular.Fit.Left : modular.Fit.Right;
                var outward = modular.Outward(azimuth,modular.EyeY);
                var level = new Vector3(outward.x,0,outward.z).normalized;
                var normal = Quaternion.LookRotation(-Vector3.RotateTowards(level,outward,.19f,0f),Vector3.up);
                var center = modular.Surface(azimuth,modular.EyeY);
                string label = side < 0 ? "Eye L " : "Eye R ";
                if (observed)
                {
                    float eyeWidth = (fitted ? 12.4f / modular.Fit.Head : taperedEyes ? 16.5f : 13.5f)*modular.Fit.Eyes;
                    float eyeHeight = (fitted ? .098f : taperedEyes ? .075f : .091f)*modular.Fit.Eyes;
                    void PaintEye(string part, Color paint, float shift, float dy, float w, float h, float depth)
                    {
                        float a=azimuth+shift, y=modular.EyeY+dy;
                        Sculpt(layer,label+part,"body",paint,modular.EyePatch(a,y,w*eyeWidth,h*eyeHeight,depth,.003f),
                            modular.Surface(a,y));
                    }
                    PaintEye("rim",Ink,0,0,1.04f,1.09f,.005f);
                    PaintEye("sclera",Pearl,0,-.002f,.95f,.95f,.011f);
                    PaintEye("iris",iris,-side*1.4f,-.001f,.78f,.91f,.017f);
                    PaintEye("pupil",Ink,-side*1.7f,0,.34f,.76f,.023f);
                    PaintEye("catchlight",Color.white,-3.6f,.028f,.205f,.23f,.029f);
                    PaintEye("spark",Pearl,2.8f,-.027f,.087f,.094f,.03f);
                }
                else
                {
                    void Eye(string part, Color color, float x,float y,float z,float w,float h,float d)
                    {
                        var piece=BabyPart(layer,label+part,"body",color,center+normal*new Vector3(x,y,z*.57f),
                            new Vector3(w,h,d*.76f));
                        piece.localRotation=normal;
                    }
                    Eye("rim",Ink,0,0,-.009f,.167f,.202f,.067f);
                    Eye("sclera",Pearl,0,0,-.031f,.148f,.182f,.047f);
                    Eye("iris",iris,-side*.006f,-.003f,-.051f,.121f,.155f,.031f);
                    Eye("pupil",Ink,-side*.008f,.008f,-.065f,.083f,.107f,.021f);
                    Eye("catchlight",Color.white,-.026f,.047f,-.077f,.044f,.046f,.013f);
                    Eye("spark",Pearl,.027f,-.035f,-.073f,.018f,.02f,.009f);
                }
                if (!observed || modular.Face == "Soft") BabyPart(layer,"Blush "+side,"body",rose,modular.Surface(side*41f,modular.EyeY-.081f),
                    new Vector3(.117f,.047f,.037f),yaw:-side*34f);
            }
            bool muzzle = observed ? modular.Face == "ShortMuzzle" : modular.BodyId == "QuadrupedCute";
            if (muzzle)
            {
                var nose = modular.Surface(0,modular.EyeY-.078f);
                BabyPart(layer,"Velvet nose","body",Color.Lerp(Ink,rose,.23f),nose+Vector3.back*.009f,
                    new Vector3(.092f,.052f,.039f),"Chibi cheek");
                foreach (int side in new[]{-1,1})
                    for (int k=0;k<2;k++)
                        BabyPart(layer,"Muzzle freckle","body",Color.Lerp(modular.Primary,Ink,.30f),
                            modular.Surface(side*(13f+5f*k),modular.EyeY-.11f+.011f*k),
                            new Vector3(.018f,.016f,.017f));
            }
            var mouth = modular.Surface(0,modular.EyeY-(muzzle?.139f:.105f)) + Vector3.back*.005f;
            var smile = new[]{new Vector3(-.047f,.009f,0),new Vector3(-.018f,-.008f,-.003f),
                new Vector3(.013f,-.009f,-.003f),new Vector3(.045f,.01f,0)};
            Sculpt(layer,"Smile","body",Ink,BuddyGeometry.Stroke(smile,.008f,24,true),mouth);
            // A small interchangeable enamel badge makes the element visible without recoloring the coat.
            float y = modular.EyeY*(modular.Fit.Ink ? .34f : .51f);
            var facing = modular.Outward(0,y);
            var centerBadge = modular.Surface(0,y) + facing*.014f;
            var badgeShape = ModularOrnaments.ElementBadge(elementKey);
            var badge = Sculpt(layer,"Element "+elementKey,"body",ElementTint(elementKey),badgeShape,centerBadge);
            badge.localRotation = Quaternion.LookRotation(-facing,Vector3.up);
        }

        private void BuildCoiledLimb(int layer, Newtonsoft.Json.Linq.JToken limb)
        {
            string joint=(string)limb["joint"];
            float side=Mathf.Sign(ModularBuddyCatalog.Point(limb["p"]).x);
            var root=modular.LimbCenter(limb)-new Vector3(side*.074f,-.08f,-.03f);
            var wrist=new Vector3(side*.19f,-.069f,-.065f);
            var path=new[]{Vector3.zero,new Vector3(side*.092f,-.066f,.015f),wrist,
                wrist+new Vector3(side*.039f,-.042f,-.031f)};
            var mesh=BuddyGeometry.Stroke(path,.06f,24,true,new[]{.068f,.052f,.038f,.045f});
            Sculpt(layer,(string)limb["name"],joint,modular.Primary,mesh,root);
            for (int i=0;i<3;i++)
            {
                var palm=root+path[3];
                float spread=(i-1)*.033f;
                var end=new Vector3(side*(.053f+spread*.5f),-.043f,-.081f+spread);
                var toe=new[]{Vector3.zero,end*.58f+Vector3.up*.007f,end};
                Sculpt(layer,"Digit "+i,joint,Color.Lerp(modular.Primary,modular.Accent,.40f),
                    BuddyGeometry.Stroke(toe,.017f,12,true,new[]{.021f,.014f,.002f}),palm);
            }
        }

        private void BuildReferenceFeatures(int layer)
        {
            float eye = modular.EyeY;
            foreach (int side in new[]{-1,1})
            {
                if (modular.Face == "LongMuzzle")
                {
                    var nose = modular.Surface(side*14f, eye-.092f);
                    var warm = Color.Lerp(modular.Primary,modular.Accent,.43f);
                    BabyPart(layer,"Nose bridge","body",warm,nose,new Vector3(.066f,.038f,.036f),yaw:-side*19f);
                    BabyPart(layer,"Nostril","body",Ink,nose+Vector3.back*.018f,new Vector3(.030f,.017f,.014f),yaw:-side*19f);
                    var brow = new[]{modular.Surface(side*15f,eye+.083f), modular.Surface(side*28f,eye+.118f),
                        modular.Surface(side*45f,eye+.123f),modular.Surface(side*63f,eye+.105f)};
                    Sculpt(layer,"Brow ridge "+side,"body",warm,
                        BuddyGeometry.Stroke(brow,.020f,20,true,new[]{.008f,.025f,.023f,.004f}),Vector3.zero);
                    var jaw = new[]{modular.Surface(side*5f,eye-.157f),modular.Surface(side*19f,eye-.167f),
                        modular.Surface(side*32f,eye-.158f),modular.Surface(side*46f,eye-.13f)};
                    Sculpt(layer,"Lip line "+side,"body",Ink,
                        BuddyGeometry.Stroke(jaw,.008f,16,true,new[]{.003f,.009f,.009f,.003f}),Vector3.zero);
                }
                if (modular.Fringe != "None")
                {
                    bool flowing = modular.Fringe == "Flowing";
                    for (int lockIndex=0;lockIndex<(flowing?4:2);lockIndex++)
                    {
                        float t=lockIndex/3f;
                        var root=modular.Surface(side*(71f+lockIndex*13f),eye+.08f-.16f*t);
                        var span=new Vector3(side*(flowing?.29f:.13f),flowing?.16f:.10f,flowing?.29f:.12f);
                        var path=new[]{Vector3.zero,
                            new Vector3(span.x*.42f,.065f,span.z*.19f),
                            new Vector3(span.x*.82f,.075f-.085f*t,span.z*.62f),
                            new Vector3(span.x,span.y*(.86f-2.1f*t),span.z*(1f+t*.38f))};
                        var lockMesh=BuddyGeometry.Stroke(path,.075f,24,true,new[]{.064f,.083f,.048f,.004f});
                        var tone=Color.Lerp(modular.Detail, modular.Primary,.14f*(lockIndex%2));
                        Sculpt(layer,"Cheek fringe "+side+" "+lockIndex,"body",tone,lockMesh,root);
                        if (flowing && lockIndex>0)
                        {
                            var lower=modular.Surface(side*(43f+lockIndex*10f),eye-.12f);
                            var tip=new Vector3(side*(.045f+.044f*lockIndex),-.13f-.048f*lockIndex,.065f*lockIndex);
                            var strand=new[]{Vector3.zero,Vector3.Lerp(Vector3.zero,tip,.45f)+Vector3.back*.032f,tip};
                            Sculpt(layer,"Lower fringe "+side+" "+lockIndex,"body",modular.Accent,
                                BuddyGeometry.Stroke(strand,.03f,18,true,new[]{.035f,.027f,.002f}),lower);
                        }
                    }
                }
                if (modular.Whiskers != "None")
                {
                    bool flowing = modular.Whiskers=="Trailing" && modular.Face=="LongMuzzle";
                    var tone=flowing ? modular.Accent : Color.Lerp(modular.Detail,Pearl,.46f);
                    for (int k=0;k<(flowing?1:3);k++)
                    {
                        float rise=(1-k)*.055f;
                        var root=modular.Surface(side*(flowing?19f:26f),eye-.105f+k*.011f);
                        float reach=flowing?.48f:modular.Whiskers=="Fine"?.19f:.29f;
                        var path=new[]{Vector3.zero,new Vector3(side*reach*.37f,.03f+rise*.4f,-.026f),
                            new Vector3(side*reach*.73f,flowing?.09f:rise+.015f,-.035f),
                            new Vector3(side*reach,flowing?-.044f:rise-.002f,-.006f)};
                        Sculpt(layer,"Whisker "+side+" "+k,"body",tone,
                            BuddyGeometry.Stroke(path,.01f,16,true,new[]{flowing?.021f:.009f,flowing?.015f:.007f,.008f,.002f}),root);
                    }
                }
            }
            if (modular.Face == "Beak")
            {
                var basePoint = modular.Surface(0,eye-.075f);
                BabyPart(layer,"Beak","body",modular.Detail,basePoint + Vector3.back*.058f,
                    new Vector3(.15f,.17f,.125f),"Chibi petal",pitch:-80f);
            }
        }

        private void BuildModules(int layer)
        {
            foreach (string slot in new[]{"head","back","tail"})
            {
                var id = slot == "head" ? modular.Head : slot == "back" ? modular.Back : modular.Tail;
                string bone = slot == "tail" ? "tail" : "body";
                Vector3 anchor = modular.Socket(slot);
                var group = new List<Transform>();
                modulePieces[slot] = group;
                if (id == "Headset")
                {
                    foreach (int side in new[]{-1,1})
                    {
                        var ear = modular.Surface(90*side,modular.EyeY);
                        for (int i=0;i<3;i++)
                        {
                            float rim = .33f-i*.065f;
                            group.Add(BabyPart(layer,"Headset disc "+side+" "+i,bone,
                                i==1 ? modular.Accent : i==0 ? Ink : modular.Primary,
                                ear+Vector3.right*side*(.012f+.036f*i),new Vector3(.105f,rim,rim)));
                        }
                        for (int i=-1;i<=1;i++)
                            group.Add(BabyPart(layer,"Headset grille "+side+" "+i,bone,modular.Accent,
                                ear+new Vector3(side*.133f,0,i*.041f),new Vector3(.018f,.094f,.018f)));
                    }
                    continue;
                }
                if (id == "BackSpines" && modular.Posture == "UprightCoil")
                {
                    for (int i=0;i<9;i++)
                    {
                        float y=Mathf.Lerp(.33f,1.11f,i/8f);
                        var root=modular.Surface(166f,y);
                        float direction = Mathf.Sign(modular.Surface(180f,y+.025f).x-root.x);
                        var path=new[]{Vector3.zero,new Vector3(direction*.035f,.028f,.045f),
                            new Vector3(direction*.09f,.069f,.085f),new Vector3(direction*.12f,.11f,.102f)};
                        var mesh=BuddyGeometry.Stroke(path,.046f,20,true,new[]{.042f,.047f,.027f,.002f});
                        group.Add(Sculpt(layer,id+" dorsal "+i,bone,modular.Detail,mesh,root));
                        if (modular.Fringe == "Flowing" && i%3 == 1)
                        {
                            var rootSide=modular.Surface(direction*82f,y);
                            var ribbon=new[]{Vector3.zero,new Vector3(direction*.12f,.032f,.035f),
                                new Vector3(direction*.21f,-.018f,.09f),new Vector3(direction*.30f,-.15f,.16f),
                                new Vector3(direction*.37f,-.17f,.19f)};
                            var plume=BuddyGeometry.Stroke(ribbon,.052f,24,true,new[]{.040f,.055f,.036f,.015f,.003f});
                            group.Add(Sculpt(layer,id+" lateral plume "+i,bone,modular.Detail,plume,rootSide));
                        }
                    }
                    continue;
                }
                if (id == "DragonTail" && modular.Posture == "UprightCoil")
                {
                    var path=new[]{new Vector3(0,0,-.10f),new Vector3(.08f,-.075f,.08f),
                        new Vector3(.38f,-.116f,.16f),new Vector3(.65f,-.086f,.12f),
                        new Vector3(.77f,.014f,.02f),new Vector3(.82f,.105f,-.09f)};
                    var mesh=BuddyGeometry.Stroke(path,.116f,32,true,new[]{.116f,.11f,.084f,.049f,.025f,.004f});
                    group.Add(Sculpt(layer,id+" sweep",bone,modular.Primary,mesh,anchor));
                    continue;
                }
                var tint = slot == "head" && id.EndsWith("Ears") ? modular.Fit.EarTint : modular.Primary;
                foreach (var part in ModularOrnaments.Pieces(id,tint,modular.Accent))
                {
                    Transform obj;
                    if (part.Mesh)
                        obj = Sculpt(layer, id+" "+part.Name, bone, part.Color, part.Mesh, anchor+part.Center,part.VertexPaint);
                    else
                        obj = BabyPart(layer, id+" "+part.Name, bone, part.Color, anchor+part.Center,
                            part.Size, part.Shape, part.Roll, part.Yaw, part.Pitch);
                    if (modular.Fit.Field != null)
                    {
                        var scale = slot == "head" ? new Vector3(modular.Fit.Head,modular.Fit.Ears,1) :
                            slot == "tail" ? new Vector3(modular.Fit.Tail,1,modular.Fit.Tail) :
                            new Vector3(modular.Fit.Width,1,1);
                        obj.localPosition = anchor + Vector3.Scale(obj.localPosition-anchor,scale);
                        obj.localScale = Vector3.Scale(obj.localScale,scale);
                    }
                    group.Add(obj);
                }
            }
        }

        private void BindModuleSockets()
        {
            foreach (var entry in modulePieces)
            {
                var parent = entry.Key == "tail" && joints.TryGetValue("tail",out var tail) ? tail : joints["body"];
                var socket = new GameObject("Module socket " + entry.Key).transform;
                socket.SetParent(parent.Bone,false);
                socket.position = motion.TransformPoint(modular.Socket(entry.Key));
                foreach (Transform piece in entry.Value) piece.SetParent(socket,true);
            }
        }
    }
}
