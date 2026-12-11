using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private GrowthTurntable albumTurntable;
        private int albumStage = -1, albumDragId;
        private float albumYaw;
        private Vector2 albumScroll;
        private string albumPreviewError;
        private bool albumEgg;

        private void CloseAlbumPreview()
        {
            if (albumDragId != 0 && Event.current != null && GUIUtility.hotControl == albumDragId)
                GUIUtility.hotControl = 0;
            albumDragId = 0;
            albumTurntable?.Dispose();
            albumTurntable = null;
            albumStage = -1;
            albumScroll = Vector2.zero;
            albumYaw = 0;
            albumEgg = false;
            albumPreviewError = null;
        }

        private void DrawGrowthAlbum()
        {
            Rect body = GrowthPage(GameLanguage.Text("성장 앨범", "Growth Album"), "album.back");
            if (adventurePanel != "album") return;
            var state = record?.adventure;
            var entries = state?.album;
            if (entries == null || entries.Length == 0)
            {
                ink.Text(body, GameLanguage.Text("등록된 성장 기록이 아직 없어요.", "No growth records yet."), 17, Dim, anchor:TextAnchor.UpperCenter);
                return;
            }
            if (albumStage < 0) albumStage = state.stage;
            float gap = 6, tabWidth = (body.width - gap * (entries.Length - 1)) / entries.Length;
            for (int i = 0; i < entries.Length; ++i)
            {
                var item = entries[i];
                if (item == null) continue;
                float left = body.x + (tabWidth + gap) * i;
                bool active = item.stage == albumStage;
                if (Action("album.stage." + item.stage, new Rect(left, body.y, tabWidth, 37),
                    item.label, item.reached, selected:active))
                {
                    albumStage = item.stage;
                    albumEgg = false;
                    albumYaw = 0;
                    albumScroll = Vector2.zero;
                    albumPreviewError = null;
                }
                string status = !item.reached ? GameLanguage.Text("미도달", "Locked") : item.stage == state.stage ? GameLanguage.Text("현재", "Current") : GameLanguage.Text("달성", "Reached");
                ink.Text(new Rect(left, body.y + 39, tabWidth, 19), status, 12, active ? Green : Dim,
                    active, anchor:TextAnchor.MiddleCenter);
            }
            var entry = Array.Find(entries, e => e != null && e.stage == albumStage && e.reached);
            if (entry == null) return;

            Rect viewport = new Rect(body.x, body.y + 72, body.width, Mathf.Max(25, body.height - 72));
            float width = viewport.width - 18;
            bool stacked = width < 660;
            float previewWidth = stacked ? width : Mathf.Min(width * .59f, 570);
            float detailWidth = stacked ? width : width - previewWidth - 14;
            float previewHeight = stacked ? Mathf.Min(previewWidth * .78f, 355) :
                Mathf.Min(Mathf.Max(280, viewport.height - 6), 500);
            float textWidth = detailWidth - 36;
            float labelHeight = Mathf.Max(28, GrowthTextHeight(entry.label, textWidth, 22, true));
            string title = entry.title == entry.label ? "" : entry.title;
            float titleHeight = GrowthTextHeight(title, textWidth, 17, true);
            float descHeight = GrowthTextHeight(entry.description, textWidth, 15);
            float detailHeight = 123 + labelHeight + titleHeight + descHeight;
            float total = stacked ? previewHeight + 12 + detailHeight : Mathf.Max(previewHeight, detailHeight);
            var previousOffset = registrationOffset;
            albumScroll = GUI.BeginScrollView(viewport, albumScroll,
                new Rect(0, 0, width, Mathf.Max(viewport.height, total + 4)), false, false);
            registrationOffset = previousOffset + viewport.position - albumScroll;
            Rect preview = new Rect(0, 0, previewWidth, previewHeight);
            DrawAlbumModel(preview, entry);
            Rect details = stacked ? new Rect(0, preview.yMax + 12, detailWidth, detailHeight) :
                new Rect(preview.xMax + 14, 0, detailWidth, Mathf.Max(previewHeight, detailHeight));
            Frame(details, Line, Paper, 10);
            float x = details.x + 18, y = details.y + 14;
            ink.Text(new Rect(x, y, textWidth, 24), GameLanguage.Text($"{entry.stage}단계", $"Stage {entry.stage}"), 13, Green, true);
            if (entry.stage == 1 && Action("album.egg", new Rect(details.xMax - 120, y - 3, 106, 29),
                albumEgg ? GameLanguage.Text("새싹기 보기", "View sprout") : GameLanguage.Text("부화 알 보기", "View egg")))
            {
                albumEgg = !albumEgg;
                albumPreviewError = null;
            }
            ink.Text(new Rect(x, y + 28, textWidth, labelHeight), entry.label, 22, Forest, true, wrap:true);
            y += 38 + labelHeight;
            string date = AlbumDate(entry.achievedAt);
            string element = GrowthElementName(entry.element);
            ink.Text(new Rect(x, y, textWidth, 24), string.IsNullOrEmpty(element) ? GameLanguage.Text("속성 기록 없음", "No element recorded") : element + GameLanguage.Text(" 속성", " element"), 15, Ink);
            ink.Text(new Rect(x, y + 24, textWidth, 24), date, 13, Dim);
            y += 56;
            if (titleHeight > 0 || descHeight > 0)
                Fill(new Rect(x, y, textWidth, 1), Line);
            y += 9;
            if (titleHeight > 0)
            {
                ink.Text(new Rect(x, y, textWidth, titleHeight), title, 17, Ink, true,
                    anchor:TextAnchor.UpperLeft, wrap:true);
                y += titleHeight + 2;
            }
            if (descHeight > 0)
                ink.Text(new Rect(x, y, textWidth, descHeight), entry.description, 15, Dim,
                    anchor:TextAnchor.UpperLeft, wrap:true);
            GUI.EndScrollView();
            registrationOffset = previousOffset;
        }

        private static string AlbumDate(double seconds)
        {
            if (double.IsNaN(seconds) || seconds <= 0 || seconds > 253402300799d)
                return GameLanguage.Text("날짜 기록 없음", "No date recorded");
            return DateTimeOffset.FromUnixTimeSeconds((long)seconds).ToLocalTime().ToString(GameLanguage.Text("yyyy. M. d.  HH:mm", "yyyy-MM-dd  HH:mm"), System.Globalization.CultureInfo.InvariantCulture);
        }

        private void DrawAlbumModel(Rect area, GrowthEntry entry)
        {
            Frame(area, DarkLine, Mint, 10);
            Rect pose = new Rect(area.x + 8, area.y + 8, area.width - 16, area.height - 47);
            DrawGraphPaper(pose, NotebookTheme.Current.Grid, 24);
            Register("album.preview", pose);
            var e = Event.current;
            int id = GUIUtility.GetControlID("album.preview".GetHashCode(), FocusType.Passive, pose);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (GUI.enabled && e.button == 0 && pose.Contains(e.mousePosition) && albumPreviewError == null)
                    {
                        GUIUtility.hotControl = albumDragId = id;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        albumYaw = Mathf.Repeat(albumYaw + e.delta.x * 360f / Mathf.Max(1, pose.width), 360f);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = albumDragId = 0;
                        e.Use();
                    }
                    break;
            }
            if (e.type == EventType.Repaint && albumPreviewError == null)
            {
                try
                {
                    if (albumTurntable == null) albumTurntable = new GrowthTurntable();
                    var view = albumTurntable.Render(record.recipeJson, record.species,
                        albumEgg && entry.stage == 1 ? 0 : entry.stage, entry.element, albumYaw);
                    if (view != null) GUI.DrawTexture(pose, view, ScaleMode.ScaleToFit, true);
                    else albumPreviewError = GameLanguage.Text("3D 도안을 불러오지 못했어요.", "Couldn't load the 3D model.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("성장 앨범의 모델을 열 수 없어요. " + ex.Message);
                    albumPreviewError = GameLanguage.Text("3D 도안을 불러오지 못했어요.", "Couldn't load the 3D model.");
                }
            }
            if (albumPreviewError != null)
            {
                ink.Text(new Rect(pose.x, pose.center.y - 38, pose.width, 30), albumPreviewError, 15, Ink,
                    anchor:TextAnchor.MiddleCenter);
                if (Action("album.retry", new Rect(pose.center.x - 65, pose.center.y, 130, 36), GameLanguage.Text("다시 열기", "Try again")))
                {
                    albumTurntable?.Dispose();
                    albumTurntable = null;
                    albumPreviewError = null;
                }
            }
            ink.Text(new Rect(area.x, area.yMax - 36, area.width, 28), GameLanguage.Text("좌우로 드래그해 360° 돌려보기", "Drag left or right to rotate 360°"), 14, Green,
                anchor:TextAnchor.MiddleCenter);
        }
    }
}
