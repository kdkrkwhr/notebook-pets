using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class DungeonAutoExplorer : MonoBehaviour
    {
        private const int Layer = 28;
        private const float TurnLength = 1.08f;
        private const float Contact = .64f;
        private readonly List<Vector3> path = new List<Vector3>();
        private GameObject scene;
        private DungeonGenerator3D dungeon;
        private DungeonBattleEffects effects;
        private PetCareEffects reactions;
        private DungeonDamageNumbers damageNumbers;
        private Vector3 impactDirection;
        internal float ImpactHold => impactHold;
        private Camera view;
        private RecipeBuddy buddy;
        private DungeonEnemyActor actor;
        private Transform enemy => actor ? actor.transform : null;
        private Vector3 enemyRest, heroRest, followDirection, cameraRest;
        private Action onFinished;
        private string element;
        private int roomCount, room, waypoint, playbackSpeed = 1;
        private DungeonRun run;
        private float elapsed, shake, heroFlash, enemyFlash, impactHold;
        private float dressedHeight;
        private bool hopped;
        private enum ResultShot { None, Solo, Pair, Chest }
        private ResultShot shot;
        private bool ShowingResult => shot != ResultShot.None && (Phase == "result" || Phase == "reward");
        public bool Paused { get; set; }
        internal float HeaderInset { get; set; }
        internal float ResultInset { get; set; }
        public int PlaybackSpeed { get => playbackSpeed; set => playbackSpeed = value >= 3 ? 3 : 1; }
        public string Phase { get; private set; } = "event";
        public float PlayerHp { get; private set; }
        public float EnemyHp { get; private set; }

        public void Open(string recipe, string species, int stage, string element, string dungeonId, int roomCount,
                         string seed, int initialRoom, string[] equippedIds = null, ExpeditionState directRoom = null)
        {
            ReleaseScene();
            this.element = element;
            this.roomCount = Mathf.Clamp(roomCount, 1, 6);
            scene = new GameObject("원정 무대");
            scene.transform.SetParent(transform, false);
            scene.transform.position = new Vector3(1200f, 300f, 1400f);
            try
            {
                dungeon = scene.AddComponent<DungeonGenerator3D>();
                view = new GameObject("탐사 카메라").AddComponent<Camera>();
                view.transform.SetParent(scene.transform, false);
                view.cullingMask = 1 << Layer;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Background(dungeonId);
                view.nearClipPlane = .08f;
                view.farClipPlane = 85f;
                view.fieldOfView = 38f;
                view.allowHDR = false;
                view.depth = 1f;
                buddy = RecipeBuddy.Spawn(scene.transform, recipe, species, Layer, true, stage, element);
                buddy.Equipment.Apply(equippedIds, Layer);
                dressedHeight = buddy.VisibleBounds().size.y;
                Direct = directRoom != null;
                if (Direct) dungeon.BuildField(dungeonId,directRoom.choiceId,Layer,dressedHeight,
                    initialRoom == roomCount-1, directRoom.eventName == "sanctuary");
                else dungeon.Build(dungeonId, this.roomCount, seed, Layer, dressedHeight);
                buddy.GetComponent<PetBlinkController>().enabled = false;
                room = Mathf.Clamp(initialRoom, 0, this.roomCount - 1);
                if (Direct) buddy.SetGround(FieldPoint(0,-DungeonField.Gate),Vector3.up);
                else Ground(room == 0 ? dungeon.Entrance : dungeon.RoomCenter(room - 1));
                followDirection = Vector3.forward;
                buddy.Animator.ResetFacing(180f);
                effects = DungeonBattleEffects.Create(scene.transform, Layer);
                reactions = new GameObject("Battle expressions") { layer = Layer }.AddComponent<PetCareEffects>();
                reactions.transform.SetParent(scene.transform, false);
                damageNumbers = reactions.gameObject.AddComponent<DungeonDamageNumbers>();
                Phase = "event";
                PlayerHp = EnemyHp = 0f;
                if (Direct) OpenField(directRoom);
                else FrameCamera(1f, true);
            }
            catch { ReleaseScene(); throw; }
        }

        private static Color32 Background(string id)
        {
            switch (id)
            {
                case "hellgate": return new Color32(41, 28, 41, 255);
                case "icekingdom": return new Color32(35, 62, 88, 255);
                case "dreamforest": return new Color32(38, 60, 70, 255);
                case "sunkenpalace": return new Color32(19, 57, 73, 255);
                case "forestruins": return new Color32(62, 95, 81, 255);
                case "abandonedlab": return new Color32(21, 28, 56, 255);
                case "dragonnest": return new Color32(31, 23, 58, 255);
                default: return new Color32(52, 43, 43, 255);
            }
        }

        private void Ground(Vector3 worldPoint)
        {
            var local = scene.transform.InverseTransformPoint(worldPoint);
            // Route points use the slab plane. The inlaid floor and passage stones are raised up to .03 units.
            local.y = .03f;
            buddy.SetGround(local, Vector3.up);
        }

        public void Travel(int roomIndex, Action arrived, string roomEvent = null)
        {
            if (!scene) return;
            ResetEnemy();
            if (enemy) enemy.gameObject.SetActive(false);
            actor = null;
            room = Mathf.Clamp(roomIndex, 0, roomCount - 1);
            if (!string.IsNullOrEmpty(roomEvent)) dungeon.ShowRoomEvent(room, roomEvent);
            var preview = dungeon.RoomEnemy(room);
            if (preview && preview.gameObject.activeSelf) TrackEnemy(preview);
            path.Clear();
            if ((buddy.transform.position - dungeon.RoomCenter(room)).sqrMagnitude > .04f)
                path.AddRange(dungeon.RouteToRoom(room));
            waypoint = 0;
            onFinished = arrived;
            run = null;
            Phase = "travel";
            if (path.Count == 0) FinishTravel();
        }

        public void Resolve(DungeonRun result, Action finished, bool hasNextRoom = false)
        {
            if (!scene || result == null) return;
            ResetEnemy();
            if (enemy) enemy.gameObject.SetActive(false);
            run = result;
            // Only the last room shown to the player gets a portrait. A room win
            // after the entrance expires has neither a standing foe nor a chest.
            shot = hasNextRoom ? ResultShot.None : result.complete ? ResultShot.Chest :
                result.outcome == "win" ? ResultShot.Solo : ResultShot.Pair;
            room = Mathf.Clamp(result.roomIndex, 0, roomCount - 1);
            onFinished = finished;
            heroRest = dungeon.RoomCenter(room);
            Ground(heroRest);
            string occupant = result.roomKind == "rest" ? "rest" : result.roomKind == "boss" ? "guardian" : result.enemy;
            TrackEnemy(dungeon.SetRoomEnemy(room, occupant));
            elapsed = shake = heroFlash = enemyFlash = 0f;
            hopped = false;
            PlayerHp = result.startHp + result.trapDamage;
            EnemyHp = result.maxEnemyHp;
            UpdateHealth(result);
            Phase = "event";
        }

        private void TrackEnemy(Transform target)
        {
            actor = target ? target.GetComponent<DungeonEnemyActor>() : null;
            if (!actor) return;
            enemyRest = target.position;
            actor.ResetPose();
            actor.Hud.gameObject.SetActive(true);
            actor.Hud.Face(view);
        }

        private void UpdateHealth(DungeonRun result)
        {
            if (actor) actor.Hud.SetHealth(result.maxEnemyHp > 0f ? EnemyHp/result.maxEnemyHp : -1f);
        }

        private void Update() => Advance(Time.unscaledDeltaTime);

        internal void Advance(float frameTime)
        {
            if (!scene || Paused) return;
            if (Direct) { AdvanceField(frameTime); return; }
            float realDt = Mathf.Min(frameTime, .12f);
            heroFlash = Mathf.Max(0f,heroFlash-realDt);
            enemyFlash = Mathf.Max(0f,enemyFlash-realDt);
            if (impactHold > 0f)
            {
                float held = Mathf.Min(impactHold, realDt);
                impactHold -= held;
                realDt -= held;
                if (realDt <= 0f) return;
            }
            float dt = realDt * PlaybackSpeed;
            if (actor && actor.gameObject.activeSelf) actor.Step(dt);
            dungeon.StepEffects(dt);
            reactions.Step(dt, view);
            effects.BeginFrame(view);
            if (Phase == "travel") StepTravel(dt);
            else if (run != null) StepResult(dt);
            else buddy.Pose(dt, Vector3.zero, view);
            if (!scene) return; // A completion callback can return directly to the home.
            EncounterStyle.Flash(buddy.transform, FlashLevel(heroFlash));
            if (actor)
            {
                EncounterStyle.Flash(actor.Model, FlashLevel(enemyFlash));
                if(run!=null) UpdateHealth(run);
            }
            effects.EndFrame();
            FrameCamera(dt);
            if (actor && actor.gameObject.activeSelf && !ShowingResult) FrameNameplate();
            damageNumbers.Step(dt, view);
        }

        private void FrameNameplate()
        {
            actor.Hud.Face(view);
            if (Phase == "travel" || HeaderInset <= 0 || !actor.Hud.gameObject.activeSelf) return;
            // Keep the full world-space plate below the playback controls without changing its size or FOV.
            var plate = (RectTransform)actor.Hud.transform;
            var camera = view.transform;
            var top = camera.InverseTransformPoint(plate.TransformPoint(0, plate.rect.yMax, 0));
            if (top.z <= 0) return;
            float angle = Mathf.Atan2(top.y, top.z);
            float limit = Mathf.Atan((1 - 2 * HeaderInset) * Mathf.Tan(.5f * view.fieldOfView * Mathf.Deg2Rad));
            if (angle <= limit) return;
            camera.Rotate((limit - angle) * Mathf.Rad2Deg, 0, 0);
            actor.Hud.Face(view);
        }

        private void StepTravel(float dt)
        {
            var position = buddy.transform.position;
            position.y = dungeon.RoomCenter(room).y;
            float distance = dt * 3.25f;
            Vector3 heading = followDirection;
            while (waypoint < path.Count)
            {
                var delta = path[waypoint] - position;
                float length = delta.magnitude;
                if (length <= .012f) { waypoint++; continue; }
                heading = delta / length;
                if (distance < length) { position += heading * distance; break; }
                position = path[waypoint++];
                distance -= length;
            }
            Ground(position);
            var horizontal = Vector3.ProjectOnPlane(heading, Vector3.up);
            if (horizontal.sqrMagnitude > .01f)
                followDirection = Vector3.Slerp(followDirection, horizontal.normalized, 1f - Mathf.Exp(-dt * 5f)).normalized;
            buddy.Pose(dt, heading * Mathf.Max(.8f, buddy.Speed));
            if (waypoint >= path.Count) FinishTravel();
        }

        private void FinishTravel()
        {
            Ground(dungeon.RoomCenter(room));
            buddy.Animator.Face(Vector3.forward, 1f);
            buddy.Pose(.001f, Vector3.zero);
            Phase = "event";
            path.Clear();
            DeliverCallback();
        }

        private void StepResult(float dt)
        {
            elapsed += dt;
            const float intro = 1.12f;
            float fightTime = elapsed - intro;
            int turns = run.turns?.Length ?? 0;
            if (fightTime < 0f)
            {
                float p = elapsed / intro;
                if (actor) buddy.Animator.Face(enemyRest - heroRest, dt);
                buddy.Pose(dt, Vector3.zero);
                if (run.trapDamage > 0f)
                {
                    var red = new Color(1f, .29f, .20f);
                    effects.Trap(heroRest, p, red);
                    if (p >= .46f)
                    {
                        if (elapsed-dt < intro*.46f) Impact(true, run.trapDamage, true);
                        PlayerHp = run.startHp;
                        shake = .12f * (1f - Mathf.InverseLerp(.46f, .85f, p));
                    }
                    buddy.SetPresentation(.12f * Mathf.Sin(p * Mathf.PI), Mathf.Sin(p * 20f) * shake * 27f);
                }
                else
                {
                    bool rest = run.roomKind == "rest";
                    effects.Aura(heroRest, p, rest ? new Color(.41f, 1f, .72f) :
                        run.choice == "safe" ? new Color(.54f, .83f, 1f) : new Color(1f, .75f, .30f));
                    if (actor) actor.Pose(.42f*Mathf.Sin(p*Mathf.PI),0f,0f);
                    if (rest) PlayerHp = Mathf.Lerp(run.startHp, run.hp, Mathf.SmoothStep(0f, 1f, p));
                }
                return;
            }
            buddy.SetPresentation(0f, 0f);
            int turnIndex = Mathf.FloorToInt(fightTime / TurnLength);
            // A slow 3x frame can cross a hit in the previous turn and land in the next one.
            for (int i=Mathf.Max(0,Mathf.FloorToInt((fightTime-dt)/TurnLength)); i<=turnIndex && i<turns; i++)
            {
                var turn = run.turns[i];
                float outgoingHit = (i+Contact*.5f)*TurnLength, incomingHit = outgoingHit+TurnLength*.5f;
                if (turn.enemyDamage>0f && !turn.enemyDodged && fightTime-dt<outgoingHit && fightTime>=outgoingHit)
                    Impact(false, turn.enemyDamage);
                if (turn.damage>0f && !turn.dodged && fightTime-dt<incomingHit && fightTime>=incomingHit)
                    Impact(true, turn.damage);
            }
            if (turnIndex < turns)
            {
                Phase = "combat";
                PlayTurn(turnIndex, fightTime / TurnLength - turnIndex, dt);
                return;
            }
            float outro = fightTime - turns * TurnLength;
            Phase = run.complete ? "reward" : "result";
            PlayerHp = run.hp; EnemyHp = run.enemyHp;
            Ground(heroRest);
            if (!hopped)
            {
                hopped = true;
                if (ShowingResult && actor) actor.Hud.gameObject.SetActive(false);
                if (run.outcome == "win") buddy.Animator.PlayHappyBounce();
                else if (run.outcome == "lose") buddy.Animator.PlaySurprisedShake();
                else if (run.outcome == "draw") buddy.Animator.Listen();
            }
            buddy.Pose(dt, Vector3.zero, ShowingResult ? view : null);
            if (run.outcome == "win" && enemy)
            {
                enemy.position = enemyRest;
                actor.Fall(outro);
                effects.Smoke(enemyRest, Mathf.InverseLerp(.26f,.85f,outro), actor.Height);
                if (!run.complete && run.coins>0)
                    effects.Treasure(enemyRest+Vector3.up*.24f, Mathf.Clamp01(outro/.88f),false);
            }
            shake = 0f;
            if (run.complete)
            {
                float p = Mathf.Clamp01(outro / 1.34f);
                dungeon.OpenChest(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .62f, p)));
                var chest = dungeon.RoomCenter(room) + new Vector3(1.55f, .52f, .85f);
                effects.Treasure(chest, p, run.itemIsRare);
            }
            if (outro >= (run.complete ? 1.7f : .88f)) FinishResult();
        }

        private void PlayTurn(int index, float p, float dt)
        {
            var turn = run.turns[index];
            var foe = enemy ? enemyRest : heroRest + Vector3.forward * 1.45f;
            var axis = (foe - heroRest).normalized;
            var side = Vector3.Cross(Vector3.up, axis);
            float outgoing = Mathf.Clamp01(p / .50f);
            float incoming = Mathf.Clamp01((p - .50f) / .50f);
            // The core resolves simultaneous exchanges. Stage each impact separately so both can be read.
            bool projectile = index % 2 == 0;
            float attack = Mathf.Sin(outgoing * Mathf.PI);
            float counter = Mathf.Sin(incoming * Mathf.PI);
            bool hitEnemy = turn.enemyDamage > 0f && !turn.enemyDodged;
            bool hitHero = turn.damage > 0f && !turn.dodged;
            float recoilEnemy = hitEnemy ? Knockback(outgoing) : 0f;
            float recoilHero = hitHero ? Knockback(incoming) : 0f;
            bool boss = actor && actor.Guardian;
            Vector3 hero = heroRest + axis*(attack*(projectile ? .13f : .58f)-recoilHero*(boss ? .34f : .22f));
            if(turn.dodged) hero -= side*.46f*counter;
            Vector3 foePosition = foe + axis*(recoilEnemy*(boss ? .19f : .32f)-counter*(projectile ? .58f : .16f));
            if(turn.enemyDodged) foePosition += side*.42f*attack;
            Ground(hero);
            buddy.Animator.Face(axis, dt);
            buddy.Pose(dt, Vector3.zero);
            buddy.SetPresentation(attack*.15f + (turn.dodged ? counter*.19f : 0f), attack*-9f+recoilHero*14f);
            if (actor)
            {
                enemy.position = foePosition;
                actor.Pose(counter,recoilEnemy,turn.enemyDodged ? attack : 0f);
            }
            var from = hero + Vector3.up * (buddy.FaceHeight * .78f);
            var to = foePosition + Vector3.up * (actor ? actor.Height*.54f : .65f);
            if (projectile) effects.Shot(from, to, outgoing, element);
            else effects.Shot(to, from, incoming, run.bossElement);
            if (hitEnemy) effects.Burst(to,Mathf.InverseLerp(Contact,1f,outgoing),RecipeBuddy.ElementTint(element));
            if (hitHero) effects.Burst(from,Mathf.InverseLerp(Contact,1f,incoming),RecipeBuddy.ElementTint(run.bossElement));
            if (boss && hitEnemy) effects.SkillImpact(to, Mathf.InverseLerp(Contact,1f,outgoing), element);
            if (boss && hitHero) effects.SkillImpact(from, Mathf.InverseLerp(Contact,1f,incoming), run.bossElement);
            EnemyHp = outgoing >= Contact ? turn.enemyHp : index == 0 ? run.maxEnemyHp : run.turns[index-1].enemyHp;
            PlayerHp = incoming >= Contact ? turn.hp : index == 0 ? run.startHp : run.turns[index-1].hp;
            shake = Mathf.Max(recoilEnemy, recoilHero) * (boss ? .118f : .068f);
        }

        private static float FlashLevel(float remaining) =>
            Mathf.SmoothStep(0, 1, remaining / InteractionJuiceController.HitDuration);

        private void Impact(bool incoming, float value, bool trap = false)
        {
            // Freeze only the replay clock. Pause, skip and the result callback remain live.
            bool guardian = actor && actor.Guardian;
            AtelierAudio.Current?.Hit(guardian);
            impactHold = guardian ? (incoming ? .07f : .06f) : (incoming ? .05f : .045f);
            Vector3 direction = actor ? enemyRest - heroRest : view.transform.right;
            impactDirection = trap ? Vector3.up :
                Vector3.ProjectOnPlane(incoming ? -direction : direction, view.transform.forward).normalized;
            if (incoming)
            {
                heroFlash = InteractionJuiceController.HitDuration;
                var head = buddy.transform.position + Vector3.up * (buddy.BodyHeight + buddy.Animator.HeightAboveGround);
                reactions.Emit(PetCareEffects.Symbol.Star, head, view);
                reactions.Emit(PetCareEffects.Symbol.Sweat, head, view, 0, .07f);
                damageNumbers.Hit(head, value, true);
            }
            else
            {
                enemyFlash = InteractionJuiceController.HitDuration;
                var target = actor ? enemy.position + Vector3.up * actor.Height * .79f : enemyRest;
                damageNumbers.Hit(target, value, false);
            }
        }

        private static float Knockback(float phase)
        {
            float t = Mathf.InverseLerp(Contact,1f,phase);
            return t<=0f ? 0f : Mathf.Min(1f,t/.16f)*(1f-Mathf.SmoothStep(0f,1f,t));
        }

        private void FrameResult(float response)
        {
            // Keep the buddy in the foreground. Look across the pair on a draw and
            // diagonally into the open chest on a win, without moving either model.
            bool chest = shot == ResultShot.Chest;
            bool pair = shot == ResultShot.Pair && actor;
            bool guardian = pair && actor.Guardian;
            const float top = .92f;
            var rotation = Quaternion.Euler(chest ? 19f : 16f, pair ? -62f : -14f, 0);
            var forward = rotation * Vector3.forward;
            var right = rotation * Vector3.right;
            var up = rotation * Vector3.up;
            var other = (chest ? dungeon.Chest.position : pair ? enemyRest : heroRest) - heroRest;
            float feet = ResultInset + (pair ? .073f : .11f);
            float span = 2f * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            float distance = dressedHeight * 3.35f;
            if (pair)
            {
                // Solve for the distance needed to keep the opponent's crown below 92% of the viewport.
                Vector3 tip = other + Vector3.up * actor.Height;
                float fit = Vector3.Dot(tip, up) / span - (top - .5f) * Vector3.Dot(tip, forward);
                distance = Mathf.Max(distance, fit / (top - feet));
            }
            // Allow the broader guardian's outstretched wing a little more room than the buddy.
            float center = Vector3.Dot(other, right) * (guardian ? .72f : .5f);
            float halfWidth = center + dressedHeight * (guardian ? 1.22f : .81f);
            float widthFit = 2.15f * halfWidth / (span * view.aspect);
            if (widthFit > distance)
            {
                // Share the extra vertical room of a portrait window above and below the pair.
                feet += (top - feet) * .5f * (1f - distance / widthFit);
                distance = widthFit;
            }
            var target = heroRest + center * right - distance * (forward + (feet - .5f) * span * up);
            cameraRest = Vector3.Lerp(cameraRest, target, response);
            view.transform.SetPositionAndRotation(cameraRest, Quaternion.Slerp(view.transform.rotation, rotation, response));
        }

        private void FrameCamera(float dt, bool instant = false)
        {
            float response = instant ? 1f : 1f - Mathf.Exp(-5f * dt);
            if (ShowingResult)
            {
                FrameResult(response);
                return;
            }
            var hero = buddy.transform.position;
            bool reading = HeaderInset > 0 && Phase == "event" && run == null && actor && actor.Guardian;
            bool staging = run != null || Phase == "result" || reading;
            var focus = hero + Vector3.up * .78f;
            Vector3 offset;
            if (staging)
            {
                var center = dungeon.RoomCenter(room);
                float height = actor ? actor.Height : buddy.BodyHeight;
                focus = center + new Vector3(.10f,Mathf.Max(.89f,height*.48f),actor && actor.Guardian ? 1.02f : .65f);
                offset = new Vector3(3.9f,2.25f,-3.2f) * Mathf.Max(1f,(height+.70f)/2.65f);
                // The choice card covers the lower quarter. Compose a two-shot, then move in on commitment.
                if (reading)
                {
                    focus.y -= Mathf.Max(.43f, height * .22f);
                    offset *= 1.28f;
                }
            }
            else
            {
                focus += followDirection * .82f;
                var right = Vector3.Cross(Vector3.up, followDirection);
                offset = -followDirection * 4.95f + right * 2.45f + Vector3.up * 3.25f;
            }
            // Keep the foreground fighter and both sides of the arena in frame on a narrow window.
            offset *= Mathf.Max(1f, 1.22f / Mathf.Max(.42f, view.aspect));
            var target = focus + offset;
            cameraRest = Vector3.Lerp(cameraRest,target,response);
            float punch = Mathf.Max(heroFlash, enemyFlash) / InteractionJuiceController.HitDuration;
            float offsetAlongHit = .067f * punch * punch + shake * Mathf.Sin(elapsed * 76f);
            view.transform.position = cameraRest + impactDirection * offsetAlongHit +
                view.transform.up * (shake * .24f * Mathf.Cos(elapsed * 63f));
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation,
                Quaternion.LookRotation(focus - target, Vector3.up), response);
        }

        public void Skip()
        {
            if (!scene) return;
            if (Phase == "travel") FinishTravel();
            else if (run != null) FinishResult();
        }

        private void FinishResult()
        {
            var result = run;
            run = null;
            shake = 0f;
            PlayerHp = result.hp; EnemyHp = result.enemyHp;
            Ground(heroRest);
            buddy.SetPresentation(0f, 0f);
            ResetEnemy();
            UpdateHealth(result);
            if (enemy && result.outcome == "win") enemy.gameObject.SetActive(false);
            if (result.complete) dungeon.OpenChest(1f);
            Phase = result.complete ? "reward" : "result";
            if (ShowingResult)
            {
                if (actor) actor.Hud.gameObject.SetActive(false);
                // Skip can arrive even midway through the turn. Settle before the buttons become live.
                FrameCamera(0, true);
                buddy.Animator.Face(buddy.transform.InverseTransformDirection(-view.transform.forward), 1f);
                buddy.Pose(.001f, Vector3.zero);
            }
            effects.Clear();
            DeliverCallback();
        }

        private void ResetEnemy()
        {
            impactHold = heroFlash = enemyFlash = shake = 0f;
            if (reactions) reactions.Clear();
            if (damageNumbers) damageNumbers.Clear();
            impactDirection = Vector3.zero;
            if (buddy) EncounterStyle.Flash(buddy.transform,0f);
            if (!actor) return;
            enemy.position = enemyRest;
            actor.ResetPose();
        }

        private void DeliverCallback()
        {
            var callback = onFinished;
            onFinished = null;
            callback?.Invoke();
        }

        private void ReleaseScene()
        {
            ReleaseField();
            shot = ResultShot.None;
            onFinished = null;
            run = null;
            actor = null;
            impactHold = shake = heroFlash = enemyFlash = 0;
            impactDirection = Vector3.zero;
            path.Clear();
            if (scene) { scene.SetActive(false); Destroy(scene); scene = null; }
        }

        private void OnDisable() => ReleaseScene();
    }
}
