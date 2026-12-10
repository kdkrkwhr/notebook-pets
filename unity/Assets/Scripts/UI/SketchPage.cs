using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed class SketchPage : IDisposable
    {
        public const int Size = 512;
        private static readonly Color32 Paper = new Color32(255, 255, 255, 255);
        private readonly List<Color32[]> history = new List<Color32[]>();
        private Color32[] pixels = new Color32[Size * Size];
        private int inkPixels;
        private Vector2 lastPoint;
        private Color32 strokeColor;
        private float radius;
        private Color32[] beforeStroke;
        private bool changed;

        public Texture2D Texture { get; }
        public bool HasInk => inkPixels > 0;
        public bool CanUndo => history.Count > 0;
        public bool InStroke { get; private set; }

        public SketchPage()
        {
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Paper;
            Texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) {
                name = "Original sketch", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            Upload();
        }

        public void Begin(Vector2 point, Color32 color, float diameter, bool erase)
        {
            End();
            beforeStroke = (Color32[])pixels.Clone();
            changed = false;
            lastPoint = point;
            strokeColor = erase ? Paper : color;
            radius = diameter * 0.5f;
            InStroke = true;
            Continue(point);
        }

        public void Continue(Vector2 point)
        {
            if (!InStroke) return;
            Vector2 segment = point - lastPoint;
            float length2 = segment.sqrMagnitude;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(lastPoint.x, point.x) - radius - 1f));
            int x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(lastPoint.x, point.x) + radius + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(lastPoint.y, point.y) - radius - 1f));
            int y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(lastPoint.y, point.y) + radius + 1f));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Vector2 sample = new Vector2(x + 0.5f, y + 0.5f);
                float t = length2 > 0f ? Mathf.Clamp01(Vector2.Dot(sample - lastPoint, segment) / length2) : 0f;
                float cover = Mathf.Clamp01(radius + 0.5f - (sample - (lastPoint + t * segment)).magnitude);
                if (cover <= 0f) continue;
                int at = y * Size + x;
                Color32 before = pixels[at];
                Color32 after = Color32.Lerp(before, strokeColor, cover);
                if (before.r == after.r && before.g == after.g && before.b == after.b) continue;
                if (IsPaper(before)) inkPixels++;
                if (IsPaper(after)) inkPixels--;
                pixels[at] = after;
                changed = true;
            }
            lastPoint = point;
            Upload();
        }

        public void End()
        {
            if (!InStroke) return;
            if (changed)
            {
                if (history.Count == 16) history.RemoveAt(0);
                history.Add(beforeStroke);
            }
            beforeStroke = null;
            InStroke = false;
        }

        private static bool IsPaper(Color32 color) => color.r == 255 && color.g == 255 && color.b == 255;

        public void Undo()
        {
            End();
            if (!CanUndo) return;
            pixels = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            inkPixels = 0;
            foreach (Color32 pixel in pixels)
                if (!IsPaper(pixel)) inkPixels++;
            Upload();
        }

        public void Import(Texture2D source)
        {
            End();
            if (history.Count == 16) history.RemoveAt(0);
            history.Add(pixels);
            pixels = new Color32[Size * Size];
            float ratio = Mathf.Min((float)Size / source.width, (float)Size / source.height);
            int width = Mathf.Clamp(Mathf.RoundToInt(source.width * ratio), 1, Size);
            int height = Mathf.Clamp(Mathf.RoundToInt(source.height * ratio), 1, Size);
            int left = (Size - width) / 2, bottom = (Size - height) / 2;
            inkPixels = 0;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Paper;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color sample = source.GetPixelBilinear((x + 0.5f) / width, (y + 0.5f) / height);
                Color32 color = Color.Lerp(Color.white, sample, sample.a);
                color.a = 255;
                pixels[(bottom + y) * Size + left + x] = color;
                if (!IsPaper(color)) inkPixels++;
            }
            Upload();
        }

        private void Upload()
        {
            Texture.SetPixels32(pixels);
            Texture.Apply(false, false);
        }

        public void Dispose() => UnityEngine.Object.Destroy(Texture);
    }
}
