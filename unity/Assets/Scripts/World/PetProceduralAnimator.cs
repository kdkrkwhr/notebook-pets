using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class PetProceduralAnimator : MonoBehaviour
    {
        [Header("Idle")]
        [SerializeField, Range(0f, 2f)] private float breathsPerSecond = .48f;
        [SerializeField, Range(0f, .25f)] private float breathingStretch = .045f;
        [SerializeField] private bool enableIdleBobbing = true;
        [SerializeField, Min(0f)] private float floatHeight = .13f;
        [SerializeField, Min(0f)] private float idleBobHeight = .035f;
        [SerializeField, Min(0f)] private float idleBobsPerSecond = .8f;

        [Header("Walking")]
        [SerializeField, Range(0f, .5f)] private float hopHeight = .11f;
        [SerializeField, Range(0f, .5f)] private float landingSquash = .11f;
        [SerializeField, Range(0f, .5f)] private float apexStretch = .09f;
        [SerializeField, Range(0f, 15f)] private float forwardLean = 4f;
        [Tooltip("Higher values blend into and out of walking more quickly.")]
        [SerializeField, Min(.1f)] private float movementResponse = 12f;

        [Header("Turning")]
        [SerializeField, Min(.1f)] private float turnResponse = 9f;
        [SerializeField, Range(0f, 30f)] private float maxTurnRoll = 14f;
        [Tooltip("Yaw speed in degrees per second that produces the full banking angle.")]
        [SerializeField, Min(1f)] private float fullRollYawSpeed = 300f;

        [Header("Happy bounce")]
        [SerializeField, Min(.1f)] private float happyDuration = 1.1f;
        [SerializeField, Min(0f)] private float happyJumpHeight = .42f;
        [SerializeField, Range(0f, 30f)] private float happySway = 15f;

        [Header("Surprised shake")]
        [SerializeField, Min(.1f)] private float surprisedDuration = .75f;
        [SerializeField, Range(0f, .5f)] private float surprisedSquash = .25f;
        [SerializeField, Range(0f, 30f)] private float surprisedRoll = 13f;

        private enum Reaction { None, Happy, Surprised, Eating, Playing, Sleeping, Nuzzle, Listening, Settle, Nodding }

        private struct ReactionPose
        {
            public float Height, Stretch, Roll, Pitch, Yaw;
        }

        private Transform visual, neck;
        private Vector3 restPosition, restScale;
        private Quaternion restRotation, heading;
        private bool floating, slime;
        private float breathPhase, idleBobPhase, movement, bank, reactionTime, careDuration;
        private float stillTime;
        private float idleTempo = 1f;
        private Vector2 gazeVelocity, tilt, tiltVelocity;
        internal Vector2 Gaze { get; private set; }
        internal Vector2 PupilOffset => Gaze * (1 + .5f * workWeight);
        private Reaction reaction;
        private ReactionPose reactionPose, previousReactionPose, workPose;

        public float FacingYaw { get; private set; }
        public float HeightAboveGround { get; private set; }
        public float StridePhase { get; private set; }
        private Vector2 workLook;
        private float workWeight, reach, nod, follow;
        private bool atTable;
        internal float WorkReach => reach * workWeight;
        internal float LeafBend => follow * workWeight;

        // The visual pivots at the feet. The actor itself remains on its route.
        public void Bind(Transform visual, bool floating, bool slime) => Bind(visual, floating, slime, null);

        internal void Bind(Transform visual, bool floating, bool slime, Transform neck)
        {
            if (visual && (visual == transform || !visual.IsChildOf(transform)))
                throw new System.ArgumentException("The visual must be a child of the actor.", nameof(visual));

            if (this.visual)
            {
                this.visual.localPosition = restPosition;
                this.visual.localRotation = restRotation;
                this.visual.localScale = restScale;
            }
            if (this.neck) this.neck.localRotation = Quaternion.identity;
            this.neck = neck;
            this.visual = visual;
            this.floating = floating;
            this.slime = slime;
            if (visual)
            {
                restPosition = visual.localPosition;
                restRotation = visual.localRotation;
                restScale = visual.localScale;
            }
            ResetFacing(0f);
        }

        public void ResetFacing(float yawDegrees)
        {
            FacingYaw = Mathf.Repeat(yawDegrees, 360f);
            heading = Quaternion.AngleAxis(FacingYaw, Vector3.up);
            StridePhase = breathPhase = idleBobPhase = movement = bank = 0f;
            reaction = Reaction.None;
            stillTime = reactionTime = 0f;
            Gaze = gazeVelocity = tilt = tiltVelocity = Vector2.zero;
            previousReactionPose = reactionPose = workPose = default;
            atTable = false;
            workWeight = 0;
            ApplyPose();
        }

        internal void StaggerIdle(int actorIndex)
        {
            // Stable offsets avoid a synchronized crowd on every arrival. Keep the
            // user's buddy, turntable and album at their neutral starting pose.
            float phase = Mathf.Repeat((actorIndex + 1) * .618034f, 1f);
            breathPhase = phase;
            idleBobPhase = 1f - phase;
            stillTime = 13.8f * phase;
            idleTempo = .88f + .24f * phase;
        }

        public void Step(float dt, Vector3 localPlanarVelocity, float travelSpeed, float strideLength)
        {
            if (!visual || !(dt > 0f)) return;
            localPlanarVelocity.y = 0f;
            float speed = localPlanarVelocity.magnitude;
            float response = 1f - Mathf.Exp(-movementResponse * dt);
            float targetMovement = Mathf.Clamp01(speed / Mathf.Max(.01f, travelSpeed));
            movement = Mathf.Lerp(movement, targetMovement, response);
            float targetBank = 0f;
            if (speed > .001f)
            {
                // Recipes face local -Z. Slerp only the heading so tilt cannot steer the route.
                Quaternion target = Quaternion.LookRotation(-localPlanarVelocity / speed, Vector3.up);
                heading = Quaternion.Slerp(heading, target, 1f - Mathf.Exp(-turnResponse * dt));
                float yaw = heading.eulerAngles.y;
                float yawRate = Mathf.DeltaAngle(FacingYaw, yaw) / dt;
                FacingYaw = yaw;
                targetBank = Mathf.Clamp(yawRate / fullRollYawSpeed, -1f, 1f) * maxTurnRoll * movement;
                StridePhase = Mathf.Repeat(StridePhase + dt * speed / Mathf.Max(.05f, strideLength), 1f);
            }
            bank = Mathf.Lerp(bank, targetBank, response);
            breathPhase = Mathf.Repeat(breathPhase + dt * idleTempo * breathsPerSecond, 1f);
            idleBobPhase = Mathf.Repeat(idleBobPhase + dt * idleTempo * idleBobsPerSecond, 1f);
            AdvanceReaction(dt);
            if (!atTable) workWeight = Mathf.MoveTowards(workWeight, 0, dt * 5f);
            LookAround(dt, speed < .01f && reaction == Reaction.None && workWeight == 0);
            ApplyPose();
        }

        private void LookAround(float dt, bool idle)
        {
            // The eyes lead the head. Keep the first pose neutral for previews and restored saves.
            stillTime = idle ? Mathf.Repeat(stillTime + dt * idleTempo, 13.8f) : 0f;
            Vector2 target = atTable ? workLook : Vector2.zero;
            if (stillTime >= 1.75f && stillTime < 3.2f) target = new Vector2(.88f, .38f);
            else if (stillTime >= 3.2f && stillTime < 3.85f) target = new Vector2(.52f, -.22f);
            else if (stillTime >= 6.6f && stillTime < 8.6f) target = new Vector2(-.95f, .58f);
            else if (stillTime >= 11.4f && stillTime < 12.5f) target = new Vector2(.24f, .86f);
            if (quietLook.HasValue && idle) target = quietLook.Value;
            Gaze = Vector2.SmoothDamp(Gaze, target, ref gazeVelocity, .09f, 14f, dt);
            tilt = Vector2.SmoothDamp(tilt, Gaze, ref tiltVelocity, idle ? .32f : .11f, 7f, dt);
        }

        private Vector2? quietLook;

        internal void QuietPose(bool reading,float time)
        {
            quietLook = reading ? new Vector2(Mathf.Repeat(time*.95f,1f)*1.25f-.62f,-.9f)
                : new Vector2(.88f*Mathf.Sin(time*1.27f),.78f);
        }

        internal void EndQuietPose()
        {
            quietLook = null;
            if (reaction == Reaction.Sleeping || reaction == Reaction.Listening) Settle();
        }

        private void ApplyPose()
        {
            if (!visual) { HeightAboveGround = 0f; return; }

            float idle = 1f - movement;
            float cycle = 2f * Mathf.PI * breathPhase;
            float breath = (Mathf.Sin(cycle) + .16f * Mathf.Sin(cycle * 2f)) * breathingStretch * idle;
            float idleBob = 0f;
            if (enableIdleBobbing && floating)
                idleBob = Mathf.Sin(2f * Mathf.PI * idleBobPhase) * idleBobHeight;
            else if (enableIdleBobbing && slime)
                idleBob = (1f - Mathf.Cos(2f * Mathf.PI * idleBobPhase)) * .5f * idleBobHeight;

            // One arc per travelled stride, with compression at contact and stretch at the apex.
            float arc = Mathf.Abs(Mathf.Sin(Mathf.PI * StridePhase));
            HeightAboveGround = Mathf.Max(0f, (floating ? floatHeight : 0f) + idleBob * idle
                + arc * hopHeight * Mathf.Sqrt(movement) * (1f + .21f * movement) + reactionPose.Height
                + workPose.Height * workWeight);
            float contact = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, arc * 3f));
            float pushOff = Mathf.Sin(2f * Mathf.PI * StridePhase) * (1f-arc);
            float stretch = 1f + breath + (apexStretch*arc - landingSquash*contact + .095f*pushOff) * movement
                + reactionPose.Stretch + workPose.Stretch * workWeight;
            stretch = Mathf.Max(.1f, stretch);
            float lateral = 1f / Mathf.Sqrt(stretch);
            visual.localPosition = restPosition + Vector3.up * HeightAboveGround;
            visual.localScale = Vector3.Scale(restScale, new Vector3(lateral, stretch, lateral));
            // Keep the actor's feet on their route. A juvenile can lower its
            // head independently without tipping the entire figure into a desk.
            if (neck) neck.localRotation = workWeight > 0
                ? Quaternion.Euler(nod * workWeight, -2f * tilt.x * workWeight, 0)
                : Quaternion.identity;
            visual.localRotation = heading * Quaternion.Euler(
                reactionPose.Pitch + workPose.Pitch * workWeight - forwardLean * movement + 4f * tilt.y,
                reactionPose.Yaw + workPose.Yaw * workWeight - 7f * tilt.x,
                bank + reactionPose.Roll + workPose.Roll * workWeight + tilt.x * (3f + 4f * tilt.y)) * restRotation;
        }

        internal void WorkAtTable(bool building, float seconds, SpecWorkProps.Stroke stroke, Vector3 eyes, Vector3 toward)
        {
            atTable = true;
            workWeight = Mathf.SmoothStep(0,1,seconds / .36f);
            // The existing eye spring responds before the slower head turn.
            // Measure from the actual approach, including furniture detours.
            var local = Quaternion.Inverse(heading);
            Vector3 aim = local * (stroke.Target - eyes);
            Vector3 center = local * toward;
            float distance = Mathf.Max(.55f, -aim.z);
            // Centre the small eye movements on the page, not the camera-facing torso.
            float page = center.x / Mathf.Max(.55f, -center.z);
            float across = building ? 1.45f * aim.x / distance : page * 2 + (aim.x / distance - page) * 6;
            workLook = new Vector2(Mathf.Clamp(across, -1, 1),
                Mathf.Clamp(4 * (aim.y - .16f) / distance, -1, 1));
            float press = stroke.Press, lift = stroke.Lift;
            reach = .32f + .31f * press - .15f * lift;
            nod = building ? -3f - 8f*press + 6f*lift : -4f - 6f*press + 4f*lift;
            follow = 19f * stroke.Follow - 9f * press + 5f * lift;
            workPose = new ReactionPose {
                Height = floating ? (building ? .21f - .07f*press : .205f) + .05f*lift : 0,
                Pitch = -3f - 3f*press + 3f*lift + (neck ? 0 : .37f*nod),
                Roll = building ? -4f*press + 3f*lift : -2f*press,
                // Keep a three-quarter silhouette even at full compression.
                Yaw = building ? 7f + 4f*lift - 2f*press : 7f,
                Stretch = building ? .055f*lift - .068f*press : -.014f*press
            };
        }

        internal void LeaveTable() => atTable = false;

        internal void Face(Vector3 direction, float dt)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < .00001f) return;
            heading = Quaternion.Slerp(heading, Quaternion.LookRotation(-direction, Vector3.up), 1f - Mathf.Exp(-turnResponse * dt));
            FacingYaw = heading.eulerAngles.y;
        }

        internal void PlayCare(string action, float duration)
        {
            careDuration = duration;
            switch (action)
            {
                case "feed": case "snack": StartReaction(Reaction.Eating); break;
                case "play": StartReaction(Reaction.Playing); break;
                case "sleep": StartReaction(Reaction.Sleeping); break;
                case "pet": StartReaction(Reaction.Nuzzle); break;
            }
        }

        internal void Settle() => StartReaction(Reaction.Settle);
        internal void Listen() => StartReaction(Reaction.Listening);
        internal void Nod() => StartReaction(Reaction.Nodding);

        [ContextMenu("Play Happy Bounce")]
        public void PlayHappyBounce() => StartReaction(Reaction.Happy);

        [ContextMenu("Play Surprised Shake")]
        public void PlaySurprisedShake() => StartReaction(Reaction.Surprised);

        private void StartReaction(Reaction next)
        {
            previousReactionPose = reactionPose;
            reaction = next;
            reactionTime = 0f;
        }

        private void AdvanceReaction(float dt)
        {
            if (reaction == Reaction.None) return;
            reactionTime += dt;
            float duration = careDuration;
            if (reaction == Reaction.Happy) duration = happyDuration;
            if (reaction == Reaction.Surprised) duration = surprisedDuration;
            if (reaction == Reaction.Settle) duration = .22f;
            if (reaction == Reaction.Listening) duration = .9f;
            if (reaction == Reaction.Nodding) duration = 1.1f;
            float t = reactionTime / duration;
            if (t >= 1f)
            {
                reaction = Reaction.None;
                reactionPose = default;
                return;
            }

            ReactionPose pose;
            switch (reaction)
            {
                case Reaction.Happy: pose = HappyPose(t); break;
                case Reaction.Surprised: pose = SurprisedPose(t); break;
                default: pose = CarePose(t); break;
            }
            // A new cue can interrupt a jump mid-air. Ease from that exact displayed pose.
            float blend = Mathf.SmoothStep(0f, 1f, reaction == Reaction.Settle ? t : reactionTime / .1f);
            reactionPose.Height = Mathf.Lerp(previousReactionPose.Height, pose.Height, blend);
            reactionPose.Stretch = Mathf.Lerp(previousReactionPose.Stretch, pose.Stretch, blend);
            reactionPose.Roll = Mathf.Lerp(previousReactionPose.Roll, pose.Roll, blend);
            reactionPose.Pitch = Mathf.Lerp(previousReactionPose.Pitch, pose.Pitch, blend);
            reactionPose.Yaw = Mathf.Lerp(previousReactionPose.Yaw, pose.Yaw, blend);
        }

        private ReactionPose CarePose(float t)
        {
            var pose = new ReactionPose();
            float envelope = Mathf.SmoothStep(0f, 1f, t*7) * Mathf.SmoothStep(0f, 1f, (1-t)*7);
            switch (reaction)
            {
                case Reaction.Eating:
                    float bite = .5f - .5f*Mathf.Cos(t*6*Mathf.PI);
                    pose.Pitch = -(12f + 17f*bite)*envelope;
                    pose.Stretch = -(.12f + .09f*bite)*envelope;
                    break;
                case Reaction.Playing:
                    float hop = Mathf.Abs(Mathf.Sin(t*3*Mathf.PI));
                    pose.Height = .39f * hop;
                    pose.Roll = Mathf.Sin(t*6*Mathf.PI) * 17f;
                    pose.Yaw = Mathf.Sin(t*4*Mathf.PI) * 42f;
                    pose.Stretch = (.14f*hop-.06f)*envelope;
                    break;
                case Reaction.Sleeping:
                    pose.Stretch = (-.36f + .025f*Mathf.Sin(t*6*Mathf.PI))*envelope;
                    pose.Pitch = -9f*envelope;
                    pose.Roll = 17f*envelope;
                    break;
                case Reaction.Nuzzle:
                    float release = Mathf.Max(0f, reactionTime - .115f);
                    float spring = -Mathf.Cos(release * 19f) * Mathf.Exp(-4.3f * release);
                    pose.Stretch = (.235f * spring - .024f) * envelope;
                    pose.Height = .13f * Mathf.Max(0, spring) * envelope;
                    pose.Roll = (9f + 9f*Mathf.Sin(t*3*Mathf.PI))*envelope;
                    pose.Pitch = 8f*envelope;
                    break;
                case Reaction.Listening:
                    pose.Roll = -12f*envelope;
                    pose.Pitch = (4f + 5f*Mathf.Sin(t*4*Mathf.PI))*envelope;
                    break;
                case Reaction.Nodding:
                    float nod = (.5f - .5f*Mathf.Cos(4f*Mathf.PI*t)) * envelope;
                    pose.Pitch = -16f*nod;
                    pose.Stretch = -.055f*nod;
                    break;
            }
            return pose;
        }

        private ReactionPose HappyPose(float t)
        {
            float jump = Mathf.Repeat(2f * t, 1f);
            var pose = new ReactionPose();
            if (jump < .18f)
                pose.Stretch = -.17f * Mathf.Sin(Mathf.PI * jump / .18f);
            else if (jump < .85f)
            {
                float air = (jump - .18f) / .67f;
                float arc = 4f * air * (1f - air);
                pose.Height = happyJumpHeight * arc;
                pose.Stretch = .14f * arc + .09f * Mathf.Sin(2f * Mathf.PI * air);
                pose.Roll = (t < .5f ? 1f : -1f) * happySway * arc;
            }
            else
                pose.Stretch = -.13f * Mathf.Sin(Mathf.PI * (jump - .85f) / .15f);
            return pose;
        }

        private ReactionPose SurprisedPose(float t)
        {
            // Hold the crouch briefly, then shake three times as the pet straightens.
            float crouch = Mathf.SmoothStep(0f, 1f, t / .2f)
                * (1f - Mathf.SmoothStep(0f, 1f, (t - .32f) / .68f));
            float shake = Mathf.Clamp01((t - .2f) / .8f);
            return new ReactionPose
            {
                Stretch = -surprisedSquash * crouch,
                Roll = surprisedRoll * Mathf.Sin(6f * Mathf.PI * shake) * (1f - shake)
            };
        }
    }
}
