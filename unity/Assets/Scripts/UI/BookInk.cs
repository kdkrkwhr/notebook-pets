using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Paper, type and the small stationery symbols shared by the studio and the in-world overlay.
    internal sealed class BookInk : IDisposable
    {
        public static Color Forest => NotebookTheme.Current.Ink;
        public static Color Ink => NotebookTheme.Current.Ink;
        public static Color Dim => NotebookTheme.Current.Muted;
        public static Color Sage => NotebookTheme.Current.Page;
        public static Color Paper => NotebookTheme.Current.Paper;
        public static Color Line => NotebookTheme.Current.Frame;
        public static Color DarkLine => Color.Lerp(Line, Ink, .28f);
        public static Color Amber => NotebookTheme.Current.Gold;
        public static Color Green => NotebookTheme.Current.Accent;
        public static Color Mint => NotebookTheme.Current.Selection;
        public static Color Snow => NotebookTheme.Current.Surface;
        private readonly Font sans = Font.CreateDynamicFontFromOSFont(new[] {
            "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "UnDotum", "Arial Unicode MS", "Arial"
        }, 24);
        private readonly Font pixel = Resources.Load<Font>("NotebookType/Galmuri11");
        private readonly Dictionary<(int, bool, bool, TextAnchor, bool, bool), GUIStyle> styles =
            new Dictionary<(int, bool, bool, TextAnchor, bool, bool), GUIStyle>();

        public static Color Hex(string rgb)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out Color value);
            return value;
        }

        public GUIStyle Style(int size, bool bold = false, bool display = false,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false, bool sansOnly = false)
        {
            var key = (size, bold, display, anchor, wrap, sansOnly);
            if (styles.TryGetValue(key, out GUIStyle result)) return result;
            result = new GUIStyle {
                font = !sansOnly && (display || bold) && pixel ? pixel : sans, fontSize = size,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = anchor,
                wordWrap = wrap, clipping = TextClipping.Clip, richText = false
            };
            styles.Add(key, result);
            return result;
        }

        public void Text(Rect area, string text, int size, Color color, bool bold = false, bool display = false,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false, bool sansOnly = false)
        {
            GUIStyle style = Style(size, bold, display, anchor, wrap, sansOnly);
            style.normal.textColor = color;
            GUI.Label(area, text, style);
        }

        // The game scales a 680-unit drawing surface up to the display. Bake
        // small HUD glyphs at twice the source resolution to keep Hangul readable.
        // Use Text inside scroll views. Their clip offset is outside this matrix.
        public void HudText(Rect area, string text, int size, Color color, bool bold = true,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            var style = Style(size*2, bold, false, anchor, wrap, true);
            var old = GUI.matrix;
            try
            {
                GUI.matrix = old * Matrix4x4.Scale(new Vector3(.5f,.5f,1f));
                style.normal.textColor = color;
                GUI.Label(new Rect(area.position*2, area.size*2), text, style);
            }
            finally { GUI.matrix = old; }
        }

        public static Rect Inset(Rect r, float n) => new Rect(r.x + n, r.y + n, r.width - n * 2, r.height - n * 2);

        public static void Fill(Rect r, Color c, float radius = 0f)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0 || r.height <= 0) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        public static void Frame(Rect r, Color edge, Color paper, float radius = 7f, float thickness = 1f)
        {
            Fill(r, edge, radius);
            Fill(Inset(r, thickness), paper, Mathf.Max(0f, radius - thickness));
        }

        public static void Dot(float x, float y, float rad, Color c)
            => Fill(new Rect(x - rad, y - rad, rad * 2, rad * 2), c, rad);

        public static void Stroke(float x, float y, float endX, float endY, Color color, float thickness = 1.5f)
        {
            if (Event.current.type != EventType.Repaint) return;
            var dist = new Vector2(endX - x, endY - y);
            Matrix4x4 original = GUI.matrix;
            GUI.matrix = original * Matrix4x4.TRS(new Vector3(x, y, 0),
                Quaternion.Euler(0, 0, Mathf.Atan2(dist.y, dist.x) * Mathf.Rad2Deg), Vector3.one);
            Fill(new Rect(0, -thickness * 0.5f, dist.magnitude, thickness), color, thickness * 0.5f);
            GUI.matrix = original;
        }

        public static void Mark(float x, float y, float s, Color c)
        {
            // Open book. The inside rules follow the fold.
            Stroke(x, y + 2*s, x + 7*s, y + 4*s, c, 1.6f*s);
            Stroke(x + 7*s, y + 4*s, x + 14*s, y + 2*s, c, 1.6f*s);
            Stroke(x, y + 2*s, x, y + 12*s, c, 1.6f*s);
            Stroke(x + 14*s, y + 2*s, x + 14*s, y + 12*s, c, 1.6f*s);
            Stroke(x, y + 12*s, x + 7*s, y + 14*s, c, 1.6f*s);
            Stroke(x + 7*s, y + 14*s, x + 14*s, y + 12*s, c, 1.6f*s);
            Stroke(x + 7*s, y + 4*s, x + 7*s, y + 14*s, c, 1.4f*s);
            Stroke(x + 2*s, y + 5.5f*s, x + 5*s, y + 6.3f*s, c, s);
            Stroke(x + 9*s, y + 6.3f*s, x + 12*s, y + 5.5f*s, c, s);
        }

        public static void Arrow(float x, float y, int direction, Color c)
        {
            Stroke(x - 2.5f*direction, y - 4, x + 2*direction, y, c, 1.8f);
            Stroke(x + 2*direction, y, x - 2.5f*direction, y + 4, c, 1.8f);
        }

        public void Dispose()
        {
            if (sans != null) UnityEngine.Object.Destroy(sans);
        }
    }
}
