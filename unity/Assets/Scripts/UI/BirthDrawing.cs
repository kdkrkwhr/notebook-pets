using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private void DrawCanvas(Rect board)
        {
            Frame(board, DarkLine, Hex("CCD9C5"), 12);
            Rect mat = Inset(board, 11);
            DrawGraphPaper(mat, Hex("BECEB7"), 17);
            float size = Mathf.Min(board.width - 54, board.height - 64);
            Rect sheet = new Rect(board.center.x - size/2, board.center.y - size/2 + 1, size, size);
            Fill(new Rect(sheet.x + 3, sheet.y + 5, size, size), Hex("AFBDA8"), 1);
            Frame(new Rect(sheet.x - 1, sheet.y - 1, size + 2, size + 2), Hex("ACBAA6"), Color.white, 1);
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
                    Stroke(x1, y1, x2, y2, Ink, 0.85f);
                }
            }
        }

        private static void DrawGraphPaper(Rect r, Color lines, float spacing)
        {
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
            Frame(first, Line, Paper, 12);
            Frame(second, Line, Paper, 12);
            float x = area.x + 21, width = area.width - 42;
            ink.Text(new Rect(x, first.y + 12, width, 31), "그리기 도구", 20, Forest, true);
            float third = (width - 12)/3;
            float rowY = first.y + 53;
            if (Action("brush", new Rect(x, rowY, third, 34), "펜", selected:!erasing)) erasing = false;
            if (Action("eraser", new Rect(x + third + 6, rowY, third, 34), "지우개", selected:erasing)) erasing = true;
            if (Action("undo", new Rect(x + 2*(third + 6), rowY, third, 34), "실행 취소", page.CanUndo)) page.Undo();

            ink.Text(new Rect(x, first.y + 96, width, 26), "잉크 색", 13, Dim, true);
            float slot = width / Pigments.Length;
            float radius = Mathf.Min(12, slot * 0.36f);
            float py = first.y + 139;
            for (int i = 0; i < Pigments.Length; i++)
            {
                float px = x + (i + 0.5f) * slot;
                Rect hit = new Rect(px - slot/2, py - 17, slot, 34);
                Register("color." + i, hit);
                if (i == pigment && !erasing)
                {
                    Dot(px, py, radius + 3f, Forest);
                    Dot(px, py, radius + 1.5f, Paper);
                }
                Dot(px, py, radius, Pigments[i]);
                if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) { pigment = i; erasing = false; }
            }
            float sizeLabelY = first.yMax - 79;
            ink.Text(new Rect(x, sizeLabelY, width, 22), erasing ? "지우개 굵기" : "펜 굵기", 13, Dim, true);
            string[] sizes = { "가는 선", "보통", "굵은 선" };
            for (int i = 0; i < Diameters.Length; i++)
            {
                Rect chip = new Rect(x + i*(third+6), first.yMax - 51, third, 33);
                if (Action("size." + i, chip, "", selected:i == brush)) brush = i;
                float cx = chip.center.x - 19;
                Dot(cx, chip.center.y, 2f+i*1.8f, Ink);
                ink.Text(new Rect(cx + 11, chip.y, chip.width - 26, chip.height), sizes[i], 13, Ink, i == brush);
            }

            ink.Text(new Rect(x, second.y + 11, width, 32), "그림 분석", 20, Forest, true);
            ink.Text(new Rect(x, second.y + 46, width, 26), "사용할 로컬 CLI", 13, Dim, true);
            float half = (width - 8)/2;
            if (Action("provider.claude", new Rect(x, second.y + 78, half, 37), "Claude Code", selected:provider == "claude"))
                provider = "claude";
            if (Action("provider.codex", new Rect(x + half + 8, second.y + 78, half, 37), "Codex", selected:provider == "codex"))
                provider = "codex";
            string hint = working == "analyze" ? "완료되면 동료의 3D 모습이 열려요." : page.HasInk ?
                "선택한 CLI에 그림을 한 번 보내 3D 모습을 만들어요." : "종이에 한 획을 그리면 분석할 수 있어요.";
            ink.Text(new Rect(x, second.y + 118, width, Mathf.Max(32, second.height - 187)), hint,
                13, Dim, wrap:true);
            Rect submit = new Rect(x, second.yMax - 63, width, 45);
            if (Action("analyze", submit, working == "analyze" ? "그림 분석 중…" : "그림 분석하기", page.HasInk, primary:true))
            {
                page.End();
                _ = Request(new GameRequest { op = "analyze", provider = provider,
                    image = Convert.ToBase64String(ImageConversion.EncodeToPNG(page.Texture)) });
            }
        }
    }
}
