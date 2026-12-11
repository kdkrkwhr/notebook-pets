using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private async Task PickImage(string selectedPath = null)
        {
            if (IsBusy) return;
            working = "import";
            try
            {
                await Task.Yield();
                if (this == null) return;
                string path = selectedPath ?? ImportDrawing.Pick();
                if (path == null) return;
                string encoded = await Task.Run(() => Convert.ToBase64String(File.ReadAllBytes(path)));
                if (this == null) return;
                var reply = await GameBridge.CallAsync(new GameRequest { op = "prepare-image", image = encoded });
                if (this == null) return;
                if (!reply.ok) throw new InvalidDataException(reply.error);
                Texture2D next = DecodeImage(reply.image);
                if (uploaded != null) Destroy(uploaded);
                uploaded = next;
                uploadName = Path.GetFileName(path);
                uploadPng = reply.image;
            }
            catch (Exception ex)
            {
                if (this != null) { failure = ex.Message; lastOp = "import"; errorScroll = Vector2.zero; }
            }
            finally { working = null; }
        }

        private void DrawUpload(Rect board)
        {
            Frame(board, DarkLine, Snow, 5);
            Rect mat = Inset(board, 11);
            DrawGraphPaper(mat, NotebookTheme.Current.Grid, 17);
            if (uploaded != null)
            {
                Rect inner = Inset(mat, 23);
                float ratio = Mathf.Min(inner.width / uploaded.width, inner.height / uploaded.height);
                float w = uploaded.width * ratio, h = uploaded.height * ratio;
                Rect picture = new Rect(inner.center.x - w / 2, inner.center.y - h / 2, w, h);
                Fill(picture, Color.white);
                GUI.DrawTexture(picture, uploaded, ScaleMode.ScaleToFit, true);
                return;
            }
            float cx = board.center.x, cy = board.center.y;
            Rect card = new Rect(cx - 128, cy - 81, 256, 162);
            Frame(card, Line, Paper, 9);
            ink.Text(new Rect(card.x, cy - 64, card.width, 33), GameLanguage.Text("버디의 원본 이미지", "Your Buddy's Drawing"), 21, Forest, true,
                anchor:TextAnchor.MiddleCenter);
            ink.Text(new Rect(card.x, cy - 27, card.width, 27), "PNG · JPG · WebP", 14, Dim, anchor:TextAnchor.MiddleCenter);
            if (Action("import", new Rect(cx - 78, cy + 18, 156, 41),
                working == "import" ? GameLanguage.Text("불러오는 중…", "Loading…") : GameLanguage.Text("이미지 선택", "Choose Image"), primary:true)) _ = PickImage();
        }

        private void DrawUploadInfo(Rect area)
        {
            float x = area.x + 21, width = area.width - 42;
            ink.Text(new Rect(x, area.y + 12, width, 31), GameLanguage.Text("이미지 업로드", "Upload Image"), 20, Forest, true);
            if (uploaded == null)
            {
                ink.Text(new Rect(x, area.y + 61, width, 53), GameLanguage.Text("컴퓨터에 저장된 그림 한 장을 선택해 주세요.", "Choose a drawing saved on this computer."), 16, Ink, wrap:true);
                ink.Text(new Rect(x, area.y + 123, width, 48), GameLanguage.Text("정지 이미지 · 최대 16MB · 한 변 4096픽셀 이하", "Still image · Up to 16 MB and 4096 pixels per side"), 13, Dim, wrap:true);
                return;
            }
            ink.Text(new Rect(x, area.y + 55, width, 43), uploadName, 16, Ink, true, wrap:true);
            ink.Text(new Rect(x, area.y + 99, width, 27), uploaded.width + " × " + uploaded.height + " px", 13, Dim);
            float half = (width - 8) / 2;
            if (Action("import", new Rect(x, area.yMax - 59, half, 38), GameLanguage.Text("이미지 바꾸기", "Change Image"))) _ = PickImage();
            if (Action("upload.edit", new Rect(x + half + 8, area.yMax - 59, half, 38), GameLanguage.Text("공책에 덧그리기", "Draw on Image")))
            {
                page.Import(uploaded);
                uploadMode = false;
            }
        }
    }
}
