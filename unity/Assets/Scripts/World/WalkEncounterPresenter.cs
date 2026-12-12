using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // A private walk diorama uses the same recipe, growth stage and equipped items as the home buddy.
    // This component has no service reference. Playback only consumes the engine's recorded exchanges.
    internal sealed class WalkEncounterPresenter : MonoBehaviour
    {
        private const int Layer = 28;
        private const float EntryLength = .78f, RoundLength = .57f;
        private static readonly Vector3 BuddySpot = new Vector3(0, .025f, -1.5f);
        private static readonly Vector3 EnemySpot = new Vector3(0, .025f, 1.5f);
        private Camera homeView, view;
        private Light previousSun, fieldSun;
        private bool restoreHome;
        private RecipeBuddy buddy;
        private WildMonsterCatalog wild;
        private Mesh fieldMesh;
        private Material fieldPaint;
        private EncounterHud buddyLabel, wildLabel, rewardLabel;
        private Transform rewardAnchor;
        private PetCareEffects emotions;
        private bool celebrated;
        private DungeonBattleEffects effects;
        private string element;
        private float clock, settledAt;
        internal string ChoiceId { get; private set; }
        internal WildOutcome Result { get; private set; }
        internal bool Ready => clock >= EntryLength;
        internal bool Playing { get; private set; }
        internal Camera View => view;

        internal static WalkEncounterPresenter Open(Transform parent, Camera homeView, GameReply record, WalkEvent walk)
        {
            var root = new GameObject("Walk encounter");
            root.transform.SetParent(parent,false);
            root.transform.position = new Vector3(1450, 400, 1450);
            var stage = root.AddComponent<WalkEncounterPresenter>();
            try
            {
                stage.homeView=homeView;
                stage.Build(record, walk);
                if(homeView) { stage.restoreHome=homeView.enabled; homeView.enabled=false; }
                return stage;
            }
            catch
            {
                stage.Close();
                throw;
            }
        }

        private void Build(GameReply record, WalkEvent walk)
        {
            ChoiceId=walk.choiceId;
            element=record.adventure.element;
            BuildField();
            // Unity may select the strongest active directional as soon as it is created.
            // Capture the home sun before adding our light, even if the scene uses automatic selection.
            previousSun=RenderSettings.sun;
            fieldSun=HideoutWorld.MakeSun(transform,1<<Layer);
            fieldSun.transform.rotation=Quaternion.Euler(47,-38,0);
            fieldSun.intensity=1.2f;
            fieldSun.shadows=LightShadows.Soft;
            fieldSun.shadowStrength=.75f;
            fieldSun.shadowBias=.035f;
            fieldSun.shadowNormalBias=.12f;
            RenderSettings.sun=fieldSun;
            view=new GameObject("Trail camera").AddComponent<Camera>();
            view.transform.SetParent(transform,false);
            view.cullingMask=1<<Layer;
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=new Color32(184,215,201,255);
            view.fieldOfView=34f;
            view.nearClipPlane=.08f; view.farClipPlane=64f; view.depth=1f; view.allowHDR=false;
            FrameCamera();
            buddy=RecipeBuddy.Spawn(transform,record.recipeJson,record.species,Layer,true,record.adventure.stage,element);
            buddy.Equipment.Apply(record.adventure.wardrobe?.equippedIds,Layer);
            buddy.SetGround(BuddySpot,Vector3.up);
            buddy.Animator.ResetFacing(180f);
            buddy.Pose(.001f,Vector3.zero);
            wild=WildMonsterCatalog.Create(transform,Layer,walk.species,walk.element);
            wild.transform.localPosition=EnemySpot;
            // The source already depicts a three-quarter view facing the buddy. Keep a fixed
            // stage orientation so the model casts a stationary shadow as the camera moves.
            wild.transform.localRotation=Quaternion.Euler(0,-38,0);
            string matchup=walk.attackMultiplier>1 ? GameLanguage.Text("우리 공격 유리","Attack advantage") :
                walk.attackMultiplier<1 ? GameLanguage.Text("우리 공격 불리","Attack disadvantage") :
                GameLanguage.Text("우리 공격 보통","Neutral attack");
            string enemyName=walk.title+" · Lv. "+walk.level+"\n"+matchup;
            buddyLabel=EncounterStyle.Hud(buddy.transform,Layer,buddy.BodyHeight+.38f,record.name);
            wildLabel=EncounterStyle.Hud(wild.transform,Layer,wild.Height+.38f,enemyName);
            var buddyPlate=(RectTransform)buddyLabel.transform;
            buddyPlate.sizeDelta=new Vector2(Mathf.Clamp(36+(record.name?.Length??0)*21,96,260),58);
            buddyPlate.localScale*=.74f;
            wildLabel.transform.localScale*=.79f;
            wild.AddLabelBadge(wildLabel.transform);
            var emotionRoot=new GameObject("Trail emotions"){layer=Layer};
            emotionRoot.transform.SetParent(transform,false);
            emotions=emotionRoot.AddComponent<PetCareEffects>();
            effects=DungeonBattleEffects.Create(transform,Layer);
            Animate(0);
        }

        private void FrameCamera()
        {
            float extra=Mathf.Max(1f,1.18f/Mathf.Max(.42f,view.aspect));
            float reveal=1f-Mathf.SmoothStep(0,1,Mathf.Clamp01(clock/.9f));
            Vector3 focus=new Vector3(0,.71f,.35f*reveal);
            view.transform.localPosition=focus+new Vector3(4.65f,2.26f,-2.98f)*extra*(1f+.18f*reveal);
            view.transform.LookAt(transform.TransformPoint(focus),Vector3.up);
        }

        private Transform Prop(string name, Mesh mesh)
        {
            var obj=new GameObject(name) { layer=Layer };
            obj.transform.SetParent(transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=fieldPaint;
            return obj.transform;
        }

        private void BuildField()
        {
            var m=new DungeonMesh();
            var meadow=new Color32(155,190,139,255);
            var trail=new Color32(217,188,142,255);
            var grass=new Color32(91,145,106,255);
            m.Block(new Vector3(0,-.18f,0),60,.30f,60,meadow);
            // The path bends through the clearing. Both footprints land on the same continuous surface.
            for(int i=-15; i<15; i++)
            {
                float z=i*1.6f, next=z+1.6f;
                float x=.70f*Mathf.Sin(z*.31f), nx=.70f*Mathf.Sin(next*.31f);
                var a=new Vector3(x-1.05f,-.015f,z); var b=new Vector3(nx-1.05f,-.015f,next);
                var c=new Vector3(nx+1.05f,-.015f,next); var d=new Vector3(x+1.05f,-.015f,z);
                m.Face(a,b,c,trail); m.Face(a,c,d,trail);
            }
            for(int i=0; i<140; i++)
            {
                float z=(i*.75487766f%1f-.5f)*21f;
                float x=(i*.5698403f%1f-.5f)*17f;
                if(Mathf.Abs(x-.70f*Mathf.Sin(z*.31f))<1.19f) continue;
                var p=new Vector3(x,-.025f,z);
                for(int j=-1; j<=1; j++)
                    m.Limb(p+Vector3.right*.038f*j,p+new Vector3(.097f*j,.14f+.08f*(1-Mathf.Abs(j)),.045f),.048f,.02f,grass,3);
                if(i%6==0) m.Gem(p+Vector3.up*.18f,.13f,.11f,.13f,new Color32(255,231,171,255));
            }
            for(int i=0; i<18; i++)
            {
                float a=i*2.39996f;
                var p=new Vector3(Mathf.Cos(a)*(6.4f+i%3),-.03f,Mathf.Sin(a)*(7.9f+i%4));
                // Keep the diagonal foreground and its sightline open.
                if(p.x>1 && p.z<2) continue;
                float h=1.7f+i%4*.36f;
                m.Limb(p,p+Vector3.up*h,.34f,.74f,new Color32(131,100,74,255));
                m.Gem(p+Vector3.up*(h+.22f),2.1f,h,2.05f,i%2==0?grass:new Color32(118,164,115,255));
            }
            fieldMesh=m.Bake("Walk meadow");
            fieldPaint=EncounterStyle.Material(Color.white,true);
            Prop("Meadow and path",fieldMesh);
        }

        internal void Resolve(WildOutcome result)
        {
            if(result==null || result.choiceId!=ChoiceId || Result!=null) return;
            Result=result;
            settledAt=clock;
            Playing=true;
            if(result.outcome=="greet")
            {
                buddy.Animator.PlayHappyBounce(); buddy.Segments.Greet();
                emotions.Emit(PetCareEffects.Symbol.Heart, buddy.transform.position + Vector3.up * buddy.BodyHeight, view, .22f);
                emotions.Emit(PetCareEffects.Symbol.Heart, wild.transform.position + Vector3.up * wild.Height * .84f, view, -.23f);
            }
            if(result.maxHp>0) { buddyLabel.SetHealth(1); wildLabel.SetHealth(1); }
        }

        internal static string Rewards(WildOutcome result)
        {
            var items=new System.Collections.Generic.List<string>();
            if(result.xp>0) items.Add(GameLanguage.Text($"경험치 +{result.xp}",$"XP +{result.xp}"));
            if(result.food>0) items.Add(GameLanguage.Text($"일반 사료 +{result.food}",$"Food +{result.food}"));
            if(result.rareFood>0) items.Add(GameLanguage.Text($"맛있는 사료 +{result.rareFood}",$"Tasty food +{result.rareFood}"));
            return string.Join("   ·   ",items);
        }

        private void Update() { if(view) Animate(Mathf.Min(Time.unscaledDeltaTime,.15f)); }

        internal void Animate(float dt)
        {
            clock+=dt;
            FrameCamera();
            var p=EnemySpot;
            float entry=Mathf.Clamp01(clock/EntryLength);
            float jump=Mathf.Sin(entry*Mathf.PI)*.67f;
            p.y+=jump;
            p.z+=(1-entry)*.54f;
            float squash=.075f*Mathf.Cos(entry*2*Mathf.PI)*(1-entry);
            float bodyRoll=0, heroTravel=0, heroLift=0, flashEnemy=0, flashBuddy=0, enemySize=1;
            Vector3 heroVelocity=Vector3.zero;
            float idle=Mathf.Sin(clock*3.5f);
            wild.Figure.localPosition=Vector3.up*((wild.Species=="ghost" || wild.Species=="fairy") ? .055f*idle : 0);
            float smoke=Mathf.Clamp01((clock-.51f)/.56f);
            effects.BeginFrame(view);
            effects.Smoke(transform.TransformPoint(EnemySpot),smoke,wild.Height);
            if(Result!=null)
            {
                float elapsed=clock-settledAt;
                var turns=Result.turns;
                if(turns!=null && turns.Length>0)
                {
                    int index=Mathf.Min((int)(elapsed/RoundLength),turns.Length-1);
                    var turn=turns[index];
                    float phase=Mathf.Clamp01((elapsed-index*RoundLength)/RoundLength);
                    Vector3 hero=transform.TransformPoint(BuddySpot+Vector3.up*(buddy.BodyHeight*.55f));
                    Vector3 opponent=transform.TransformPoint(EnemySpot+Vector3.up*(wild.Height*.57f));
                    effects.Shot(hero,opponent,phase,element);
                    effects.Shot(opponent,hero,phase,wild.Element);
                    float impact=(phase-.63f)*RoundLength/InteractionJuiceController.HitDuration;
                    if(impact>=0 && impact<1)
                    {
                        if(turn.damage>0) { flashBuddy=1-impact; effects.Burst(hero,impact,RecipeBuddy.ElementTint(wild.Element)); }
                        if(turn.enemyDamage>0) { flashEnemy=1-impact; effects.Burst(opponent,impact,RecipeBuddy.ElementTint(element)); }
                    }
                    if(phase>=.63f)
                    {
                        buddyLabel.SetHealth(turn.hp/Result.maxHp);
                        wildLabel.SetHealth(turn.enemyHp/Result.maxEnemyHp);
                    }
                    if(elapsed<turns.Length*RoundLength)
                    {
                        heroTravel=.25f*Mathf.Sin(Mathf.Clamp01(phase/.64f)*Mathf.PI);
                        p.z-=heroTravel*.8f;
                        // A .12 second recoil moves away from the actual strike on each damaged side.
                        if(flashEnemy>0) p.z+=.25f*Mathf.Sin(flashEnemy*Mathf.PI);
                        if(flashBuddy>0) heroTravel-=.22f*Mathf.Sin(flashBuddy*Mathf.PI);
                        heroLift=turn.dodged ? .13f*Mathf.Sin(phase*Mathf.PI) : 0;
                        bodyRoll=turn.enemyDodged ? 12f*Mathf.Sin(phase*Mathf.PI) : 0;
                    }
                    else
                    {
                        float outro=elapsed-turns.Length*RoundLength;
                        if(!celebrated)
                        {
                            celebrated=true;
                            if(Result.outcome=="win")
                            {
                                buddy.Animator.PlayHappyBounce();
                                string gains=Rewards(Result);
                                if(gains.Length>0)
                                {
                                    rewardAnchor=new GameObject("Wild battle rewards").transform;
                                    rewardAnchor.SetParent(transform,false);
                                    rewardLabel=EncounterStyle.Hud(rewardAnchor,Layer,0,gains);
                                }
                            }
                            if(Result.outcome=="lose") buddy.Animator.PlaySurprisedShake();
                        }
                        if(Result.outcome=="win")
                        {
                            float collapse=Mathf.SmoothStep(0,1,Mathf.Clamp01(outro/.50f));
                            enemySize=1-collapse;
                            bodyRoll=collapse*47;
                            effects.Smoke(transform.TransformPoint(EnemySpot),Mathf.Clamp01(outro/.80f),wild.Height);
                            wildLabel.gameObject.SetActive(false);
                            if(rewardLabel)
                            {
                                rewardAnchor.localPosition=BuddySpot+Vector3.up*(buddy.BodyHeight+.81f+Mathf.Min(.23f,outro*.48f));
                                rewardAnchor.localScale=Vector3.one*(1+.19f*Mathf.Sin(Mathf.Clamp01(outro/.46f)*Mathf.PI));
                                rewardLabel.Face(view);
                            }
                        }
                        Playing=Result.outcome=="win" && outro<.93f;
                    }
                }
                else
                {
                    float f=Mathf.Clamp01(elapsed/.9f);
                    if(Result.outcome=="greet") bodyRoll=Mathf.Sin(f*2*Mathf.PI)*13f;
                    else
                    {
                        heroTravel=-5.4f*Mathf.SmoothStep(0,1,f);
                        if(f<1) heroVelocity=Vector3.back*5f;
                        else buddy.gameObject.SetActive(false);
                    }
                    if(f>=1) Playing=false;
                }
            }
            effects.EndFrame();
            buddy.SetGround(BuddySpot+Vector3.forward*heroTravel,Vector3.up);
            buddy.SetPresentation(heroLift,0f);
            if(buddy.gameObject.activeSelf) buddy.Pose(dt,heroVelocity);
            wild.transform.localPosition=p;
            wild.Figure.localRotation=Quaternion.Euler(0,0,bodyRoll);
            wild.transform.localScale=Vector3.one*enemySize;
            wild.Figure.localScale=new Vector3(1+squash,1-squash+idle*.014f,1+squash);
            wild.Drift(view,clock);
            EncounterStyle.Flash(wild.Figure,flashEnemy);
            EncounterStyle.Flash(buddy.transform,flashBuddy);
            emotions.Step(dt,view);
            if(buddy.gameObject.activeSelf) buddyLabel.Face(view);
            if(wildLabel.gameObject.activeSelf) wildLabel.Face(view);
        }

        internal void Close() { gameObject.SetActive(false); Destroy(gameObject); }
        private void OnDisable()
        {
            if(restoreHome && homeView) homeView.enabled=true;
            if(fieldSun)
            {
                fieldSun.enabled=false;
                RenderSettings.sun=previousSun;
            }
            restoreHome=false;
        }
        private void OnDestroy()
        {
            if(fieldMesh) Destroy(fieldMesh);
            if(fieldPaint) Destroy(fieldPaint);
        }
    }
}
