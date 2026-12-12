using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    // Encounter controllers own the materials they create; health and tint are purely presentational.
    internal static class EncounterStyle
    {
        internal static Material Material(Color tint,bool vertexPaint=false)
        {
            var mat=new Material(Resources.Load<Shader>("Hideout/PetLit"));
            mat.SetColor("_BaseColor",tint);
            mat.SetColor("_OutlineColor",new Color(.24f,.105f,.13f));
            mat.SetFloat("_OutlinePixels",1.5f);
            mat.SetFloat("_VertexPigment",vertexPaint?1:0);
            return mat;
        }

        internal static void Flash(Transform model,float amount)
        {
            if(!model) return;
            var tint=model.GetComponent<EncounterHitTint>();
            if(!tint && amount>0) tint=model.gameObject.AddComponent<EncounterHitTint>();
            if(tint) tint.Apply(amount);
        }

        internal static EncounterHud Hud(Transform parent,int layer,float height,string name)
        {
            var go=new GameObject("Encounter label",typeof(RectTransform),typeof(Canvas));
            go.layer=layer;go.transform.SetParent(parent,false);
            var hud=go.AddComponent<EncounterHud>();
            hud.Bind(height,name);
            return hud;
        }
    }

    internal sealed class EncounterHitTint : MonoBehaviour
    {
        private sealed class Target
        {
            internal MeshRenderer renderer;
            internal MaterialPropertyBlock original=new MaterialPropertyBlock(), active=new MaterialPropertyBlock();
            internal bool hasFlash;
            internal Color baseColor;
        }
        private readonly List<Target> targets = new List<Target>();
        private readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        private int count;
        private static readonly int HitFlash = Shader.PropertyToID("_HitFlash");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        internal void Apply(float strength)
        {
            if (strength <= 0)
            {
                for (int i = 0; i < count; i++)
                {
                    var t = targets[i];
                    if (t.renderer) t.renderer.SetPropertyBlock(t.original.isEmpty ? null : t.original);
                    t.renderer = null;
                    t.active.Clear();
                    t.original.Clear();
                }
                count = 0;
                return;
            }
            if (count == 0)
            {
                GetComponentsInChildren(false, renderers);
                foreach (var renderer in renderers)
                {
                    var mat = renderer.sharedMaterial;
                    if (!mat || !mat.HasProperty(BaseColor)) continue;
                    if (count == targets.Count) targets.Add(new Target());
                    var t = targets[count++];
                    t.renderer = renderer;
                    t.hasFlash = mat.HasProperty(HitFlash);
                    t.baseColor = mat.GetColor(BaseColor);
                    renderer.GetPropertyBlock(t.original);
                    renderer.GetPropertyBlock(t.active);
                }
                renderers.Clear();
            }
            for (int i = 0; i < count; i++)
            {
                var t = targets[i];
                if (!t.renderer) continue;
                if (t.hasFlash) t.active.SetFloat(HitFlash, Mathf.Clamp01(strength));
                else t.active.SetColor(BaseColor, Color.Lerp(t.baseColor, Color.white, strength));
                t.renderer.SetPropertyBlock(t.active);
            }
        }
        private void OnDisable() => Apply(0);
    }

    internal sealed class EncounterHud : MonoBehaviour
    {
        private Font font;
        private RectTransform bar;
        private Image track;
        private Text label;
        private float anchorHeight;
        internal void Bind(float height,string title)
        {
            anchorHeight=height;
            var rect=(RectTransform)transform;rect.sizeDelta=new Vector2(260,70);rect.localScale=Vector3.one*.007f;
            transform.localPosition=Vector3.up*height;
            var canvas=GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=45;
            var plate=Child<Image>("Name plate",new Vector2(0,0),Vector2.one);
            plate.color=new Color(.105f,.12f,.16f,.87f);
            label=Child<Text>("Name",new Vector2(.02f,.16f),new Vector2(.98f,.98f));
            font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Noto Sans CJK KR","Arial"},24);
            label.font=font?font:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize=24;label.resizeTextForBestFit=true;label.resizeTextMaxSize=24;label.resizeTextMinSize=13;
            label.alignment=TextAnchor.MiddleCenter;label.color=new Color(1,.94f,.79f);label.text=title;
            track=Child<Image>("HP track",new Vector2(.05f,.045f),new Vector2(.95f,.16f));
            track.color=new Color(.31f,.16f,.19f);
            var fill=Child<Image>("HP",new Vector2(.05f,.045f),new Vector2(.95f,.16f));
            bar=fill.rectTransform;fill.color=new Color(.93f,.38f,.32f);
            SetHealth(-1);
        }
        private T Child<T>(string title,Vector2 min,Vector2 max) where T:Graphic
        {
            var go=new GameObject(title,typeof(RectTransform),typeof(CanvasRenderer),typeof(T));
            go.layer=gameObject.layer;var g=go.GetComponent<T>();g.raycastTarget=false;
            var rt=g.rectTransform;rt.SetParent(transform,false);rt.anchorMin=min;rt.anchorMax=max;rt.offsetMax=rt.offsetMin=Vector2.zero;
            return g;
        }
        internal void SetHealth(float fraction)
        {
            bool show=fraction>=0;track.enabled=show;bar.gameObject.SetActive(show);
            bar.anchorMax=new Vector2(Mathf.Lerp(.05f,.95f,Mathf.Clamp01(fraction)),.16f);
        }
        internal void Face(Camera camera)
        {
            if(!camera) return;
            GetComponent<Canvas>().worldCamera=camera;
            transform.rotation=camera.transform.rotation;
            transform.position=transform.parent.position+Vector3.up*anchorHeight*transform.parent.lossyScale.y;
        }
        private void OnDestroy(){if(font) Destroy(font);}
    }
}
