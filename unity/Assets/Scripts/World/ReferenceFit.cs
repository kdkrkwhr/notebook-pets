using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Only new notebooks have this layer. The original catalog ratios stay at 1 for old buddies.
    internal sealed class ReferenceFit
    {
        internal readonly float Width, Head, Depth, Eyes, Spacing, Ears, Tail, Legs;
        internal readonly Color Left, Right, Paws, EarTint;
        internal readonly float Strength, EyeLine;
        internal readonly bool Ink, Portrait;
        internal readonly byte[] Field;
        private readonly JToken changes;
        private readonly float[] contour;

        internal ReferenceFit(JToken design, Color primary, Color iris)
        {
            var fit = design["fit"];
            changes = design["tuning"];
            float Read(string name) => Mathf.Clamp((float?)fit?[name] ?? 1f, .8f, 1.2f);
            int Pick(string name) => (int?)changes?[name] ?? 0;
            float Size(string name) => Pick(name) switch {
                1 => .80f, 2 => .90f, 3 => 1.10f, 4 => 1.20f, _ => 1f };
            Color Dye(string name, Color fallback) => fit != null &&
                ColorUtility.TryParseHtmlString((string)fit[name], out var c) ? c : fallback;
            bool cute = Pick("style") == 2;
            Width = Mathf.Clamp(Read("width") * Size("width"), .78f, 1.27f);
            Head = Read("head") * (cute ? 1.10f : 1f);
            Depth = Read("depth");
            Eyes = Mathf.Clamp(Read("eyes") * Size("eyes") * (cute ? 1.15f : 1f), .74f, 1.32f);
            Spacing = Mathf.Max(Read("spacing"), Eyes * .60f);
            Ears = Read("ears");
            Tail = Read("tail");
            Legs = Read("legs");
            Left = Dye("leftIris",iris);
            Right = Dye("rightIris",iris);
            Paws = Dye("paws",primary);
            EarTint = Dye("earTint",primary);
            if (fit == null) return;
            contour = fit["contour"].ToObject<float[]>();
            Field = Convert.FromBase64String((string)fit["pigment"]);
            Ink = (bool)fit["ink"];
            Portrait = (bool)fit["portrait"];
            EyeLine = (float)fit["eyeLine"];
            Strength = Pick("paint") == 2 ? 0f :
                Pick("paint") == 1 || Ink ? 1f : Pick("style") == 1 ? .85f :
                cute ? .36f : Portrait ? .48f : .62f;
        }

        internal string Choice(JObject catalog, string slot, string fallback)
        {
            int id = (int?)changes?[slot] ?? 0;
            return id == 0 ? fallback : (string)catalog[slot][id-1];
        }

        internal float Breadth(float height)
        {
            float t = height*7;
            int i = Mathf.Clamp((int)t,0,6);
            float shape = contour == null ? 1f : Mathf.Lerp(contour[i],contour[i+1],t-i);
            return Mathf.Clamp(shape*Mathf.Lerp(Width,Head,Mathf.SmoothStep(0f,1f,
                Mathf.InverseLerp(.42f,.78f,height))),.77f,1.27f);
        }

        internal Texture2D Coat()
        {
            var tex = new Texture2D(40,40,TextureFormat.RGB24,false) {
                name = "Reference pigments", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.LoadRawTextureData(Field);
            tex.Apply(false,true);
            return tex;
        }
    }
}
