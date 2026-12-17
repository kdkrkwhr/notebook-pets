using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class DungeonAutoExplorer
    {
        private sealed class FieldVisual
        {
            internal DungeonEnemyActor actor;
            internal Transform warning, countdown;
            internal float flash, fall, blast;
            internal int hp, wind;
        }

        internal bool Direct { get; private set; }
        internal DungeonField Field { get; private set; }
        internal readonly DungeonInputTape Tape = new DungeonInputTape();
        internal bool SavingField { get; set; }
        internal bool NeedsSave => Field != null && (Field.done || Tape.Full) && Phase == "field";
        internal Camera FieldCamera => view;
        internal Vector3 FieldPosition => buddy.transform.localPosition;
        internal int FieldTarget => Field?.InReach(pointedEnemy) ?? -1;
        internal string GuardianTitle => Field!=null && Field.boss ? visuals[0].actor.name : "";
        internal bool FieldInputOpen => Direct && !Paused && !SavingField && Field != null && !NeedsSave && Phase=="field";

        private FieldVisual[] visuals;
        private Transform attackRing, skillRing, targetRing;
        private Vector3 fieldForward, cameraPoint, cameraVelocity, castFrom;
        private float fieldClock, stepBank, footTime, castTime, burstTime, healTime, resultTime;
        private int heldMask, queuedMask, pointedEnemy, shotEnemy;
        private string guardianElement;

        private static Vector3 FieldPoint(int x, int z) => new Vector3(.01f*x,.035f,.01f*z);

        private void OpenField(ExpeditionState ex)
        {
            guardianElement = ex.bossElement;
            fieldForward = Vector3.forward;
            view.orthographic = true;
            view.transform.localRotation = Quaternion.Euler(47,0,0);
            attackRing = dungeon.FieldCircle("Reach", new Color(.75f,1,.88f,.57f),0,.012f);
            skillRing = dungeon.FieldCircle("Skill wave", new Color(.52f,1,.94f,.94f),.12f,.03f);
            targetRing = dungeon.FieldCircle("Selected", new Color(1,.85f,.39f),.13f,.075f);
            attackRing.gameObject.SetActive(false);
            skillRing.gameObject.SetActive(false);
            targetRing.gameObject.SetActive(false);
            if (ex.field != null) BindField(ex.field);
            FrameField(0,true);
        }

        internal void BindField(DungeonField authoritative)
        {
            // Keep the reply (and its saved tick) unchanged while predicting locally.
            Field = JsonUtility.FromJson<DungeonField>(JsonUtility.ToJson(authoritative));
            if (visuals == null)
            {
                var actors = dungeon.PopulateField(Field);
                visuals = new FieldVisual[actors.Length];
                for (int i=0;i<actors.Length;++i)
                {
                    visuals[i] = new FieldVisual {
                        actor=actors[i], hp=Field.foes[i].hp, wind=Field.foes[i].wind,
                        warning=dungeon.FieldCircle("Danger", new Color(1,.24f,.18f,.93f),.26f,.038f),
                        countdown=dungeon.FieldCircle("Impact", new Color(1,.8f,.45f,.94f),.14f,.035f)
                    };
                    visuals[i].warning.gameObject.SetActive(false);
                    visuals[i].countdown.gameObject.SetActive(false);
                }
            }
            Tape.Clear();
            SavingField=false;
            stepBank=0;
            Phase="field";
            buddy.SetGround(FieldPoint(Field.x,Field.z),Vector3.up);
            PlayerHp=Field.hp*.01f;
            if (Field.tick==0 && Field.trap>0)
            {
                heroFlash=.15f;
                damageNumbers.Hit(buddy.transform.position+Vector3.up*buddy.BodyHeight,Field.trap*.01f,true);
                AtelierAudio.Current?.Hit(false);
            }
            ClearFieldKeys();
            FrameField(0,true);
        }

        internal void ShowFieldResult(DungeonRun result)
        {
            run = result;
            Phase = "result";
            SavingField = false;
            Paused = false;
            PlayerHp = result.hp;
            EnemyHp = result.enemyHp;
            Tape.Clear();
            ClearFieldKeys();
            if (result.complete) AtelierAudio.Current?.Coin();
        }

        internal void SetFieldKeys(int held, int pressed, int preferred = -1)
        {
            if (!FieldInputOpen) return;
            heldMask = held;
            queuedMask |= pressed;
            if (preferred >= 0) pointedEnemy = preferred;
            else if (((held | queuedMask) & DungeonField.Attack)==0) pointedEnemy=-1;
        }

        internal void ClearFieldKeys()
        {
            heldMask=queuedMask=0;
            pointedEnemy=-1;
        }

        internal void PauseField(bool pause)
        {
            Paused=pause;
            ClearFieldKeys();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && Direct && Phase!="result") PauseField(true);
        }

        internal int PickTarget(Vector2 pixels)
        {
            if (Field == null) return -1;
            float best=Screen.height*.096f;
            int selected=-1;
            for(int i=0;i<visuals.Length;++i)
            {
                if (Field.foes[i].hp==0) continue;
                var mob=visuals[i].actor;
                Vector2 point = view.WorldToScreenPoint(mob.transform.position+Vector3.up*(mob.Height*.5f));
                float d = Vector2.Distance(pixels,point);
                if (d < best) { selected=i; best=d; }
            }
            return selected;
        }

        private void FieldStep(int input)
        {
            var f=Field;
            int hp=f.hp, oldX=f.x, oldZ=f.z, oldSwing=f.swing;
            bool locked=!f.Open, healed=f.spring;
            Tape.Append(input);
            f.Step(input);
            if (f.x!=oldX || f.z!=oldZ) fieldForward = new Vector3(f.x-oldX,0,f.z-oldZ).normalized;
            if (f.dash==26)
            {
                AtelierAudio.Current?.TurnFurniture();
                effects.Smoke(buddy.transform.position,.12f,buddy.BodyHeight);
            }
            if (f.pulse==64)
            {
                burstTime=.39f;
                AtelierAudio.Current?.Bubble();
            }
            if (f.swing==8 || f.swing==4 && oldSwing<=1)
            {
                castFrom = buddy.transform.position + Vector3.up*(buddy.FaceHeight*.82f);
                castTime=.22f;
                shotEnemy=-1;
            }
            for (int i=0; i<visuals.Length; ++i)
            {
                var v=visuals[i];
                var e=f.foes[i];
                if (v.wind>0 && e.wind==0 && e.hp>0) v.blast=.31f;
                v.wind=e.wind;
                if (e.hp >= v.hp) continue;
                var mob=v.actor;
                v.flash=.18f;
                if (e.hp<=0) v.fall=.36f;
                damageNumbers.Hit(mob.transform.position+Vector3.up*(mob.Height*.85f),(v.hp-e.hp)*.01f,false);
                if (f.pulse!=64)
                {
                    shotEnemy=i;
                    fieldForward=(mob.transform.position-buddy.transform.position).normalized;
                }
                v.hp=e.hp;
                shake=Mathf.Max(shake,f.boss ? .068f : .042f);
                AtelierAudio.Current?.Hit(f.boss);
            }
            if (f.hp < hp)
            {
                var head=buddy.transform.position+Vector3.up*buddy.BodyHeight;
                shake=.15f;
                heroFlash=.19f;
                reactions.Emit(PetCareEffects.Symbol.Star,head,view);
                damageNumbers.Hit(head,(hp-f.hp)*.01f,true);
                AtelierAudio.Current?.Hit(f.boss);
            }
            if (f.spring && !healed)
            {
                healTime=.85f;
                reactions.Emit(PetCareEffects.Symbol.Heart,buddy.transform.position+Vector3.up*buddy.BodyHeight,view);
            }
            if (locked && f.Open)
            {
                dungeon.SetFieldExit(true);
                AtelierAudio.Current?.Coin();
            }
            PlayerHp=f.hp*.01f;
        }

        private void AdvanceField(float frameTime)
        {
            float dt=Mathf.Clamp(frameTime,0,.20f);
            if (SavingField) return;
            fieldClock+=dt;
            dungeon.StepEffects(dt);
            effects.BeginFrame(view);
            if (FieldInputOpen)
            {
                stepBank+=dt;
                while (stepBank>=DungeonField.Seconds && !NeedsSave)
                {
                    stepBank-=DungeonField.Seconds;
                    int input=heldMask | queuedMask;
                    queuedMask=0;
                    if ((input&DungeonField.Attack)!=0) input|=(pointedEnemy+1)<<8;
                    FieldStep(input);
                }
            }
            if (Field==null)
            {
                buddy.Pose(dt,Vector3.zero,view);
            }
            else
            {
                PresentHero(dt);
                PresentTargets(dt);
                if (Phase=="result")
                {
                    resultTime+=dt;
                    if (run.complete)
                    {
                        dungeon.OpenChest(resultTime*2);
                        effects.Treasure(dungeon.Chest.position,Mathf.Repeat(resultTime*.75f,1f),run.itemIsRare);
                    }
                }
            }
            FrameField(dt);
            effects.EndFrame();
            reactions.Step(dt,view);
            damageNumbers.Step(dt,view);
        }

        private void PresentHero(float dt)
        {
            var f=Field;
            Vector3 prior=buddy.transform.localPosition;
            var next=FieldPoint(f.x,f.z);
            var dest=Vector3.Lerp(prior,next,1-Mathf.Exp(-dt*31));
            var motion=Vector3.ClampMagnitude((dest-prior)/Mathf.Max(.001f,dt),buddy.Speed);
            if ((next-dest).sqrMagnitude < .00008f) { dest=next; motion=Vector3.zero; }
            buddy.SetGround(dest,Vector3.up);
            bool result=Phase=="result", roll=f.dash>22 && !result;
            if (motion.sqrMagnitude>.04f && !buddy.Hovers && !roll)
            {
                footTime-=dt;
                if (footTime<=0)
                {
                    footTime=.24f;
                    AtelierAudio.Current?.Footstep(AtelierAudio.Surface.Bridge);
                }
            }
            buddy.Pose(dt,motion);
            if (result) buddy.Animator.Face(Vector3.back,dt);
            else if (castTime>0 || motion.sqrMagnitude<.01f) buddy.Animator.Face(fieldForward,dt);
            float jab=castTime>0 ? Mathf.Sin(Mathf.PI*castTime/.22f) : 0;
            float lift=roll ? .15f : .11f*jab;
            buddy.SetPresentation(lift,roll ? 17 : -11*jab+9*heroFlash/.19f);
            EncounterStyle.Flash(buddy.transform,Mathf.Clamp01(heroFlash/.19f));

            Vector3 floor=buddy.transform.position, p=floor+Vector3.up*(buddy.FaceHeight*.82f);
            bool aiming=!result && !f.Open && !f.rest;
            attackRing.gameObject.SetActive(aiming);
            if (aiming)
            {
                attackRing.position=floor+Vector3.up*.018f;
                attackRing.localScale=Vector3.one*(DungeonField.Reach*.01f);
            }
            skillRing.gameObject.SetActive(burstTime>0);
            if (burstTime>0)
            {
                float t=1-burstTime/.39f;
                skillRing.position=floor+Vector3.up*.052f;
                skillRing.localScale=Vector3.one*Mathf.Max(.01f,DungeonField.Burst*.01f*Mathf.Sqrt(t));
                effects.SkillImpact(p,t,element);
            }
            if (castTime>0)
            {
                Vector3 to=shotEnemy<0 ? castFrom+fieldForward*2.67f :
                    visuals[shotEnemy].actor.transform.position+Vector3.up*visuals[shotEnemy].actor.Height*.57f;
                effects.Shot(castFrom,to,.14f+.46f*(1-castTime/.22f),element);
            }
            if (healTime>0) effects.Aura(floor,1-healTime/.85f,new Color(.36f,1,.65f));
            if (f.dash>18 && !result) effects.Smoke(floor,(27-f.dash)/10f,buddy.BodyHeight);
            castTime=Mathf.Max(0,castTime-dt);
            burstTime=Mathf.Max(0,burstTime-dt);
            heroFlash=Mathf.Max(0,heroFlash-dt);
            healTime=Mathf.Max(0,healTime-dt);
        }

        private void PresentTargets(float dt)
        {
            var f=Field;
            int target=FieldTarget;
            targetRing.gameObject.SetActive(target>=0);
            EnemyHp=0;
            for (int i=0;i<visuals.Length;++i)
            {
                var v=visuals[i];
                var e=f.foes[i];
                var mob=v.actor;
                if (!mob.gameObject.activeSelf) continue;
                EnemyHp+=e.hp*.01f;
                bool alive=e.hp>0;
                v.warning.gameObject.SetActive(e.wind>0 && alive);
                v.countdown.gameObject.SetActive(e.wind>0 && alive);
                // A tall guardian's plate would pass behind the objective during the approach.
                // Its name and health stay pinned to the objective instead.
                mob.Hud.gameObject.SetActive(alive && !f.boss);
                if (!alive)
                {
                    v.fall=Mathf.Max(0,v.fall-dt);
                    effects.Burst(mob.transform.position+Vector3.up*.45f,1-v.fall/.36f,RecipeBuddy.ElementTint(element));
                    if (v.fall<=0) { mob.gameObject.SetActive(false); continue; }
                    mob.transform.localScale = Vector3.one*Mathf.SmoothStep(0,1,v.fall/.36f);
                }
                mob.transform.localPosition=Vector3.Lerp(mob.transform.localPosition,FieldPoint(e.x,e.z),1-Mathf.Exp(-dt*24));
                var pos=mob.transform.position;
                var delta=Vector3.ProjectOnPlane(pos-buddy.transform.position,Vector3.up);
                if (delta.sqrMagnitude>.015f && e.awake)
                    mob.transform.rotation=Quaternion.Slerp(mob.transform.rotation,Quaternion.LookRotation(delta),1-Mathf.Exp(-dt*12));
                var aim=scene.transform.TransformPoint(FieldPoint(e.aimX,e.aimZ))+Vector3.up*(.048f+.004f*i);
                if (e.wind>0)
                {
                    float radius=e.radius*.01f;
                    v.warning.position=aim;
                    v.warning.localScale=Vector3.one*radius;
                    v.countdown.position=aim+Vector3.up*.005f;
                    v.countdown.localScale=Vector3.one*(radius*Mathf.Clamp01(1-(e.wind-stepBank/DungeonField.Seconds)/e.warning)+.01f);
                }
                if (target==i)
                {
                    targetRing.position=pos+Vector3.up*.034f;
                    targetRing.localScale=Vector3.one*(f.boss ? 1.15f : .71f);
                }
                if (v.blast>0)
                {
                    effects.SkillImpact(aim+Vector3.up*.32f,1-v.blast/.31f,guardianElement);
                    if (e.role!=0) effects.Shot(pos+Vector3.up*mob.Height*.6f,aim,1-v.blast/.31f,guardianElement);
                    v.blast=Mathf.Max(0,v.blast-dt);
                }
                mob.Step(dt);
                mob.Pose(v.blast/.31f,v.flash/.18f,0);
                if (v.flash>0)
                    effects.Burst(pos+Vector3.up*(mob.Height*.52f),1-v.flash/.18f,RecipeBuddy.ElementTint(element));
                EncounterStyle.Flash(mob.Model,v.flash/.18f);
                v.flash=Mathf.Max(0,v.flash-dt);
                mob.Hud.SetHealth((float)e.hp/e.maximum);
                mob.Hud.Face(view);
            }
            if (f.Open && Phase=="field" || f.rest && !f.spring)
            {
                var beacon=FieldPoint(0,f.Open ? DungeonField.Gate : 0);
                effects.Aura(scene.transform.TransformPoint(beacon),Mathf.Repeat(fieldClock*.7f,1),new Color(.55f,1,.78f));
            }
        }

        private void FrameField(float dt,bool snap=false)
        {
            bool intro=Field==null, finish=Phase=="result";
            float aspect=Mathf.Max(.35f,view.aspect);
            float size=finish ? 3.35f : intro ? 6.7f : Field.boss ? 5.65f : 5.15f;
            size = Mathf.Max(size,Mathf.Min(8.2f,4.85f/aspect));
            view.orthographicSize=snap ? size : Mathf.Lerp(view.orthographicSize,size,1-Mathf.Exp(-dt*5));
            float x=buddy.transform.localPosition.x,z=buddy.transform.localPosition.z;
            Vector3 wanted = intro ? new Vector3(0,0,-2.45f) :
                finish ? new Vector3(x*.75f,.08f,z-.5f) :
                new Vector3(Mathf.Clamp(x*.84f,-6,6),.09f,Mathf.Clamp(z+.94f,-4.3f,5.1f));
            if (snap) { cameraPoint=wanted; cameraVelocity=Vector3.zero; }
            else cameraPoint=Vector3.SmoothDamp(cameraPoint,wanted,ref cameraVelocity,.18f,100,dt);
            var jolt = new Vector3(Mathf.Sin(95*fieldClock),Mathf.Cos(72*fieldClock),0)*shake;
            view.transform.localPosition=cameraPoint-view.transform.forward*16+jolt;
            shake=Mathf.Max(0,shake-dt*.93f);
        }

        private void ReleaseField()
        {
            Field=null;
            visuals=null;
            attackRing=skillRing=targetRing=null;
            Direct=SavingField=false;
            stepBank=fieldClock=footTime=burstTime=healTime=castTime=resultTime=0;
            Tape.Clear();
            ClearFieldKeys();
        }
    }
}
