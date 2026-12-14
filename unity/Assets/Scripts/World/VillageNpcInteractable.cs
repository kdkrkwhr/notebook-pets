using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    // Hours are expressed in the service's daily clock. F6 only previews the lighting.
    internal static class VillageHours
    {
        internal static string Key(VillageRole role) => role switch {
            VillageRole.Mayor => "oliver", VillageRole.Tailor => "luna", VillageRole.Carpenter => "tori",
            VillageRole.Captain => "bram", _ => null
        };

        internal static string Name(string id) => id switch {
            "oliver" => GameLanguage.Text("올리버","Oliver"), "luna" => GameLanguage.Text("루나","Luna"),
            "tori" => GameLanguage.Text("토리","Tori"), "bram" => GameLanguage.Text("브람","Bram"), _ => ""
        };

        internal static bool Orders(string id,int hour) =>
            id=="luna" && (hour<10 || hour>=21) || id=="tori" && (hour<7 || hour>=19);

        internal static string Now(string id,int hour)
        {
            if (Orders(id,hour)) return GameLanguage.Text("무인 주문", "Self-service");
            bool morning = hour<12;
            bool evening = hour>=18 || hour<6;
            return id switch {
                "tori" => morning ? GameLanguage.Text("목재 고르기","Selecting timber") : GameLanguage.Text("가구 제작","Making furniture"),
                "luna" => hour<15 ? GameLanguage.Text("의상 피팅","Fittings") : GameLanguage.Text("자수 작업","Embroidery"),
                "oliver" => evening ? GameLanguage.Text("축제 일지","Festival journal") :
                    morning ? GameLanguage.Text("광장 순찰","Plaza rounds") : GameLanguage.Text("업무 접수","Taking requests"),
                _ => evening ? GameLanguage.Text("별자리 관측","Stargazing") :
                    morning ? GameLanguage.Text("길 안내","Trail guide") : GameLanguage.Text("탐험 훈련","Training")
            };
        }
    }

    internal sealed class VillageNpcInteractable : MonoBehaviour
    {
        private RecipeBuddy actor;
        private BoxCollider pickArea;
        private CanvasGroup prompt;
        private Text caption, actionText;
        private PetBalloonPaper paper;
        private RectTransform key;
        private float promptAge;
        private bool showingLine;
        private Camera promptView;
        private float promptHeight;
        private VillageRole role;
        private HideoutPaths paths;
        private Vector2 position;
        private List<Vector2> route;
        private Vector2[] stops;
        private int nextStop;
        private float rest, greeting;
        private string line;
        private int hour = -1;
        private bool hosting;
        private float shiftTimer;
        private bool Ordering => hour>=0 && VillageHours.Orders(VillageHours.Key(role),hour);

        internal void SetShift(int time,string host)
        {
            hour=time;
            hosting = host == VillageHours.Key(role);
            shiftTimer = .7f+(int)role;
        }

        private void WorkShift(float dt)
        {
            if (hour<0) return;
            bool night = hour<6 || hour>=18;
            float turn = hour<12 ? -.51f : .51f;
            if (Ordering)
                actor.Animator.Face(new Vector3(-turn,0,-1),dt);
            else if (role==VillageRole.Captain)
                actor.Animator.Face(new Vector3(night?-.9f:.94f,0,-.55f),dt);
            else actor.Animator.Face(new Vector3(turn,0,-1),dt);
            shiftTimer-=dt;
            if (shiftTimer>0) return;
            shiftTimer = 8f+(int)role;
            if (Ordering) actor.Animator.PlayCare("sleep",5.4f);
            else if (role==VillageRole.Captain && !night) actor.Animator.PlayHappyBounce();
            else if (role==VillageRole.Mayor && !night || hosting) actor.Animator.Listen();
            else actor.Animator.Nod();
        }

        internal VillageRole Role => role;
        internal Vector2 Position => position;
        internal bool HasActor => actor;
        internal Vector3 Feet => transform.localPosition + (actor ? actor.transform.localPosition : Vector3.zero);
        internal string Title => GameLanguage.Text(Korean[(int)role],English[(int)role]);
        private static readonly string[] Korean={"목수 토리","재봉사 루나","대장 브람","촌장 올리버","마을 게시판","차원문"};
        private static readonly string[] English={"Tori the Carpenter","Luna the Tailor","Captain Bram","Mayor Oliver","Notice Board","Dungeon Portal"};

        internal static VillageNpcInteractable Create(Transform parent,VillageRole role,Vector2 at,Font font)
        {
            var site=Make(parent,English[(int)role],at);
            site.role=role;
            bool npc=(int)role<4;
            if(npc) site.MakeActor((int)role);
            var size=npc ? new Vector3(.88f,1.48f,.83f) :
                role==VillageRole.Board ? new Vector3(1.5f,1.87f,.36f) : new Vector3(2.28f,2.49f,.53f);
            site.pickArea=site.gameObject.AddComponent<BoxCollider>();
            site.pickArea.size=size;site.pickArea.center=Vector3.up*(size.y*.5f);site.pickArea.isTrigger=true;
            site.MakePrompt(font, size.y + (npc ? .66f : .20f));
            return site;
        }

        private static VillageNpcInteractable Make(Transform parent,string name,Vector2 at)
        {
            var npc=new GameObject(name).AddComponent<VillageNpcInteractable>();
            npc.transform.SetParent(parent,false);
            npc.position=at;
            npc.transform.localPosition=VillageLayout.Ground(at);
            return npc;
        }

        internal static VillageNpcInteractable Resident(Transform parent,Vector2 at,int variant,HideoutPaths paths)
        {
            var npc=Make(parent,"Village resident "+(variant+1),at);npc.paths=paths;npc.MakeActor(4+variant);
            npc.stops=variant==0 ? new[]{new Vector2(13.6f,.2f),new Vector2(16.6f,-.8f),new Vector2(19.8f,.45f),at} :
                new[]{new Vector2(18.3f,3.5f),new Vector2(16.4f,4.2f),new Vector2(20.3f,5.2f),at};
            if(variant==1) System.Array.Reverse(npc.stops);
            npc.rest=variant*.8f;
            return npc;
        }

        private void MakeActor(int kind)
        {
            string[] species={"mammal","mammal","dragon","bird","plant","mammal"};
            string[] body={"ChibiBiped","ChibiBiped","ChibiBiped","WingedFloater","RoundMascot","QuadrupedCute"};
            string[] head={"BearEars","RabbitEars","BabyHorns","CrestFin","SproutLeaf","CatEars"};
            string[] back={"None","None","BackSpines","AngelWings","None","None"};
            string[] tail={"BunnyTail","BunnyTail","DragonTail","None","None","CatTail"};
            string[] main={"#A9734C","#D7BABA","#688A85","#797A9A","#93B582","#D99864"};
            string[] trim={"#E9BC80","#925C82","#BF8146","#EDC890","#EFC67B","#775143"};
            string[] worn={"traveler-hat","red-scarf","traveler-cape","clockwork-locket","",""};
            var design=new JObject { ["baseBody"]=body[kind],["headPart"]=head[kind],["backPart"]=back[kind],["tailPart"]=tail[kind],
                ["primaryColor"]=main[kind],["accentColor"]=trim[kind],["marking"]=kind==5?"Stripes":"BellyPatch",
                ["sourceSpecies"]=species[kind],["sourceElement"]="nature" };
            var recipe=new JObject { ["gait"]="biped",["parts"]=new JArray(new JObject{["name"]="Body",["joint"]="body",
                ["shape"]="oval",["color"]=main[kind],["p"]=new JArray(0,.5,0),["s"]=new JArray(.8,1,.8)}),
                ["designSource"]="modular-v1",["modular"]=design };
            actor=RecipeBuddy.Spawn(transform,recipe.ToString(),species[kind],0,true,1,"nature");
            actor.transform.localScale=Vector3.one*(kind>=4?.65f:1f);
            actor.Animator.ResetFacing(kind%2==0?-18:12);
            actor.Animator.StaggerIdle(kind);
            PlaceActor();
            if(worn[kind].Length>0) actor.Equipment.Apply(new[]{worn[kind]},0);
        }

        private void PlaceActor()
        {
            // The pick box and saved route remain on the nominal terrain, just
            // like the player. Only the feet and their shadow follow the paving.
            actor.SetGround(Vector3.up * VillageLayout.PavingRise(position), VillageLayout.Normal(position.x));
        }

        private void MakePrompt(Font font, float height)
        {
            var node = new GameObject("Talk prompt", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var rect = (RectTransform)node.transform;
            rect.SetParent(transform, false);
            var canvas = node.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            prompt = node.GetComponent<CanvasGroup>();
            prompt.alpha = 0;
            prompt.blocksRaycasts = prompt.interactable = false;
            promptHeight = height;
            // Layout at double resolution for crisp glyphs at 1080p, including Hangul.
            paper = Add<PetBalloonPaper>("Paper", rect);
            paper.Style = PetBalloonPaper.Finish.Parchment;
            caption = Label("Caption", rect, 46, new Color32(60,35,21,255));
            var keycap = Add<PetBalloonPaper>("Keycap", rect);
            keycap.Style = PetBalloonPaper.Finish.Keycap;
            key = keycap.rectTransform;
            key.anchorMin = key.anchorMax = Vector2.one * .5f;
            key.sizeDelta = new Vector2(59, 56);
            key.anchoredPosition = new Vector2(-57,-30);
            var letter = Label("Shortcut", key, 39, new Color32(255,247,218,255));
            letter.rectTransform.anchoredPosition = Vector2.up * 2;
            actionText = Label("Action", rect, 39, new Color32(106,57,26,255));
            var action = actionText.rectTransform;
            action.anchorMin = action.anchorMax = Vector2.one * .5f;
            action.sizeDelta = new Vector2(121, 62);
            action.anchoredPosition = new Vector2(40,-29);
            letter.text = "F";
            node.SetActive(false);

            T Add<T>(string label, RectTransform parent) where T : Graphic
            {
                var graphic = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(T)).GetComponent<T>();
                graphic.raycastTarget = false;
                var child = graphic.rectTransform;
                child.SetParent(parent, false);
                child.anchorMin = Vector2.zero;
                child.anchorMax = Vector2.one;
                child.offsetMin = child.offsetMax = Vector2.zero;
                return graphic;
            }

            Text Label(string label, RectTransform parent, int size, Color color)
            {
                var text = Add<Text>(label, parent);
                text.font = font;
                text.fontSize = size;
                text.fontStyle = FontStyle.Bold;
                text.color = color;
                text.supportRichText = false;
                text.alignment = TextAnchor.MiddleCenter;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 24;
                text.resizeTextMaxSize = size;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                return text;
            }
        }

        internal bool Hit(Ray ray,out float distance)
        {
            bool hit=pickArea.Raycast(ray,out var result,200);distance=result.distance;return hit;
        }

        internal string Greeting(int level, bool hasGear, bool affordable, bool eligibleTip, string recommendedItem = null)
        {
            if (Ordering)
                return role==VillageRole.Tailor ? GameLanguage.Text("루나의 무인 옷장 · 시착과 주문은 언제든 가능해요.", "Luna’s after-hours wardrobe. Try on or order anytime.")
                    : GameLanguage.Text("토리의 무인 가구점 · 주문한 가구는 보관함으로 보내 드려요.", "Tori’s self-service counter. Orders go to home storage.");
            if (hosting && !eligibleTip && role != VillageRole.Tailor)
                return role switch {
                    VillageRole.Carpenter => GameLanguage.Text("오늘은 정원 축제야! 텃밭을 돌봐 줄래?", "Garden festival today! Could you tend the plot?"),
                    VillageRole.Captain => GameLanguage.Text("별빛 축제다! 다락에서 별을 관측해 보게.", "Starlight festival! Watch the stars from your attic."),
                    _ => GameLanguage.Text("독서 축제란다. 2층에서 책을 골라 보렴.", "It's the reading festival! Pick a book upstairs.")
                };
            switch (role)
            {
                case VillageRole.Carpenter:
                    return GameLanguage.Text("어서 와! 오두막에 놓을 가구를 보러 왔니?", "Welcome! Looking for furniture for your place?");
                case VillageRole.Tailor:
                    if (affordable && !string.IsNullOrEmpty(recommendedItem))
                        return GameLanguage.Text($"‘{recommendedItem}’ 어때? 지금 가진 코인으로 살 수 있어. 한번 입어 봐!",
                            $"Try the {recommendedItem}! You've got enough coins for it.");
                    if (affordable)
                        return GameLanguage.Text("지금 가진 코인으로 살 수 있는 장신구가 있어. 입어 볼래?", "I've got a piece within your budget. Want to try it on?");
                    if (recommendedItem == null)
                        return GameLanguage.Text("우리 가게 장신구를 다 모았네! 오늘은 뭘 입어 볼까?", "You've collected every piece! What would you like to try on today?");
                    return GameLanguage.Text("피팅은 무료야! 코인이 더 필요하면 올리버와 함께 일해 봐.",
                        "Try things on for free! If you need more coins, visit Oliver for work.");
                case VillageRole.Captain:
                    return hasGear
                        ? GameLanguage.Text($"레벨 {level}에 장비도 갖췄군! 오늘은 어느 길로 갈까?", $"Level {level}, with gear ready! Which trail shall we take?")
                        : GameLanguage.Text($"레벨 {level}이군! 출발 전에 루나네서 장비도 살펴보게.", $"Level {level}! You can try on gear at Luna's before setting out.");
                default:
                    if (eligibleTip)
                        return GameLanguage.Text("맡은 일을 잘해 냈다고 들었단다! 팁을 챙겨 주마.", "I heard what a fine job you did! I've saved a tip for you.");
                    return GameLanguage.Text("일하러 왔구나! 오늘 버디에게 맡길 일을 함께 살펴보자.",
                        "Here for work? Let's find a job for your buddy.");
            }
        }

        internal string Farewell(bool completed)
        {
            if (Ordering) return completed ? GameLanguage.Text("주문을 받았어요. 수첩에서 확인하세요.", "Order received. Check your journal.")
                : GameLanguage.Text("언제든 다시 주문할 수 있어요.", "You can order again anytime.");
            switch (role)
            {
                case VillageRole.Carpenter:
                    return completed
                        ? GameLanguage.Text("잘 골랐어! 집에 놓으면 꼭 보여 줘.", "Good choice! I'd love to see where you put it.")
                        : GameLanguage.Text("천천히 골라도 돼. 올리버와 일해 코인을 모으면 또 들러!", "Take your time. A job with Oliver can earn coins for your next visit!");
                case VillageRole.Tailor:
                    return completed
                        ? GameLanguage.Text("잘 어울리는 걸 골랐네! 또 입어 보러 와.", "You picked a lovely piece! Come try on more anytime.")
                        : GameLanguage.Text("다음에 또 들러! 거울은 언제든 비워 둘게.", "Stop by again! There's always room by the mirror.");
                case VillageRole.Captain:
                    return GameLanguage.Text("길을 잃으면 수첩의 지도를 펴게. 행운을 비네!", "If you lose the trail, open your journal map. Safe travels!");
                default:
                    return completed
                        ? GameLanguage.Text("잘했구나! 오늘 받은 코인으로 버디와 좋은 시간 보내렴.", "Well done! Treat your buddy to something with those coins.")
                        : GameLanguage.Text("버디와 함께 또 오너라. 다음 이야기가 궁금하구나.", "Visit again with your buddy. I'd love to hear your next story.");
            }
        }

        internal void Say(string text, float duration, bool celebrate)
        {
            line=text;
            greeting=duration;
            actor.Segments.Greet();
            if (celebrate) actor.Animator.PlayHappyBounce();
            else actor.Animator.Nod();
        }

        internal void Tick(float dt,Vector2 player,Camera camera,bool near)
        {
            if(actor)
            {
                if(near || greeting>0) actor.Animator.Face(new Vector3(player.x-position.x,0,position.y-player.y),dt);
                else WorkShift(dt);
                actor.Pose(dt,Vector3.zero);
            }
            greeting = Mathf.Max(0, greeting-dt);
            bool visible = near || greeting > 0;
            bool speaking = greeting > 0 && HasActor;
            bool entering = visible && (prompt.alpha <= 0f || showingLine != speaking);
            prompt.alpha = Mathf.MoveTowards(prompt.alpha, visible ? 1f : 0f, dt*8f);
            if (prompt.alpha <= 0)
            {
                if (prompt.gameObject.activeSelf) prompt.gameObject.SetActive(false);
                return;
            }
            if (!prompt.gameObject.activeSelf) prompt.gameObject.SetActive(true);
            promptView = camera;
            promptAge = entering ? 0 : promptAge + dt;
            // Keep the departing text in place until the fade completes.
            if (!visible) return;
            if (entering)
            {
                showingLine = speaking;
                key.gameObject.SetActive(!speaking);
                actionText.gameObject.SetActive(!speaking);
                caption.rectTransform.offsetMin = new Vector2(32, speaking ? 14 : 75);
                caption.rectTransform.offsetMax = new Vector2(-32, -10);
            }
            caption.text = speaking ? line : Title;
            actionText.text = Ordering ? GameLanguage.Text("주문","Order") : HasActor ? GameLanguage.Text("대화","Talk") : GameLanguage.Text("열기","Open");
        }

        private void LateUpdate()
        {
            if (!promptView || !prompt || !prompt.gameObject.activeSelf) return;
            // Keep the paper on a camera-facing plane. Only its anchor lives in the
            // world, so a roof, portal, character or lantern can never cover the type.
            var rect = (RectTransform)prompt.transform;
            var anchor = transform.position + Vector3.up*promptHeight;
            var point = promptView.WorldToViewportPoint(anchor);
            float aspect = Mathf.Max(.25f, promptView.aspect);
            float scale = AtelierMotion.Bounce(promptAge, showingLine ? .14f : .35f);
            float unit = (showingLine ? .00062f : .00052f) * scale;
            float width = showingLine ? 1050 : GameLanguage.English ? 510 : 366;
            float height = showingLine ? 208 : 158;
            // Cap the full overshoot to keep even narrow windows inside the safe area.
            width = Mathf.Min(width, .83f * aspect / (showingLine ? .00066f : .00058f));
            rect.sizeDelta = new Vector2(width, height);
            float margin = width * unit * .5f + .026f * aspect;
            float x = Mathf.Clamp(point.x, margin / aspect, 1 - margin / aspect);
            float y = showingLine ? Mathf.Clamp(point.y, .815f, .836f) :
                Mathf.Clamp(point.y + .022f, .26f, .816f);
            var center = promptView.ViewportToWorldPoint(new Vector3(x,y,promptView.nearClipPlane+.25f));
            rect.SetPositionAndRotation(center, promptView.transform.rotation);
            rect.localScale = Vector3.one * (unit * 2f * promptView.orthographicSize);
            paper.SetTail((point.x-x) * aspect / unit, true);
        }

        internal void Stroll(float dt)
        {
            rest-=dt;
            if(rest<=0 && (route==null || route.Count==0))
            {
                route=paths.Route(position,stops[nextStop]);
                nextStop=(nextStop+1)%stops.Length;rest=2.3f;
            }
            var old=position;
            if(route!=null && route.Count>0)
            {
                position=Vector2.MoveTowards(position,route[0],.75f*dt);
                if((position-route[0]).sqrMagnitude<.00001f) {route.RemoveAt(0);if(route.Count==0) rest=1.8f;}
                transform.localPosition=VillageLayout.Ground(position);
                PlaceActor();
            }
            var d=position-old;
            actor.Pose(dt,dt>0?new Vector3(d.x,0,-d.y)/dt:Vector3.zero);
        }
    }
}
