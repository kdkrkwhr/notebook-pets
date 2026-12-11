using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Sample the page once at birth. The editable species suggestion is based on simple
    // silhouette landmarks, not on an assumed pose or the number of lines in the picture.
    internal static class DrawingFeatures
    {
        private const int Samples = 128;

        private static int Distance(Color32 a, Color32 b)
        {
            int r = a.r - b.r, g = a.g - b.g, blue = a.b - b.b;
            return r * r + g * g + blue * blue;
        }

        private static int Bucket(Color32 c) => (c.r >> 5) * 64 + (c.g >> 5) * 8 + (c.b >> 5);

        private struct Swatch
        {
            public int count, r, g, b;
            public void Add(Color32 c) { count++; r += c.r; g += c.g; b += c.b; }
            public Color32 Color => new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
        }

        private static string Hex(Color32 c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static string Read(Texture2D drawing)
        {
            int width = Mathf.Clamp(Mathf.RoundToInt(Samples * drawing.width / (float)Mathf.Max(drawing.width, drawing.height)), 1, Samples);
            int height = Mathf.Clamp(Mathf.RoundToInt(Samples * drawing.height / (float)Mathf.Max(drawing.width, drawing.height)), 1, Samples);
            var colors = new Color32[width * height];
            var border = new Swatch[512];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color32 color = drawing.GetPixelBilinear((x + .5f) / width, (y + .5f) / height);
                colors[y * width + x] = color;
                if (color.a >= 220 && (x == 0 || y == 0 || x == width - 1 || y == height - 1))
                    border[Bucket(color)].Add(color);
            }

            int paper = 0;
            for (int i = 1; i < border.Length; i++) if (border[i].count > border[paper].count) paper = i;
            bool hasPaper = border[paper].count > (width + height) / 2;
            Color32 background = hasPaper ? border[paper].Color : default;
            var ink = new Swatch[512];
            var top = new int[width];
            int left = width, right = -1, bottom = height, peak = -1;
            for (int x = 0; x < width; x++)
            {
                top[x] = -1;
                for (int y = 0; y < height; y++)
                {
                    Color32 c = colors[y * width + x];
                    if (c.a < 55 || (hasPaper && Distance(c, background) < 1100)) continue;
                    ink[Bucket(c)].Add(c);
                    top[x] = y;
                    left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y); peak = Mathf.Max(peak, y);
                }
            }

            int main = 0, accent = -1;
            for (int i = 1; i < ink.Length; i++) if (ink[i].count > ink[main].count) main = i;
            // A one-pixel mark on a very large upload can fall between samples.
            // Preserve its pigment rather than inventing a color for that case.
            if (ink[main].count == 0)
            {
                foreach (Color32 c in drawing.GetPixels32())
                    if (c.a >= 55 && (!hasPaper || Distance(c, background) > 64))
                        ink[Bucket(c)].Add(c);
                for (int i = 1; i < ink.Length; i++) if (ink[i].count > ink[main].count) main = i;
            }
            Color32 coat = ink[main].count > 0 ? ink[main].Color :
                hasPaper ? background : new Color32(157, 150, 153, 255);
            // Skip neighboring shade bins and very small antialiasing specks.
            for (int i = 0; i < ink.Length; i++)
                if (ink[i].count >= Mathf.Max(2, ink[main].count / 50) && Distance(coat, ink[i].Color) > 2800 &&
                    (accent < 0 || ink[i].count > ink[accent].count)) accent = i;
            Color32 trim = accent >= 0 ? ink[accent].Color : (Color32)UnityEngine.Color.Lerp(coat, new Color32(255, 217, 182, 255), .42f);
            int w = Mathf.Max(1, right - left + 1), h = Mathf.Max(1, peak - bottom + 1);
            float aspect = (float)w / h;
            int centerTop = -1, leftPeak = -1, rightPeak = -1;
            for (int x = left; x <= right; x++)
            {
                float u = (x - left + .5f) / w;
                if (u >= .44f && u <= .56f) centerTop = Mathf.Max(centerTop, top[x]);
                else if (u < .4f) leftPeak = Mathf.Max(leftPeak, top[x]);
                else if (u > .6f) rightPeak = Mathf.Max(rightPeak, top[x]);
            }
            bool points = w > 5 && h > 5 && centerTop >= 0 && Mathf.Min(leftPeak, rightPeak) - centerTop > h * .06f;
            // Raised wings often spread above the shoulders; a tail can widen the foot row.
            int SpanAt(float t) => RowSpan(colors, width, bottom + Mathf.RoundToInt((h - 1) * t), hasPaper, background);
            int shoulderSpan = Mathf.Max(SpanAt(.58f), SpanAt(.72f), SpanAt(.83f));
            int baseSpan = Mathf.Min(SpanAt(.22f), SpanAt(.35f));
            bool wings = aspect > 1.05f && shoulderSpan > w * .84f && baseSpan < shoulderSpan * .70f;
            bool longTail = aspect > 1.45f;
            Color.RGBToHSV(coat, out float hue, out float saturation, out float brightness);
            bool leafy = saturation > .20f && hue > .17f && hue < .45f;
            string species = points && (longTail || wings) ? "dragon" : wings ? "bird" :
                longTail ? "reptile" : !points && leafy && aspect < .95f ? "plant" : "mammal";
            string element = brightness < .22f ? "dark" : saturation < .14f ? "light" :
                leafy ? "nature" : hue > .47f && hue < .72f ? "water" : hue < .1f || hue > .93f ? "fire" :
                hue < .17f ? "thunder" : hue >= .72f ? "dark" : "wind";
            return Recipe(species, element, coat, trim, points, wings, longTail);
        }

        private static int RowSpan(Color32[] colors, int width, int y, bool hasPaper, Color32 paper)
        {
            if (y < 0 || y >= colors.Length / width) return 0;
            int first = width, last = -1;
            for (int x = 0; x < width; x++)
            {
                var c = colors[y * width + x];
                if (c.a < 55 || (hasPaper && Distance(c, paper) < 1100)) continue;
                first = Mathf.Min(first, x); last = x;
            }
            return Mathf.Max(0, last - first + 1);
        }

        private static string Recipe(string species, string element, Color32 coat, Color32 trim,
            bool points, bool wings, bool tail)
        {
            var parts = new JArray();
            string main = Hex(coat), accent = Hex(trim);
            void Part(string name, string joint, string shape, string color, float x, float y, float z,
                float sx, float sy, float sz, float tilt = 0f)
            {
                parts.Add(new JObject {
                    ["name"] = name, ["joint"] = joint, ["shape"] = shape, ["color"] = color,
                    ["p"] = new JArray(x, y, z), ["s"] = new JArray(sx, sy, sz), ["r"] = new JArray(0, 0, tilt)
                });
            }
            Part("Body", "body", "oval", main, 0, .62f, 0, .88f, .98f, .79f);
            Part("Head", "body", "oval", main, 0, 1.43f, .06f, 1.14f, 1.04f, .97f);
            Part("Bib", "body", "oval", accent, 0, .63f, .34f, .53f, .51f, .14f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                string side = sign < 0 ? "L" : "R";
                Part("Eye" + side, "body", "oval", "#362C39", sign*.23f, 1.48f, .5f, .13f, .18f, .08f);
                Part("Paw" + side, "legF" + side, "oval", accent, sign*.26f, .14f, .13f, .32f, .27f, .41f);
                if (wings)
                    Part("Wing" + side, "arm" + side, "leaf", accent, sign*.48f, .8f, -.1f, .28f, .53f, .24f, -sign*32);
                else if (species != "plant")
                    Part("Hand" + side, "arm" + side, "oval", main, sign*.41f, .68f, .02f, .26f, .4f, .3f);
                if (points || species == "mammal")
                    Part((species == "dragon" ? "Horn" : "Ear") + side, "crest", points ? "cone" : "oval",
                        accent, sign*.36f, 1.9f, -.02f, .24f, .37f, .23f, -sign*13);
            }
            if (species == "plant") Part("Sprout", "crest", "leaf", accent, .05f, 2f, 0, .27f, .48f, .13f, -18);
            if (tail) Part("Tail", "tail", "drop", accent, 0, .42f, -.48f, .34f, .36f, .7f);
            return new JObject {
                ["name"] = GameLanguage.Text("몽글이", "Pip"), ["species"] = species, ["element"] = element,
                ["gait"] = "biped", ["parts"] = parts
            }.ToString(Formatting.None);
        }
    }
}
