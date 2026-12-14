using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void DrawCanvas(Rect board)
        {
            Frame(board, DarkLine, Snow, 5);
            Rect mat = Inset(board, 11);
            DrawGraphPaper(mat, NotebookTheme.Current.Grid, 17);
            float size = Mathf.Min(board.width - 54, board.height - 64);
            Rect sheet = new Rect(board.center.x - size/2, board.center.y - size/2 + 1, size, size);
            Fill(new Rect(sheet.x + 3, sheet.y + 5, size, size), Line, 1);
            Frame(new Rect(sheet.x - 1, sheet.y - 1, size + 2, size + 2), DarkLine, Color.white, 1);
            GUI.DrawTexture(sheet, page.Texture, ScaleMode.StretchToFill, false);
            Tape(sheet.center.x - 31, sheet.y - 6, 62, 13, -3);
            Register("canvas", sheet);
            int id = GUIUtility.GetControlID("notebuddy.sketch".GetHashCode(), FocusType.Passive, sheet);
            Event e = Event.current;
            Vector2 point = e.mousePosition;
            Vector2 pixel = new Vector2((point.x - sheet.x) / size * SketchPage.Size,
                (sheet.yMax - point.y) / size * SketchPage.Size);
            if (GUI.enabled && e.button == 0)
            {
                switch (e.GetTypeForControl(id))
                {
                    case EventType.MouseDown:
                        if (!sheet.Contains(point)) break;
                        GUIUtility.hotControl = id;
                        GUI.FocusControl(null);
                        page.Begin(pixel, Pigments[pigment], Diameters[brush], erasing);
                        e.Use();
                        break;
                    case EventType.MouseDrag:
                        if (GUIUtility.hotControl != id) break;
                        page.Continue(pixel);
                        e.Use();
                        break;
                    case EventType.MouseUp:
                        if (GUIUtility.hotControl != id) break;
                        page.Continue(pixel);
                        page.End();
                        GUIUtility.hotControl = 0;
                        e.Use();
                        break;
                }
            }
            if (e.type == EventType.KeyDown && GUI.enabled && (e.control || e.command) && e.keyCode == KeyCode.Z)
            {
                page.Undo();
                if (GUIUtility.hotControl == id) GUIUtility.hotControl = 0;
                e.Use();
            }
            if (e.type == EventType.Repaint && GUI.enabled && sheet.Contains(point))
            {
                float radius = Mathf.Max(3, Diameters[brush] * size / SketchPage.Size * 0.5f);
                // Leave the center visible while previewing the active brush size.
                var white = new Color(1f, 1f, 1f, 0.9f);
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                    float x1 = point.x + radius * Mathf.Cos(a), y1 = point.y + radius * Mathf.Sin(a);
                    float x2 = point.x + radius * Mathf.Cos(b), y2 = point.y + radius * Mathf.Sin(b);
                    Stroke(x1, y1, x2, y2, white, 2);
                    Stroke(x1, y1, x2, y2, Color.black, 0.85f);
                }
            }
        }

        private static void DrawGraphPaper(Rect r, Color lines, float spacing)
        {
            if (Event.current.type != EventType.Repaint) return;
            for (float x = r.x + spacing/2; x < r.xMax; x += spacing)
                Fill(new Rect(x, r.y, 0.65f, r.height), lines);
            for (float y = r.y + spacing/2; y < r.yMax; y += spacing)
                Fill(new Rect(r.x, y, r.width, 0.65f), lines);
        }

        private static void Tape(float x, float y, float width, float height, float angle)
        {
            Matrix4x4 saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, angle), Vector3.one);
            Fill(new Rect(0, 0, width, height), new Color(0.94f, 0.80f, 0.53f, 0.83f));
            for (float mark = 4; mark < width - 3; mark += 5)
                Stroke(mark, height - 2, mark + 2, height - 5, new Color(0.64f, 0.49f, 0.28f, 0.22f), 0.7f);
            GUI.matrix = saved;
        }

        private void DrawTools(Rect area)
        {
            float firstHeight = Mathf.Round(area.height * 0.515f);
            Rect first = new Rect(area.x, area.y, area.width, firstHeight);
            Rect second = new Rect(area.x, first.yMax + 12, area.width, area.height - firstHeight - 12);
            Frame(first, Line, Paper, 5, 1.5f);
            Frame(second, Line, Paper, 5, 1.5f);
            if (uploadMode) DrawUploadInfo(first); else DrawPenTools(first);
            DrawCreate(second);
        }

        private void DrawPenTools(Rect first)
        {
            float x = first.x + 21, width = first.width - 42;
            ink.Text(new Rect(x, first.y + 12, width, 31), GameLanguage.Text("그리기 도구", "Drawing Tools"), 20, Forest, true);
            float third = (width - 12)/3;
            bool compact = first.height < 242;
            float rowY = first.y + (compact ? 43 : 53);
            if (Action("brush", new Rect(x, rowY, third, 34), GameLanguage.Text("펜", "Pen"), selected:!erasing)) erasing = false;
            if (Action("eraser", new Rect(x + third + 6, rowY, third, 34), GameLanguage.Text("지우개", "Eraser"), selected:erasing)) erasing = true;
            if (Action("undo", new Rect(x + 2*(third + 6), rowY, third, 34), GameLanguage.Text("실행 취소", "Undo"), page.CanUndo)) page.Undo();

            ink.Text(new Rect(x, first.y + (compact ? 79 : 96), width, 26), GameLanguage.Text("잉크 색", "Ink Color"), 13, Dim, true);
            float slot = width / Pigments.Length;
            float radius = Mathf.Min(12, slot * 0.36f);
            float py = first.y + (compact ? 118 : 139);
            for (int i = 0; i < Pigments.Length; i++)
            {
                float px = x + (i + 0.5f) * slot;
                Rect hit = new Rect(px - slot/2, py - 17, slot, 34);
                string swatchId = "color." + i;
                Register(swatchId, hit);
                using var motion = motions.Button(swatchId, hit, true);
                if (i == pigment && !erasing)
                {
                    Dot(px, py, radius + 3f, Forest);
                    Dot(px, py, radius + 1.5f, Paper);
                }
                Dot(px, py, radius, Pigments[i]);
                if (BookButton(hit)) { pigment = i; erasing = false; }
            }
            float sizeLabelY = first.yMax - 79;
            ink.Text(new Rect(x, sizeLabelY, width, 22), erasing ? GameLanguage.Text("지우개 굵기", "Eraser Size") : GameLanguage.Text("펜 굵기", "Pen Size"), 13, Dim, true);
            string[] sizes = { GameLanguage.Text("가는 선", "Thin"), GameLanguage.Text("보통", "Medium"), GameLanguage.Text("굵은 선", "Thick") };
            for (int i = 0; i < Diameters.Length; i++)
            {
                Rect chip = new Rect(x + i*(third+6), first.yMax - 51, third, 33);
                if (Action("size." + i, chip, "", selected:i == brush)) brush = i;
                float cx = chip.center.x - 19;
                Dot(cx, chip.center.y, 2f+i*1.8f, Ink);
                ink.Text(new Rect(cx + 11, chip.y, chip.width - 26, chip.height), sizes[i], 13, Ink, i == brush);
            }

        }

        private void SetDraftEditor(bool open)
        {
            if (open && !hasDrawingSource)
            {
                // A resumed notebook has the original PNG but no live canvas or undo stack.
                var restored = DecodeImage(record.image);
                if (uploaded) Destroy(uploaded);
                uploaded = restored;
                uploadPng = record.image;
                uploadName = GameLanguage.Text("저장된 원본 그림", "Saved original drawing");
                uploadMode = hasDrawingSource = true;
            }
            page.End();
            GUI.FocusControl(null);
            scroll = Vector2.zero;
            editingDraft = open;
        }

        private void DrawCreate(Rect second)
        {
            float x = second.x + 21, width = second.width - 42;
            bool ready = uploadMode ? uploaded != null : page.HasInk;
            ink.Text(new Rect(x, second.y + 11, width, 32), GameLanguage.Text("3D 버디 생성", "Create a 3D Buddy"), 20, Forest, true);
            bool compact = second.height < 225;
            ink.Text(new Rect(x, second.y + (compact ? 44 : 64), width, 38),
                GameLanguage.Text("내 그림으로 만든 아기 피규어", "A Baby Figurine from Your Drawing"), 17, Forest, true);
            string hint = ready
                ? editingDraft ? GameLanguage.Text("새 그림은 현재 모드로 분석해요. 같은 그림은 기존 미리보기를 열어요.",
                    "New drawings use your current mode. An unchanged drawing opens its saved preview.")
                : BasicMode ? GameLanguage.Text("기본 모드 · 이 PC에서 그림의 색과 실루엣으로 버디를 만들어요.",
                    "Basic mode · Shape your buddy on this PC from the drawing’s colors and silhouette.")
                : GameLanguage.Text("활성 AI에 원본을 보내 이 버디의 얼굴, 색, 몸 모양을 3D로 그립니다.",
                    "Send the drawing to your active AI to design this buddy’s face, colors and shape in 3D.")
                : uploadMode ? GameLanguage.Text("사용할 이미지 파일을 골라 주세요.", "Choose an image for your buddy.")
                : GameLanguage.Text("공책에 버디를 그려 주세요.", "Draw your buddy in the sketchbook.");
            float hintY = compact ? 82 : 118;
            ink.Text(new Rect(x, second.y + hintY, width, second.height - hintY - 66), hint,
                13, Dim, wrap:true);
            Rect submit = new Rect(x, second.yMax - 63, width, 45);
            string label = working == "analyze" ? GameLanguage.Text("버디 생성 중…", "Creating buddy…") :
                editingDraft ? GameLanguage.Text("이 그림으로 미리보기", "Preview This Drawing") :
                GameLanguage.Text("이 그림으로 버디 만들기", "Bring My Drawing to Life");
            if (Action("analyze", submit, label, ready, primary:true))
            {
                page.End();
                string image = uploadMode ? uploadPng : Convert.ToBase64String(ImageConversion.EncodeToPNG(page.Texture));
                if (editingDraft && image == record.image) SetDraftEditor(false);
                else _ = Request(new GameRequest { op = "analyze", image = image });
            }
        }
    }
}
