using System;
using UnityEngine;
using static NoteBuddy.UnityGame.LifeModels;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        // These are visual routines. They cannot invoke care, send a message or grant a reward.
        internal enum Habit { None, Walk, Read, Window, Nap, Inspect }
        internal Habit Routine { get; private set; }
        internal bool SelfDirected { get; set; } = true;
        private bool AllowLifeDrift => !VillageConversationBusy && !Visiting && !OnTrail;
        internal Func<CareState> Condition;
        internal event Action<string> Thought;
        private float routineAge, routineDuration, nextThought;
        private int habitIndex;
        private Vector3 attention;
        private LifeModels readingSet;
        private Transform lapBook;
        private bool posing;

        internal void StopRoutine()
        {
            idleSeconds = 0;
            if (Routine == Habit.None) return;
            Routine = Habit.None;
            if (readingSet != null) readingSet.Root.gameObject.SetActive(false);
            if (posing && pet) pet.Animator.EndQuietPose();
            posing = false;
            if (route.Count > 0)
            {
                route.Clear();
                SavePosition();
            }
        }

        private bool TryRoutine(Habit kind, Vector2 spot, Vector2 look)
        {
            if ((spot-Paths.Door).sqrMagnitude < .55f || (spot-location).sqrMagnitude > 40) return false;
            var plan = Paths.Route(location,spot);
            if (plan == null || plan.Count == 0) return false;
            Routine = kind;
            route.AddRange(plan);
            attention = Place(look-spot,0);
            routineAge = 0;
            routineDuration = kind == Habit.Nap ? 9f : kind == Habit.Read ? 6.5f : kind == Habit.Walk ? .5f : 4.8f;
            return true;
        }

        private bool UsePlacedItem(Habit want)
        {
            if (housing?.placements == null) return false;
            foreach (var piece in housing.placements)
            {
                if (piece.zone != Zone || !catalog.TryGetValue(piece.itemId,out var item)) continue;
                Habit kind = item.id switch {
                    "bookshelf" or "desk" or "oliver-writing-table" => Habit.Read,
                    "nest" or "luna-quilt" or "yard-picnic" => Habit.Nap,
                    _ => Habit.Inspect
                };
                if (kind != want) continue;
                var bounds = RouteBounds(piece,item);
                var center = new Vector2(bounds.x+bounds.y,bounds.z+bounds.w)*.5f;
                for (int side = 0; side < 4; side++)
                {
                    int index = (side+piece.rotation/90)%4;
                    var target = index switch {
                        0 => new Vector2(center.x,bounds.w+.31f),
                        1 => new Vector2(bounds.y+.31f,center.y),
                        2 => new Vector2(center.x,bounds.z-.31f),
                        _ => new Vector2(bounds.x-.31f,center.y)
                    };
                    if (TryRoutine(want,target,center)) return true;
                }
            }
            return false;
        }

        internal bool BeginHabit(Habit requested)
        {
            if (!pet || desktop || HousingEditing || ActivityBlocked || PhotoActive || InteractionBusy ||
                entering || route.Count > 0 || Routine != Habit.None || !SelfDirected || !AllowLifeDrift) return false;
            if (requested != Habit.Walk && UsePlacedItem(requested)) return true;
            if (Zone == "room")
            {
                if (requested == Habit.Read && TryRoutine(Habit.Read,AtelierRoom.OnFloor(new Vector2(1.28f,-.60f),AtelierRoom.Desk),
                        AtelierRoom.OnFloor(new Vector2(2,-2.3f),AtelierRoom.Desk))) return true;
                if (requested == Habit.Window && TryRoutine(Habit.Window,new Vector2(-3.25f,.87f),new Vector2(-4.6f,-.1f))) return true;
                if (requested == Habit.Nap && TryRoutine(Habit.Nap,AtelierRoom.OnFloor(new Vector2(-2.2f,1.12f),AtelierRoom.Bedside),
                        new Vector2(-1,2))) return true;
            }
            else
            {
                if (requested == Habit.Window && TryRoutine(Habit.Window,new Vector2(1.4f,1.18f),new Vector2(2.8f,1.15f))) return true;
                if (requested == Habit.Nap && TryRoutine(Habit.Nap,new Vector2(-1.86f,2.36f),new Vector2(-1f,3.7f))) return true;
            }
            // Prefer a short stroll to a route through a blocked chair, doorway or riverbank.
            float angle = UnityEngine.Random.value * Mathf.PI * 2;
            for (int i=0;i<8;i++,angle+=Mathf.PI*.25f)
            {
                Vector2 target = location+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*1.35f;
                if (Paths.Visible(location,target) && TryRoutine(Habit.Walk,target,target)) return true;
            }
            return false;
        }

        private void WanderWhenIdle(float dt)
        {
            if (!SelfDirected || !AllowLifeDrift || route.Count > 0 || entering || destinationSite || InteractionBusy ||
                touch.Pressed || !Application.isFocused || CanWander?.Invoke() != true)
            {
                idleSeconds = 0;
                return;
            }
            if (Routine != Habit.None) { PoseRoutine(dt); return; }
            idleSeconds += dt;
            if (idleSeconds < 15f) return;
            idleSeconds = 0;
            var condition = Condition?.Invoke();
            int turn = habitIndex++ % 5;
            bool sleepy = condition != null && condition.energyMax > 0 && condition.energy == 0;
            var next = turn == 0 && sleepy ? Habit.Nap : turn switch {
                0 => Habit.Read, 1 => Habit.Window, 2 => Habit.Walk,
                3 => Habit.Nap, _ => Habit.Inspect
            };
            BeginHabit(next);
        }

        private void PoseRoutine(float dt)
        {
            if (!posing)
            {
                posing = true;
                if (Routine == Habit.Nap) pet.Animator.PlayCare("sleep",routineDuration);
                else if (Routine == Habit.Read)
                {
                    if (readingSet == null)
                    {
                        readingSet = new LifeModels(transform,"Reading break");
                        var m = new DungeonMesh();
                        Book(m,Vector3.zero,.74f);
                        lapBook = readingSet.Piece("Open book",m,Vector3.zero);
                    }
                    readingSet.Root.gameObject.SetActive(true);
                }
                else if (Routine == Habit.Inspect) pet.Animator.Listen();
            }
            if (Routine != Habit.Walk) pet.Animator.Face(attention,dt);
            bool reading = Routine == Habit.Read;
            if (reading || Routine == Habit.Window)
                pet.Animator.QuietPose(reading,routineAge);
            if (reading)
            {
                var facing = Quaternion.Euler(0,pet.Animator.FacingYaw,0);
                float h = Mathf.Clamp(pet.BodyHeight*.34f,.28f,.68f);
                lapBook.localPosition = pet.transform.localPosition + facing*P(0,h+.015f*Mathf.Sin(routineAge*3),-h-.17f);
                lapBook.localRotation = facing*Quaternion.Euler(-23,0,2*Mathf.Sin(routineAge*2));
                lapBook.localScale = Vector3.one*Mathf.SmoothStep(0,1,Mathf.Min(routineAge,routineDuration-routineAge)*3);
            }
            if (Routine != Habit.Walk && Mathf.FloorToInt(routineAge/2) != Mathf.FloorToInt((routineAge+dt)/2))
                effects.Emit(Routine == Habit.Nap ? PetCareEffects.Symbol.Sleep :
                    reading ? PetCareEffects.Symbol.Dot : PetCareEffects.Symbol.Note,BubbleAnchorPosition,view);
            routineAge += dt;
            if (routineAge < routineDuration) return;
            var completed = Routine;
            StopRoutine();
            if (Time.unscaledTime < nextThought || completed == Habit.Walk) return;
            nextThought = Time.unscaledTime + 96;
            var care = Condition?.Invoke();
            Thought?.Invoke(care != null && care.fullness <= 22 ? GameLanguage.Text("어디선가 고소한 냄새가 나.", "I smell something tasty.") :
                completed == Habit.Nap ? GameLanguage.Text("꿈에서 우리 같이 구름을 탔어.", "We rode a cloud in my dream.") :
                completed == Habit.Read ? GameLanguage.Text("이 대목은 너한테도 읽어 주고 싶어.", "I’d love to read you this part.") :
                care != null && care.bond >= 60 ? GameLanguage.Text("같이 보니까 더 예쁘다.", "It’s prettier when we share the view.") :
                Zone == "yard" ? GameLanguage.Text("바람이 살짝 간지러워.", "The breeze tickles.") :
                GameLanguage.Text("저기, 빛이 조금 움직였어.", "Look, the light just shifted."));
        }
    }
}
