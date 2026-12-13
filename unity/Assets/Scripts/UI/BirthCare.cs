using System;
using System.Threading.Tasks;
using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private static readonly string[] CareActions = { "feed", "snack", "pet", "play", "sleep" };
        private static readonly string[] CareLabelsKo = { "밥 주기", "간식 주기", "쓰다듬기", "놀아주기", "재우기" };
        private static readonly string[] CareLabelsEn = { "Feed", "Snack", "Pet", "Play", "Sleep" };
        private PetSpeechBubbleUI bubble;
        private GameRequest pendingInteraction, retryInteraction;
        private string chatInput = "", interactionError = "", lastLine = "";
        private bool committing;
        private bool InteractionFree => pendingInteraction == null;

        private GameRequest Interaction(string op) => new GameRequest {
            op = op, draftId = record.draftId, notebookId = notebookId, requestId = Guid.NewGuid().ToString("N")
        };

        private void StartCare(string action)
        {
            if (!InteractionFree || world == null || settingsOpen || resetOpen || IsBusy) return;
            var request = Interaction("care");
            request.action = action;
            if (retryInteraction?.action == action) request = retryInteraction;
            pendingInteraction = request;
            if (!world.BeginCare(action, () => _ = CommitInteraction(request)))
            {
                pendingInteraction = null;
                interactionError = GameLanguage.Text("여기서는 자리가 좁아요. 버디를 조금 옮긴 뒤 다시 눌러 주세요.", "There's too little room here. Move your buddy and try again.");
                bubble.Say(interactionError);
                return;
            }
            retryInteraction = null;
            interactionError = "";
        }

        private void CancelPresentation()
        {
            if (!committing && pendingInteraction?.op == "care")
            {
                pendingInteraction = null;
                interactionError = GameLanguage.Text("버디가 목적지에 닿지 못했어요. 자리를 옮겨 다시 시도해 주세요.", "Your buddy couldn't get there. Move to another spot and try again.");
                if (bubble) bubble.Say(interactionError);
            }
        }

        private void StartChat()
        {
            string message = chatInput.Trim();
            if (!InteractionFree || message.Length == 0 || world == null) return;
            var request = Interaction("chat");
            request.message = message;
            if (retryInteraction?.message == message) request = retryInteraction;
            pendingInteraction = request;
            retryInteraction = null;
            interactionError = "";
            world.StartChatPresentation();
            bubble.Thinking();
            _ = CommitInteraction(request);
        }

        private async Task CommitInteraction(GameRequest request)
        {
            if (committing || pendingInteraction != request) return;
            committing = true;
            var target = world;
            bool needsNewRequest = false;
            try
            {
                await Task.Yield();
                GameReply reply = await GameBridge.CallAsync(request);
                if (this == null || target == null || world != target || pendingInteraction != request) return;
                needsNewRequest = reply.needsNewRequest;
                if (!reply.ok) throw new InvalidOperationException(reply.error);
                if (reply.care != null) record.care = reply.care;
                if (reply.adventure != null) SyncAdventureView(reply.adventure);
                lastLine = reply.line ?? "";
                if (request.op == "care") target.FinishCare(reply.accepted);
                else if (reply.accepted)
                {
                    chatInput = "";
                    target.TalkReaction(lastLine, record.care?.bond ?? 0);
                }
                bubble.Say(reply.basicReply && !BasicMode ? GameLanguage.Text("기본 모드 · ","Basic mode · ") + lastLine : lastLine);
            }
            catch (Exception ex)
            {
                if (this == null || target == null || world != target || pendingInteraction != request) return;
                retryInteraction = needsNewRequest ? null : request;
                interactionError = string.IsNullOrWhiteSpace(ex.Message) ? GameLanguage.Text("공책의 응답을 읽지 못했어요.", "Couldn't read the notebook's response.") : ex.Message;
                if (request.op == "care") target.FinishCare(false);
                bubble.Say(interactionError);
            }
            finally
            {
                if (pendingInteraction == request) pendingInteraction = null;
                committing = false;
            }
        }

        // The longest inline caption fits at size 11. Stack before it drops
        // below 9 physical pixels, using the same breakpoint in both languages.
        private bool StackCareIcons => 11 * scale < 9;

        private void DrawCareDesk(float pad)
        {
            bool workshop = world.Zone == "room";
            bool stacked = workshop && StackCareIcons;
            float width = Mathf.Min(workshop ? vw*.89f : vw-2*pad, 464), gap=5;
            float row = stacked ? 53 : 32, chatHeight = stacked ? 42 : 35;
            float height = row + 7 + chatHeight + 2;
            homeHint = new Rect((vw-width)/2,vh-pad-height,width,height);
            float cell = (width - (CareActions.Length-1)*gap) / CareActions.Length;
            if (workshop)
            {
                HudPanel(new Rect(homeHint.x, homeHint.y, width, row));
                var divider = Color.Lerp(Hud.Face, Hud.Gold, .3f);
                for (int i=1; i<CareActions.Length; i++)
                {
                    float x = homeHint.x + i*(cell+gap) - gap*.5f;
                    Fill(new Rect(x-.5f,homeHint.y+row*.23f,1,row*.5f), divider, .5f);
                }
            }
            for (int i=0;i<CareActions.Length;i++)
            {
                string label = GameLanguage.Text(CareLabelsKo[i], CareLabelsEn[i]);
                string caption = workshop || GameLanguage.English ? label :
                    CareActions[i] switch { "feed" => "밥", "snack" => "간식", "play" => "놀기", _ => label };
                if (HudButton("care."+CareActions[i], new Rect(homeHint.x+i*(cell+gap),homeHint.y,cell,row),
                    (HudIcon)((int)HudIcon.Meal+i),caption,label,InteractionFree,grouped:workshop)) StartCare(CareActions[i]);
            }
            var chat = new Rect(homeHint.x+16,homeHint.y+row+7,width-32,chatHeight);
            DrawChatInput(chat,true);
            string notice = !string.IsNullOrEmpty(interactionError) ? interactionError :
                pendingInteraction?.op == "chat" ? GameLanguage.Text("버디가 답장을 쓰고 있어요…","Your buddy is writing back…") : "";
            if (notice.Length > 0)
            {
                var line = new Rect(homeHint.x,homeHint.y-41,width,35);
                HudPanel(line);
                ink.HudText(Inset(line,4),notice,12,Hud.Text,anchor:TextAnchor.MiddleCenter,wrap:true);
            }
        }

        private void DrawChatInput(Rect area,bool home = false)
        {
            bool workshop = home && world.Zone == "room";
            float unit = workshop ? area.height / 35 : 1;
            float tail = home ? 82*unit : 69;
            Rect field = new Rect(area.x, area.y, area.width-tail,area.height);
            bool focused = GUI.GetNameOfFocusedControl() == "chat.input";
            var e = Event.current;
            if (focused && ((e.type == EventType.MouseDown && !field.Contains(e.mousePosition)) ||
                (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && Input.compositionString.Length == 0)))
            {
                GUIUtility.keyboardControl = 0;
                if (e.type == EventType.KeyDown) e.Use();
                focused = false;
            }
            bool submit = GUI.enabled && focused && InteractionFree && e.type == EventType.KeyDown &&
                (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && Input.compositionString.Length == 0;
            if (submit) e.Use();
            bool previous = GUI.enabled;
            GUI.enabled = previous && InteractionFree;
            if (home)
            {
                Register("chat.input",field);
                GUI.SetNextControlName("chat.input");
                HudPanel(area, focused, true);
                if (workshop)
                    Fill(new Rect(area.xMax-46*unit, area.y+8*unit, 1, area.height-16*unit), Hud.Track, .5f);
                var style = ink.Style(Mathf.RoundToInt(14*unit), sansOnly:true);
                style.normal.textColor = style.focused.textColor = Hud.Text;
                chatInput = GUI.TextField(new Rect(field.x+14,field.y,field.width-18,field.height),chatInput,300,style);
            }
            else chatInput = SettingField("chat.input",field,chatInput,300);
            if (chatInput.Length == 0 && !focused)
            {
                var hint = GameLanguage.Text("버디에게 말 걸기…", "Talk to your buddy…");
                var line = new Rect(field.x + 13, field.y-1, field.width - 23, field.height);
                if (home) ink.HudText(line, hint, Mathf.RoundToInt(13*unit), Hud.Hint, bold:workshop);
                else ink.Text(line, hint, 14, Dim);
            }
            GUI.enabled = previous;
            bool canSend = InteractionFree && !string.IsNullOrWhiteSpace(chatInput);
            bool send = home ? HudButton("chat.send",new Rect(field.xMax+2,area.y+3,32*unit,area.height-6),
                    HudIcon.Send,"",GameLanguage.Text("보내기","Send"),canSend,grouped:workshop)
                : Action("chat.send",new Rect(field.xMax+5,area.y,64,area.height),GameLanguage.Text("보내기","Send"),canSend,primary:true);
            if (home && HudButton("chat.history",new Rect(area.xMax-43*unit,area.y+3,36*unit,area.height-6),
                HudIcon.Speech,"",GameLanguage.Text("대화 기록","Chat history"),InteractionFree,grouped:workshop))
                OpenMemoryPage(3,true);
            if (send || submit) StartChat();
        }
    }
}
