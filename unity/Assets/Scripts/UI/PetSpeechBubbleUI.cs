using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class PetSpeechBubbleUI : MonoBehaviour
    {
        private const int FontSize = 18;
        private const float PaddingX = 14, PaddingY = 9, Tail = 9;
        private const float LettersPerSecond = 24;
        private Camera view;
        private Func<Vector3> head;
        private Func<Rect> overlayBounds;
        private Canvas canvas;
        private PetBalloonPaper paper;
        private Text label;
        private Font ownedFont;
        private bool thinking;
        private PetCareEffects dots;
        private string message = "", page = "";
        // Element offsets refer to the source. Page offsets refer to the wrapped text on screen.
        private int[] elements = Array.Empty<int>(), pageOffsets = Array.Empty<int>();
        private int pageStart, pageEnd, revealed, layoutWidth, layoutLines;
        private float pageSince, readUntil;
        private bool photoHidden;
        private float photoStarted;
        private Vector2 cardSize;

        public bool Visible => canvas && canvas.isActiveAndEnabled;
        internal bool PageRevealed => Visible && readUntil > 0;
        public event Action Spoke;
        public Rect ScreenBounds { get; private set; }

        internal void RefreshTheme()
        {
            if (label) label.color = BookInk.Ink;
            if (paper) paper.SetVerticesDirty();
        }

        internal void SetPhotoHidden(bool hidden)
        {
            if (hidden == photoHidden) return;
            photoHidden = hidden;
            if (hidden)
            {
                photoStarted = Time.unscaledTime;
                // Mesh particles are independent of Canvas.enabled.
                if (dots) dots.Clear();
            }
            else
            {
                float elapsed = Time.unscaledTime - photoStarted;
                pageSince += elapsed;
                if (readUntil > 0) readUntil += elapsed;
            }
        }

        public void Bind(Camera camera, Func<Vector3> anchor, Func<Rect> overlay = null)
        {
            view = camera;
            head = anchor;
            overlayBounds = overlay;
            if (canvas) canvas.worldCamera = camera;
            if (!camera || anchor == null) Dismiss();
        }

        public void Thinking()
        {
            Dismiss();
            AtelierAudio.Current?.Bubble();
            thinking = true;
            Spoke?.Invoke();
            pageSince = photoHidden ? photoStarted : Time.unscaledTime;
            Refresh();
        }

        public void Say(string line) => Speak(line, true);

        internal void Remind(string line) => Speak(line, false);

        private void Speak(string line, bool sound)
        {
            bool alreadyVisible = Visible;
            Dismiss();
            if (string.IsNullOrWhiteSpace(line)) return;
            Spoke?.Invoke();
            if (sound && !alreadyVisible) AtelierAudio.Current?.Bubble();
            message = line.Trim().Replace("\r\n", "\n").Replace('\r', '\n').Normalize();
            if (sound) AtelierAudio.Current?.Babble(message.EndsWith("?", StringComparison.Ordinal));
            elements = StringInfo.ParseCombiningCharacters(message);
            Refresh();
        }

        public void Dismiss()
        {
            thinking = false;
            message = page = "";
            elements = pageOffsets = Array.Empty<int>();
            pageStart = layoutWidth = layoutLines = 0;
            readUntil = 0;
            HideCanvas();
        }

        private void HideCanvas()
        {
            if (canvas && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
            if (dots) dots.Clear();
            ScreenBounds = default;
        }

        private void CreateCanvas()
        {
            var root = new GameObject("버디 말풍선", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            canvas.sortingOrder = 100;
            var backdrop = new GameObject("말풍선 종이", typeof(RectTransform), typeof(CanvasRenderer));
            backdrop.transform.SetParent(root.transform, false);
            paper = backdrop.AddComponent<PetBalloonPaper>();
            paper.rectTransform.anchorMin = Vector2.zero;
            paper.rectTransform.anchorMax = Vector2.one;
            paper.rectTransform.sizeDelta = Vector2.zero;
            paper.raycastTarget = false;

            var child = new GameObject("대사", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            child.transform.SetParent(root.transform, false);
            label = child.GetComponent<Text>();
            ownedFont = Font.CreateDynamicFontFromOSFont(new[] {
                "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "UnDotum", "Arial"
            }, FontSize);
            label.font = ownedFont ? ownedFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = FontSize;
            label.color = BookInk.Ink;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(PaddingX, PaddingY);
            rect.offsetMax = -rect.offsetMin;
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (photoHidden || (!thinking && message.Length == 0) || !view || head == null || !isActiveAndEnabled) return;
            Vector3 anchor = view.WorldToScreenPoint(head());
            Rect viewport = view.pixelRect;
            // Keep the tail over the buddy while the work log occupies the other side of the screen.
            Rect panel = overlayBounds?.Invoke() ?? default;
            if (panel.width > 0 && panel.Overlaps(viewport))
            {
                if (anchor.x < panel.center.x) viewport.xMax = panel.xMin;
                else viewport.xMin = panel.xMax;
            }
            if (anchor.z <= 0 || viewport.width < 72 || viewport.height < 64)
            {
                HideCanvas();
                return;
            }
            if (!canvas) CreateCanvas();
            if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
            float scale = Mathf.Clamp(viewport.height / 820f, 1f, 1.75f);
            int width = Mathf.Max(28, Mathf.FloorToInt(Mathf.Min(350, (viewport.width - 12) / scale) - 2 * PaddingX));
            int lines = Mathf.Clamp(Mathf.FloorToInt((viewport.height / scale * .52f - 2 * PaddingY) / 26), 1, 4);
            if (thinking)
            {
                label.text = "";
                cardSize = new Vector2(58, 42);
            }
            else
            {
                if (width != layoutWidth || lines != layoutLines) LayoutPage(width, lines);
                if (readUntil > 0 && Time.unscaledTime >= readUntil)
                {
                    if (pageEnd == elements.Length) { Dismiss(); return; }
                    pageStart = pageEnd;
                    LayoutPage(width, lines);
                }
                int count = Mathf.Min(pageOffsets.Length, 1 + Mathf.FloorToInt((Time.unscaledTime - pageSince) * LettersPerSecond));
                if (count != revealed)
                {
                    revealed = count;
                    label.text = count == pageOffsets.Length ? page : page.Substring(0, pageOffsets[count]);
                    if (count == pageOffsets.Length)
                        readUntil = Time.unscaledTime + Mathf.Max(3.5f, count * .15f);
                }
            }
            float pop = AtelierMotion.Bounce(Time.unscaledTime - pageSince, .15f);
            Position(anchor, viewport, Mathf.Min(scale * pop, (viewport.width - 10) / cardSize.x));
        }

        private int Offset(int element) => element < elements.Length ? elements[element] : message.Length;

        private void LayoutPage(int width, int maxLines)
        {
            layoutWidth = width;
            layoutLines = maxLines;
            label.alignment = TextAnchor.UpperLeft;
            int start = Offset(pageStart);
            int limit = Mathf.Min(elements.Length, pageStart + 512);
            string sample = message.Substring(start, Offset(limit) - start);
            var generator = label.cachedTextGeneratorForLayout;
            // Leave room for the trailing space Unity includes after a wrapped word.
            var settings = label.GetGenerationSettings(new Vector2(width - FontSize * .5f, 0));
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            generator.Populate(sample, settings);
            var breaks = generator.lines;
            var wrapped = new StringBuilder();
            int cursor = start;
            pageEnd = limit;
            for (int i = 1; i < breaks.Count && i <= maxLines; i++)
            {
                // Unity measures UTF-16 indices. Keep each user-perceived character on one line.
                int index = Array.BinarySearch(elements, start + breaks[i].startCharIdx);
                if (index < 0) index = ~index;
                if (i == maxLines)
                {
                    pageEnd = Mathf.Clamp(index, pageStart + 1, limit);
                    break;
                }
                int next = Offset(Mathf.Clamp(index, pageStart, limit));
                if (next <= cursor) continue;
                wrapped.Append(message, cursor, next - cursor);
                if (message[next - 1] != '\n') wrapped.Append('\n');
                cursor = next;
            }
            wrapped.Append(message, cursor, Offset(pageEnd) - cursor);
            page = wrapped.ToString().TrimEnd('\n');
            pageOffsets = StringInfo.ParseCombiningCharacters(page);
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = generator.GetPreferredWidth(page, settings);
            float h = generator.GetPreferredHeight(page, settings);
            cardSize = new Vector2(Mathf.Clamp(Mathf.Ceil(w) + 2, 28, width) + 2 * PaddingX,
                Mathf.Max(FontSize + 4, Mathf.Ceil(h)) + 2 * PaddingY);
            pageSince = Time.unscaledTime;
            readUntil = 0;
            revealed = -1;
        }

        private void Position(Vector3 anchor, Rect viewport, float scale)
        {
            Vector2 size = cardSize * scale;
            float margin = 5, tail = Tail * scale, gap = 4 * scale;
            bool above = viewport.yMax - anchor.y >= size.y + tail + gap + margin ||
                         anchor.y < viewport.center.y;
            float left = Mathf.Clamp(anchor.x - size.x * .5f, viewport.xMin + margin, viewport.xMax - size.x - margin);
            float bottom = Mathf.Clamp(above ? anchor.y + gap + tail : anchor.y - gap - tail - size.y,
                viewport.yMin + margin + (above ? tail : 0), viewport.yMax - size.y - margin - (above ? 0 : tail));
            ScreenBounds = new Rect(left, bottom - (above ? tail : 0), size.x, size.y + tail);
            // Keep the world canvas in front of scenery, including when the pet walks behind furniture.
            float depth = view.nearClipPlane + .1f;
            Vector3 center = new Vector3(left + size.x * .5f, bottom + size.y * .5f, depth);
            Vector3 world = view.ScreenToWorldPoint(center);
            float worldUnit = (view.ScreenToWorldPoint(center + Vector3.up * scale) - world).magnitude;
            var rect = (RectTransform)canvas.transform;
            rect.SetPositionAndRotation(world, view.transform.rotation);
            rect.localScale = Vector3.one * worldUnit;
            rect.sizeDelta = cardSize;
            paper.SetTail((anchor.x - center.x) / scale, above);
            if (thinking)
            {
                if (!dots) dots = canvas.gameObject.AddComponent<PetCareEffects>();
                dots.ThinkingDots(view, world, worldUnit, Time.unscaledTime - pageSince, paper.defaultMaterial, BookInk.Forest);
            }
        }

        private void OnDisable() => Dismiss();
        private void OnDestroy()
        {
            if (canvas) Destroy(canvas.gameObject);
            if (ownedFont) Destroy(ownedFont);
        }
    }

    // Both the border and its tail use the same canvas mesh, with no generated texture to retain.
    internal sealed class PetBalloonPaper : Graphic
    {
        internal enum Finish { Notebook, Parchment, Keycap }
        internal Finish Style { get; set; }
        private float tailX;
        private bool above;

        public void SetTail(float x, bool bubbleAbove)
        {
            float inset = Style == Finish.Parchment ? 47f : 17f;
            x = Mathf.Clamp(x, rectTransform.rect.xMin + inset, rectTransform.rect.xMax - inset);
            if (Mathf.Abs(tailX - x) < .25f && above == bubbleAbove) return;
            tailX = x;
            above = bubbleAbove;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Style != Finish.Notebook)
            {
                bool key = Style == Finish.Keycap;
                var body = rectTransform.rect;
                var shade = body;
                shade.y -= key ? 4 : 7;
                float radius = key ? 12 : 32;
                float tip = key ? 0 : 20;
                DrawPaper(mesh, shade, radius, tip, new Color32(57,29,12,135));
                DrawPaper(mesh, body, radius, tip, new Color32(95,53,25,255));
                body.min += Vector2.one * 4;
                body.max -= Vector2.one * 4;
                DrawPaper(mesh, body, radius-4, key ? 0 : 17, new Color32(240,184,100,255));
                body.yMax -= 3;
                body.yMin += key ? 1 : 5;
                body.xMin += 3;
                body.xMax -= 3;
                DrawPaper(mesh, body, radius-7, key ? 0 : 16,
                    key ? new Color32(115,63,29,255) : new Color32(255,246,213,255));
                return;
            }
            DrawPaper(mesh, rectTransform.rect, 12, 9, BookInk.Forest);
            var inner = rectTransform.rect;
            inner.min += Vector2.one * 1.5f;
            inner.max -= Vector2.one * 1.5f;
            DrawPaper(mesh, inner, 10.5f, 8, BookInk.Paper);
        }

        private void DrawPaper(VertexHelper mesh, Rect rect, float radius, float tip, Color color)
        {
            if (tip > 0)
            {
                int first = mesh.currentVertCount;
                float edge = above ? rect.yMin : rect.yMax;
                float outward = above ? -1 : 1;
                mesh.AddVert(new Vector2(tailX - tip, edge - outward * 2), color, Vector2.zero);
                mesh.AddVert(new Vector2(tailX, edge + outward * tip), color, Vector2.zero);
                mesh.AddVert(new Vector2(tailX + tip, edge - outward * 2), color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
            }
            int center = mesh.currentVertCount;
            mesh.AddVert(rect.center, color, Vector2.zero);
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 pivot = new Vector2(corner == 0 || corner == 3 ? rect.xMax - radius : rect.xMin + radius,
                    corner < 2 ? rect.yMax - radius : rect.yMin + radius);
                for (int step = 0; step <= 6; step++)
                {
                    float angle = (corner + step / 6f) * Mathf.PI * .5f;
                    mesh.AddVert(pivot + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), color, Vector2.zero);
                }
            }
            for (int vertex = center + 1; vertex < mesh.currentVertCount; vertex++)
                mesh.AddTriangle(center, vertex, vertex + 1 < mesh.currentVertCount ? vertex + 1 : center + 1);
        }
    }
}
