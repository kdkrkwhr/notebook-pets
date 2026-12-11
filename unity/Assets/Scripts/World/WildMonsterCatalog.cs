using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    internal enum WildForm { WildSlime, WildSprout, WildBirb, WildPebble, WildCritter, WildWisp }

    // Wild figures use their own silhouettes. Element enamel and airborne motes use the same
    // eight shaped badges and paints as the companion's modular figurine.
    internal sealed class WildMonsterCatalog : MonoBehaviour
    {
        internal static WildForm FormFor(string species)
        {
            switch (species)
            {
                case "monster": return WildForm.WildSlime;
                case "plant": return WildForm.WildSprout;
                case "bird": return WildForm.WildBirb;
                case "machine": case "reptile": return WildForm.WildPebble;
                case "mammal": case "dragon": return WildForm.WildCritter;
                case "ghost": case "fairy": return WildForm.WildWisp;
                default: throw new ArgumentOutOfRangeException(nameof(species), species, "Unknown wild species");
            }
        }

        internal static string NameOf(WildForm form)
        {
            switch (form)
            {
                case WildForm.WildSlime: return GameLanguage.Text("말랑슬라임", "Slime");
                case WildForm.WildSprout: return GameLanguage.Text("잎새싹", "Sprout");
                case WildForm.WildBirb: return GameLanguage.Text("종달새", "Birb");
                case WildForm.WildPebble: return GameLanguage.Text("조약돌이", "Pebble");
                case WildForm.WildCritter: return GameLanguage.Text("꼬리동이", "Critter");
                default: return GameLanguage.Text("도깨비불", "Wisp");
            }
        }

        private static readonly Color Ink = new Color32(48, 45, 57, 255);
        private static readonly Color Cream = new Color32(255, 236, 192, 255);
        private readonly Transform[] motes = new Transform[5];
        private Mesh bodyMesh, badgeMesh;
        private Material bodyPaint, enamel;
        internal float Height { get; private set; }
        internal Transform Figure { get; private set; }
        internal string Element { get; private set; }
        internal WildForm Form { get; private set; }

        internal static WildMonsterCatalog Create(Transform parent, int layer, string species, string element)
        {
            var form = FormFor(species);
            var root = new GameObject(form.ToString()) { layer = layer };
            root.transform.SetParent(parent, false);
            var model = root.AddComponent<WildMonsterCatalog>();
            model.Form = form;
            model.Element = element;
            model.Build();
            return model;
        }

        private Transform Display(string label, Mesh mesh, Material paint, Transform parent)
        {
            var obj = new GameObject(label) { layer = gameObject.layer };
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x,y,z);

        // Closed latitude rings give the curved body, beaks and ears a different contour from rock facets.
        private static void Oval(DungeonMesh m, Vector3 center, Vector3 size, Color paint, float roll = 0, float pitch = 0)
        {
            const int sides = 14, rings = 8;
            var rotation = Quaternion.Euler(pitch, 0, roll);
            Vector3 Point(int band, int i)
            {
                float u = i * (2f * Mathf.PI / sides), v = band * (Mathf.PI / rings) - Mathf.PI*.5f;
                return center + rotation * Vector3.Scale(size * .5f, V(Mathf.Cos(v)*Mathf.Sin(u), Mathf.Sin(v), Mathf.Cos(v)*Mathf.Cos(u)));
            }
            for (int j=0; j<rings; j++)
            for (int i=0; i<sides; i++)
            {
                var a=Point(j,i); var b=Point(j,i+1); var c=Point(j+1,i+1); var d=Point(j+1,i);
                m.Face(a,b,c,paint); m.Face(a,c,d,paint);
            }
        }

        private static void Eyes(DungeonMesh m, float spread, float y, float z, float size=1)
        {
            for (int s=-1; s<=1; s+=2)
            {
                var p = V(spread*s,y,z);
                Oval(m,p,V(.117f,.169f,.087f)*size,Ink);
                Oval(m,p+V(-.017f,.038f,-.038f)*size,V(.038f,.042f,.026f)*size,Color.white);
            }
        }

        private void Build()
        {
            Color tint = RecipeBuddy.ElementTint(Element);
            Color coat = Color.Lerp(tint, Cream, .29f);
            Color deep = Color.Lerp(tint, Ink, .42f);
            var m = new DungeonMesh();
            Vector3 badge;
            switch (Form)
            {
                case WildForm.WildSlime:
                    Oval(m,V(0,.37f,0),V(1.5f,.74f,1.02f),coat);
                    Oval(m,V(-.12f,.62f,.02f),V(1.1f,.68f,.87f),coat,-12);
                    Oval(m,V(-.26f,.89f,.05f),V(.29f,.33f,.28f),coat,-28);
                    Oval(m,V(-.33f,.72f,-.35f),V(.17f,.055f,.035f),Cream,-13);
                    Eyes(m,.19f,.44f,-.459f);
                    badge=V(.39f,.54f,-.385f);
                    break;
                case WildForm.WildSprout:
                    Oval(m,V(0,.48f,0),V(.90f,.9f,.70f),Cream);
                    for (int s=-1; s<=1; s+=2)
                    {
                        m.Limb(V(s*.21f,.23f,0),V(s*.26f,.04f,-.12f),.15f,.65f,deep);
                        m.Limb(V(s*.31f,.49f,.05f),V(s*.52f,.66f,0),.12f,.55f,coat);
                        Oval(m,V(s*.25f,1.10f,.015f),V(.36f,.67f,.17f),s<0?deep:tint,-s*52);
                    }
                    m.Limb(V(0,.83f,0),V(.015f,1.06f,0),.12f,.72f,deep);
                    Eyes(m,.15f,.56f,-.313f);
                    badge=V(0,.29f,-.33f);
                    break;
                case WildForm.WildBirb:
                    Oval(m,V(0,.50f,.08f),V(.84f,.76f,.90f),coat);
                    Oval(m,V(0,.95f,-.19f),V(.73f,.65f,.67f),coat);
                    m.Limb(V(0,.89f,-.41f),V(0,.83f,-.73f),.25f,.04f,Cream,6);
                    for (int s=-1; s<=1; s+=2)
                    {
                        Oval(m,V(s*.38f,.53f,.1f),V(.21f,.44f,.68f),deep,s*9,-24);
                        m.Limb(V(s*.16f,.30f,-.04f),V(s*.17f,.09f,-.09f),.075f,1,Cream);
                        Oval(m,V(s*.17f,.07f,-.16f),V(.22f,.12f,.29f),Cream);
                        m.Limb(V(s*.08f,.52f,.38f),V(s*.19f,.78f,.85f),.18f,.3f,deep);
                    }
                    Eyes(m,.22f,.99f,-.434f,.78f);
                    badge=V(0,.63f,-.368f);
                    break;
                case WildForm.WildPebble:
                    m.Form(V(0,.51f,0),V(1.09f,.72f,.81f),coat,6,.82f,1,Quaternion.Euler(0,18,0));
                    m.Form(V(0,.97f,0),V(1.09f,.28f,.81f),tint,6,1,.56f,Quaternion.Euler(0,18,0));
                    for (int s=-1; s<=1; s+=2)
                    {
                        m.Gem(V(s*.60f,.48f,0),.33f,.47f,.40f,deep);
                        m.Gem(V(s*.28f,.16f,-.03f),.40f,.32f,.48f,deep);
                    }
                    m.Block(V(0,.64f,-.352f),.66f,.25f,.105f,deep);
                    Eyes(m,.18f,.65f,-.419f,.80f);
                    badge=V(0,.39f,-.405f);
                    break;
                case WildForm.WildCritter:
                    Oval(m,V(0,.47f,.14f),V(.67f,.67f,1.03f),coat);
                    Oval(m,V(0,.84f,-.31f),V(.78f,.74f,.68f),coat);
                    for (int s=-1; s<=1; s+=2)
                    {
                        Oval(m,V(s*.22f,1.20f,-.25f),V(.21f,.51f,.19f),deep,-s*19);
                        for(int leg=-1; leg<=1; leg+=2)
                            Oval(m,V(s*.24f,.19f,leg*.32f+.11f),V(.22f,.38f,.28f),deep);
                    }
                    Oval(m,V(0,.55f,.71f),V(.26f,.34f,.62f),deep,0,-20);
                    Oval(m,V(0,.70f,-.59f),V(.44f,.31f,.26f),Cream);
                    Oval(m,V(0,.76f,-.718f),V(.13f,.09f,.064f),Ink);
                    Eyes(m,.195f,.87f,-.596f,.84f);
                    badge=V(0,1.06f,-.564f);
                    break;
                default: // Wisp: floating lantern head and two wisps, tapering into a curved tail.
                    Oval(m,V(0,.89f,0),V(.86f,.77f,.71f),coat);
                    m.Limb(V(0,.65f,0),V(.13f,.36f,.03f),.51f,.58f,coat,12);
                    m.Limb(V(.13f,.36f,.03f),V(.35f,.24f,.05f),.29f,.06f,tint,12);
                    for (int s=-1; s<=1; s+=2)
                        Oval(m,V(s*.52f,.85f,0),V(.14f,.41f,.15f),deep,-s*33);
                    Oval(m,V(-.06f,1.27f,0),V(.18f,.30f,.17f),tint,-27);
                    Eyes(m,.17f,.93f,-.324f);
                    badge=V(0,.75f,-.331f);
                    break;
            }
            bodyMesh = m.Bake(Form.ToString());
            bodyPaint = EncounterStyle.Material(Color.white,true);
            Figure = Display("Figure", bodyMesh, bodyPaint, transform);
            Figure.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.On;
            Height = bodyMesh.bounds.max.y;
            badgeMesh = ModularOrnaments.ElementBadge(Element);
            enamel = EncounterStyle.Material(tint);
            var badgeObject = Display("Element enamel",badgeMesh,enamel,Figure);
            badgeObject.localPosition = badge + Vector3.back*.013f;
            badgeObject.localScale = Vector3.one*1.6f;
            for (int i=0; i<motes.Length; i++)
                motes[i] = Display("Element mote",badgeMesh,enamel,transform);
        }

        internal void AddLabelBadge(Transform hud)
        {
            var icon=Display("Element icon",badgeMesh,enamel,hud);
            // Canvas units. The mesh shares its enamel with the matching badge on the figure.
            icon.localPosition=new Vector3(-122,18,-6);
            icon.localScale=Vector3.one*195f;
        }

        internal void Drift(Camera camera, float elapsed)
        {
            for(int i=0; i<motes.Length; i++)
            {
                float t=Mathf.Repeat(elapsed*.33f+i/(float)motes.Length,1);
                float angle=i*2.39996f+elapsed*(Element=="wind" ? 1.5f : .55f);
                motes[i].localPosition=V(Mathf.Cos(angle)*.70f,.13f+t*(Height+.22f),Mathf.Sin(angle)*.55f);
                motes[i].rotation=camera.transform.rotation*Quaternion.Euler(0,0,Mathf.Sin(angle)*23);
                motes[i].localScale=Vector3.one*(1.22f*Mathf.Sin(t*Mathf.PI));
            }
        }

        private void OnDestroy()
        {
            if(bodyMesh) Destroy(bodyMesh);
            if(badgeMesh) Destroy(badgeMesh);
            if(bodyPaint) Destroy(bodyPaint);
            if(enamel) Destroy(enamel);
        }
    }
}
