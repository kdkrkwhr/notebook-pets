using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed class DungeonAutoExplorer : MonoBehaviour
    {
        private const int Layer = 28;
        private const float TurnLength = 1.08f;
        private readonly List<Vector3> path = new List<Vector3>();
        private GameObject scene;
        private DungeonGenerator3D dungeon;
        private DungeonBattleEffects effects;
        private Camera view;
        private RecipeBuddy buddy;
        private Transform enemy;
        private Vector3 enemyRest, enemyScale, heroRest, followDirection;
        private Quaternion enemyRotation;
        private Action onFinished;
        private string element;
        private int roomCount, room, waypoint, playbackSpeed = 1;
        private DungeonRun run;
        private float elapsed, shake;
        private bool hopped;
        public bool Paused { get; set; }
        public int PlaybackSpeed { get => playbackSpeed; set => playbackSpeed = value >= 3 ? 3 : 1; }
        public string Phase { get; private set; } = "event";
        public float PlayerHp { get; private set; }
        public float EnemyHp { get; private set; }

        public void Open(string recipe, string species, int stage, string element, string dungeonId, int roomCount,
                         string seed, int initialRoom, string[] equippedIds = null)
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
                dungeon.Build(dungeonId, this.roomCount, seed, Layer);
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
                buddy.GetComponent<PetBlinkController>().enabled = false;
                room = Mathf.Clamp(initialRoom, 0, this.roomCount - 1);
                Ground(room == 0 ? dungeon.Entrance : dungeon.RoomCenter(room - 1));
                followDirection = Vector3.forward;
                buddy.Animator.ResetFacing(180f);
                effects = DungeonBattleEffects.Create(scene.transform, Layer);
                Phase = "event";
                PlayerHp = EnemyHp = 0f;
                FrameCamera(1f, true);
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
            enemy = null;
            room = Mathf.Clamp(roomIndex, 0, roomCount - 1);
            if (!string.IsNullOrEmpty(roomEvent)) dungeon.ShowRoomEvent(room, roomEvent);
            path.Clear();
            if ((buddy.transform.position - dungeon.RoomCenter(room)).sqrMagnitude > .04f)
                path.AddRange(dungeon.RouteToRoom(room));
            waypoint = 0;
            onFinished = arrived;
            run = null;
            Phase = "travel";
            if (path.Count == 0) FinishTravel();
        }

        public void Resolve(DungeonRun result, Action finished)
        {
            if (!scene || result == null) return;
            ResetEnemy();
            if (enemy) enemy.gameObject.SetActive(false);
            run = result;
            room = Mathf.Clamp(result.roomIndex, 0, roomCount - 1);
            onFinished = finished;
            heroRest = dungeon.RoomCenter(room);
            Ground(heroRest);
            string occupant = result.roomKind == "rest" ? "rest" : result.roomKind == "boss" ? "guardian" : result.enemy;
            enemy = dungeon.SetRoomEnemy(room, occupant);
            if (enemy)
            {
                enemy.gameObject.SetActive(true);
                enemyRest = enemy.position;
                enemyScale = enemy.localScale;
                enemyRotation = enemy.rotation;
            }
            elapsed = shake = 0f;
            hopped = false;
            PlayerHp = result.startHp + result.trapDamage;
            EnemyHp = result.maxEnemyHp;
            Phase = "event";
        }

        private void Update()
        {
            if (!scene || Paused) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .12f) * PlaybackSpeed;
            dungeon.StepEffects(dt);
            effects.BeginFrame(view);
            if (Phase == "travel") StepTravel(dt);
            else if (run != null) StepResult(dt);
            else buddy.Pose(dt, Vector3.zero, view);
            if (!scene) return; // A completion callback can return directly to the home.
            effects.EndFrame();
            FrameCamera(dt);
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
                buddy.Pose(dt, Vector3.zero);
                if (run.trapDamage > 0f)
                {
                    var red = new Color(1f, .29f, .20f);
                    effects.Trap(heroRest, p, red);
                    if (p >= .46f)
                    {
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
                    if (rest) PlayerHp = Mathf.Lerp(run.startHp, run.hp, Mathf.SmoothStep(0f, 1f, p));
                }
                return;
            }
            buddy.SetPresentation(0f, 0f);
            int turnIndex = Mathf.FloorToInt(fightTime / TurnLength);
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
            buddy.Pose(dt, Vector3.zero);
            if (!hopped)
            {
                hopped = true;
                if (run.outcome == "win") buddy.Animator.PlayHappyBounce();
                else if (run.outcome == "lose") buddy.Animator.PlaySurprisedShake();
            }
            if (run.outcome == "win" && enemy)
            {
                float fade = Mathf.SmoothStep(0f, 1f, outro / .48f);
                enemy.localScale = enemyScale * (1f - fade);
                effects.Burst(enemyRest + Vector3.up * .50f, fade, RecipeBuddy.ElementTint(run.bossElement));
            }
            if (run.complete)
            {
                float p = Mathf.Clamp01(outro / 1.34f);
                dungeon.OpenChest(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .62f, p)));
                var chest = dungeon.RoomCenter(room) + new Vector3(1.55f, .52f, .85f);
                effects.Treasure(chest, p, run.itemRarity == "희귀");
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
            float recoilEnemy = Mathf.Sin(outgoing * 37f) * Mathf.Sin(Mathf.InverseLerp(.54f, 1f, outgoing) * Mathf.PI);
            float recoilHero = Mathf.Sin(incoming * 37f) * Mathf.Sin(Mathf.InverseLerp(.54f, 1f, incoming) * Mathf.PI);
            Vector3 hero = heroRest + axis * attack * (projectile ? .13f : .58f) +
                side * (turn.dodged ? -.46f * counter : recoilHero * (turn.damage > 0 ? .10f : 0f));
            Vector3 foePosition = foe - axis * counter * (projectile ? .51f : .14f) +
                side * (turn.enemyDodged ? .42f * attack : recoilEnemy * (turn.enemyDamage > 0 ? .11f : 0f));
            Ground(hero);
            buddy.Animator.Face(axis, dt);
            buddy.Pose(dt, Vector3.zero);
            buddy.SetPresentation(attack * .15f + (turn.dodged ? counter * .19f : 0f), attack * -9f);
            if (enemy)
            {
                enemy.position = foePosition + Vector3.up * (.14f * counter + (turn.enemyDodged ? .11f * attack : 0f));
                enemy.rotation = enemyRotation * Quaternion.Euler(counter * -12f, 0f, recoilEnemy * 9f);
            }
            var from = hero + Vector3.up * (buddy.FaceHeight * .78f);
            var to = foePosition + Vector3.up * (run.roomKind == "boss" ? 1.05f : .63f);
            if (projectile) effects.Shot(from, to, outgoing, element);
            else effects.Shot(to, from, incoming, run.bossElement);
            if (turn.enemyDamage > 0f && outgoing > .54f) effects.Burst(to, (outgoing - .54f) / .46f, RecipeBuddy.ElementTint(element));
            if (turn.damage > 0f && incoming > .54f) effects.Burst(from, (incoming - .54f) / .46f, RecipeBuddy.ElementTint(run.bossElement));
            EnemyHp = outgoing >= .58f ? turn.enemyHp : index == 0 ? run.maxEnemyHp : run.turns[index - 1].enemyHp;
            PlayerHp = incoming >= .58f ? turn.hp : index == 0 ? run.startHp : run.turns[index - 1].hp;
            shake = Mathf.Max(Mathf.Abs(recoilEnemy) * (turn.enemyDamage > 0f ? .060f : 0f),
                Mathf.Abs(recoilHero) * (turn.damage > 0f ? .075f : 0f));
        }

        private void FrameCamera(float dt, bool instant = false)
        {
            var hero = buddy.transform.position;
            bool staging = run != null || Phase == "result" || Phase == "reward";
            var focus = hero + Vector3.up * .78f;
            Vector3 offset;
            if (staging)
            {
                var center = dungeon.RoomCenter(room);
                focus = center + new Vector3(.10f, .89f, .65f);
                if (Phase == "reward") focus += new Vector3(.32f, -.10f, .08f);
                offset = new Vector3(3.9f, 2.25f, -3.2f);
            }
            else
            {
                focus += followDirection * .82f;
                var right = Vector3.Cross(Vector3.up, followDirection);
                offset = -followDirection * 4.95f + right * 2.45f + Vector3.up * 3.25f;
            }
            float response = instant ? 1f : 1f - Mathf.Exp(-5f * dt);
            // Keep the foreground fighter and both sides of the arena in frame on a narrow window.
            offset *= Mathf.Max(1f, 1.22f / Mathf.Max(.42f, view.aspect));
            var target = focus + offset;
            if (run != null) target += view.transform.right * (shake * Mathf.Sin(elapsed * 91f));
            view.transform.position = Vector3.Lerp(view.transform.position, target, response);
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
            if (enemy && result.outcome == "win") enemy.gameObject.SetActive(false);
            if (result.complete) dungeon.OpenChest(1f);
            Phase = result.complete ? "reward" : "result";
            effects.Clear();
            DeliverCallback();
        }

        private void ResetEnemy()
        {
            if (!enemy) return;
            enemy.position = enemyRest;
            enemy.rotation = enemyRotation;
            enemy.localScale = enemyScale;
        }

        private void DeliverCallback()
        {
            var callback = onFinished;
            onFinished = null;
            callback?.Invoke();
        }

        private void ReleaseScene()
        {
            onFinished = null;
            run = null;
            enemy = null;
            path.Clear();
            if (scene) { scene.SetActive(false); Destroy(scene); scene = null; }
        }

        private void OnDisable() => ReleaseScene();
    }
}
