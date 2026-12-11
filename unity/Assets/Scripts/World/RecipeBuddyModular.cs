using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed partial class RecipeBuddy
    {
        private readonly Dictionary<string,List<Transform>> modulePieces = new Dictionary<string,List<Transform>>();

        private Transform Sculpt(int layer, string name, string bone, Color color, Mesh mesh, Vector3 center)
        {
            return BuildPart(new RecipePiece { Name=name, Bone=bone, Shape="sculpt", Color=color, Geometry=mesh,
                Position=center, Size=Vector3.one, Rotation=Quaternion.identity },layer);
        }

        private void BuildModular(int layer)
        {
            var skin = Sculpt(layer, modular.BodyId, "body", modular.Primary, modular.Skin(), Vector3.zero);
            // Keep the skin's surface pattern independent of other pieces with the same pigment.
            var material = new Material(skin.GetComponent<MeshRenderer>().sharedMaterial);
            owned.Add(material);
            material.SetColor("_CoatAccent", modular.Accent);
            material.SetFloat("_CoatPattern", System.Array.IndexOf(
                new[]{"Plain","BellyPatch","Blaze","Stripes","Spots","Mask"}, modular.Marking));
            if (modular.BodyId == "QuadrupedCute")
                material.SetFloat("_MuzzleHeight",modular.HeightFraction(modular.EyeY-.103f));
            skin.GetComponent<MeshRenderer>().sharedMaterial = material;
            foreach (var limb in modular.Body["limbs"])
                BabyPart(layer, (string)limb["name"], (string)limb["joint"], modular.Primary,
                    ModularBuddyCatalog.Point(limb["p"]), ModularBuddyCatalog.Point(limb["s"]), ((string)limb["joint"]).StartsWith("leg") ? "Chibi paw" : "Chibi egg");
            BuildCatalogFace(layer);
            BuildModules(layer);
        }

        private void BuildCatalogFace(int layer)
        {
            var iris = Color.Lerp(modular.Accent, Ink, .48f);
            var rose = Color.Lerp(new Color32(246,146,156,255), modular.Primary,.14f);
            foreach (int side in new[]{-1,1})
            {
                var outward = modular.Outward(side*24f,modular.EyeY);
                var level = new Vector3(outward.x,0,outward.z).normalized;
                var normal = Quaternion.LookRotation(-Vector3.RotateTowards(level,outward,.19f,0f),Vector3.up);
                var center = modular.Surface(side*24f,modular.EyeY);
                string label = side < 0 ? "Eye L " : "Eye R ";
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
                BabyPart(layer,"Blush "+side,"body",rose,modular.Surface(side*41f,modular.EyeY-.081f),
                    new Vector3(.117f,.047f,.037f),yaw:-side*34f);
            }
            bool muzzle = modular.BodyId == "QuadrupedCute";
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
            float y = modular.EyeY*.51f;
            var facing = modular.Outward(0,y);
            var centerBadge = modular.Surface(0,y) + facing*.014f;
            var badgeShape = ModularOrnaments.ElementBadge(elementKey);
            var badge = Sculpt(layer,"Element "+elementKey,"body",ElementTint(elementKey),badgeShape,centerBadge);
            badge.localRotation = Quaternion.LookRotation(-facing,Vector3.up);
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
                foreach (var part in ModularOrnaments.Pieces(id,modular.Primary,modular.Accent))
                {
                    Transform obj;
                    if (part.Mesh)
                        obj = Sculpt(layer, id+" "+part.Name, bone, part.Color, part.Mesh, anchor+part.Center);
                    else
                        obj = BabyPart(layer, id+" "+part.Name, bone, part.Color, anchor+part.Center,
                            part.Size, part.Shape, part.Roll, part.Yaw, part.Pitch);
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
