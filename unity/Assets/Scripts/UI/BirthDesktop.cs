using System;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private DesktopPetOverlay desktop;
        private Rect desktopButton;
        private bool focusDesktopChat;
        private Rect openingSpeechBounds;
        private bool panelWasOpen;

        private void DrawDesktopButton()
        {
#if UNITY_EDITOR
            string label = GameLanguage.Text("바탕화면 미리보기", "Desktop Preview");
#else
            string label = GameLanguage.Text("밖으로 부르기", "Visit Desktop");
#endif
            if (!HudButton("desktop.open", desktopButton, HudIcon.Desktop, narrow ? "" : GameLanguage.Text("바탕화면","Desktop"), label, InteractionFree)) return;
            try
            {
                if (!desktop)
                {
                    desktop = world.gameObject.AddComponent<DesktopPetOverlay>();
                    desktop.DocumentDropped += OfficeDocumentDropped;
                    desktop.PetClicked += () => StartCare("pet");
                    desktop.Returned += () => { focusDesktopChat = panelWasOpen = false; };
                    desktop.WindowFailed += message => { interactionError = message; bubble.Say(message); };
                }
                desktop.Enter(world, () => !InteractionFree || (bubble && bubble.Visible));
            }
            catch (Exception ex) { interactionError = ex.Message; bubble.Say(ex.Message); }
        }

        private void DrawDesktop()
        {
            if (desktop.OfficeOpen) { DrawOffice(true); return; }
            if (!desktop.MenuOpen && !desktop.ChatOpen) { panelWasOpen = false; return; }
            bool chat = desktop.ChatOpen;
            if (!panelWasOpen) openingSpeechBounds = bubble && bubble.Visible ? bubble.ScreenBounds : Rect.zero;
            panelWasOpen = true;
            float width = Mathf.Min(vw - 16, chat ? 360 : 204);
            float height = chat ? 81 : 215;
            Vector2 foot = new Vector2(desktop.Foot.x, Screen.height - desktop.Foot.y) / scale;
            float right = foot.x + 58, leftEdge = foot.x - 58;
            if (openingSpeechBounds.width > 0)
            {
                right = Mathf.Max(right, openingSpeechBounds.xMax / scale + 6);
                leftEdge = Mathf.Min(leftEdge, openingSpeechBounds.xMin / scale - 6);
            }
            float x = right + width <= vw - 8 ? right : leftEdge - width;
            var panel = new Rect(Mathf.Clamp(x, 8, vw - width - 8), Mathf.Clamp(foot.y - height - 12, 8, vh - height - 8), width, height);
            desktop.SetPanel(new Rect(panel.x * scale, Screen.height - panel.yMax * scale, panel.width * scale, panel.height * scale));
            using var motion = motions.Panel(chat ? "desktop.chat.panel" : "desktop.menu.panel", panel);
            Frame(panel, DarkLine, Paper, 9);
            float left = panel.x + 9, inner = width - 18;
            if (chat)
            {
                ink.Text(new Rect(left + 2, panel.y + 5, inner - 60, 28), GameLanguage.Text($"{record.name}에게 말 걸기", $"Chat with {record.name}"), 15, Forest, true);
                if (Action("desktop.close", new Rect(panel.xMax - 58, panel.y + 5, 48, 25), GameLanguage.Text("닫기", "Close"))) desktop.ClosePanel();
                DrawChatInput(new Rect(left, panel.y + 37, inner, 34));
                if (focusDesktopChat && Event.current.type == EventType.Repaint)
                {
                    GUI.FocusControl("chat.input");
                    focusDesktopChat = false;
                }
                return;
            }
            if (Action("desktop.feed", new Rect(left, panel.y + 8, inner, 34), GameLanguage.Text("밥 주기", "Feed"), InteractionFree))
            { desktop.ClosePanel(); StartCare("feed"); }
            if (Action("desktop.snack", new Rect(left, panel.y + 47, inner, 34), GameLanguage.Text("간식 주기", "Give a Snack"), InteractionFree))
            { desktop.ClosePanel(); StartCare("snack"); }
            if (Action("desktop.chat", new Rect(left, panel.y + 86, inner, 34), GameLanguage.Text("대화하기", "Chat"), InteractionFree))
            { desktop.OpenChat(); focusDesktopChat = true; }
            if (Action("desktop.office", new Rect(left, panel.y + 125, inner, 35), GameLanguage.Text("업무 노트", "Work log"), InteractionFree))
                OpenOffice(true);
            if (Action("desktop.return", new Rect(left, panel.y + 166, inner, 37), GameLanguage.Text("마이홈으로 돌아가기", "Return Home"),
                !world.InteractionBusy, primary:true)) desktop.Leave();
        }
    }
}
