using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    internal sealed class VillageNpcInteractable : MonoBehaviour
    {
        private RecipeBuddy actor;
        private BoxCollider pickArea;
        private CanvasGroup prompt;
        private Text caption;
        private VillageRole role;
        private HideoutPaths paths;
        private Vector2 position;
        private List<Vector2> route;
        private Vector2[] stops;
        private int nextStop;
        private float rest, greeting;
        private string line;

        internal VillageRole Role => role;
        internal Vector2 Position => position;
        internal bool HasActor => actor;
        internal string Title => GameLanguage.Text(Korean[(int)role],English[(int)role]);
        private static readonly string[] Korean={"목수 토리","재봉사 루나","대장 브람","촌장 올리버","마을 게시판","차원문"};
        private static readonly string[] English={"Tori the Carpenter","Luna the Tailor","Captain Bram","Mayor Oliver","Notice Board","Dungeon Portal"};
        private static readonly string[] HelloKo={"어서 와! 집에 어울릴 가구를 골라 봐.","실과 보석이 준비됐어. 한번 걸쳐 볼래?",
            "어느 길로 갈까? 산책길과 던전 지도를 챙겼어."};
        private static readonly string[] HelloEn={"Welcome! Pick something for your home.","Threads and gems are ready. Try something on!",
            "Where to? I've packed the walking journal and dungeon map."};
        private static readonly string[] AdviceKo={"돌봄 뒤에는 공책에서 성장 조건을 살펴보렴.","오늘의 행운은 산책길에 있단다. 천천히 둘러보렴.",
            "오늘도 잘 왔구나. 버디와 쉬어 가는 날도 필요하지.","게시판의 오늘 선물을 확인했니?","지금 입은 장신구도 성장 앨범에서 살펴볼 수 있단다."};
        private static readonly string[] AdviceEn={"After caring for your buddy, check its growth goals in the journal.","Today's luck awaits along the walking path. Take your time.",
            "Good to see you. A quiet day with your buddy counts, too.","Have you checked today's gift on the board?","The growth album lets you revisit the stages of your buddy's life."};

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
            if(worn[kind].Length>0) actor.Equipment.Apply(new[]{worn[kind]},0);
        }

        private void MakePrompt(Font font,float height)
        {
            var node=new GameObject("Talk prompt",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));
            var rect=(RectTransform)node.transform;rect.SetParent(transform,false);rect.localPosition=Vector3.up*height;
            rect.sizeDelta=new Vector2(230,58);rect.localScale=Vector3.one*.008f;
            node.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;node.GetComponent<Canvas>().sortingOrder=30;
            prompt=node.GetComponent<CanvasGroup>();prompt.alpha=0;prompt.blocksRaycasts=false;prompt.interactable=false;
            var paper=new GameObject("Paper",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
            Stretch(paper.rectTransform,rect);paper.color=new Color(.16f,.22f,.19f,.94f);paper.raycastTarget=false;
            caption=new GameObject("Caption",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text)).GetComponent<Text>();
            Stretch(caption.rectTransform,rect);caption.font=font;caption.fontSize=22;
            caption.color=new Color(1,.94f,.78f);caption.alignment=TextAnchor.MiddleCenter;caption.raycastTarget=false;
            caption.resizeTextForBestFit=true;caption.resizeTextMinSize=13;caption.resizeTextMaxSize=22;
            node.SetActive(false);
        }

        private static void Stretch(RectTransform child,RectTransform parent)
        {
            child.SetParent(parent,false);child.anchorMin=Vector2.zero;child.anchorMax=Vector2.one;
            child.offsetMin=Vector2.zero;child.offsetMax=Vector2.zero;
        }

        internal bool Hit(Ray ray,out float distance)
        {
            bool hit=pickArea.Raycast(ray,out var result,200);distance=result.distance;return hit;
        }

        internal void Greet()
        {
            greeting=role==VillageRole.Mayor?5.5f:1.1f;
            if(role==VillageRole.Mayor)
            {
                int i=Random.Range(0,AdviceEn.Length);line=GameLanguage.Text(AdviceKo[i],AdviceEn[i]);
            }
            else line=HasActor?GameLanguage.Text(HelloKo[(int)role],HelloEn[(int)role]):Title;
            if(actor) actor.Animator.PlayHappyBounce();
        }

        internal void Tick(float dt,Vector2 player,Camera camera,bool near)
        {
            if(actor)
            {
                if(near || greeting>0) actor.Animator.Face(new Vector3(player.x-position.x,0,position.y-player.y),dt);
                actor.Pose(dt,Vector3.zero);
            }
            greeting=Mathf.Max(0,greeting-dt);
            float alpha=Mathf.MoveTowards(prompt.alpha,near||greeting>0?1:0,dt*5.5f);
            prompt.alpha=alpha;
            if(alpha<=0) { if(prompt.gameObject.activeSelf) prompt.gameObject.SetActive(false); return; }
            if(!prompt.gameObject.activeSelf) prompt.gameObject.SetActive(true);
            var rect=(RectTransform)prompt.transform;
            rect.rotation=camera.transform.rotation;
            bool speaking=greeting>0 && HasActor;
            rect.sizeDelta=speaking?new Vector2(360,86):new Vector2(230,58);
            string text=speaking?line:Title+"\n"+(HasActor?GameLanguage.Text("[F] 대화","[F] Talk"):GameLanguage.Text("[F] 열기","[F] Open"));
            if(caption.text!=text) caption.text=text;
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
            }
            var d=position-old;
            actor.Pose(dt,dt>0?new Vector3(d.x,0,-d.y)/dt:Vector3.zero);
        }
    }
}
