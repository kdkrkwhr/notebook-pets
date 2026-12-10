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
        [SerializeField, Range(0f, 30f)] private float forwardLean = 12f;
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

        private enum Reaction { None, Happy, Surprised }

        private struct ReactionPose
        {
            public float Height, Stretch, Roll;
        }

        private Transform visual;
        private Vector3 restPosition, restScale;
        private Quaternion restRotation, heading;
        private bool floating, slime;
        private float breathPhase, idleBobPhase, movement, bank, reactionTime;
        private Reaction reaction;
        private ReactionPose reactionPose, previousReactionPose;

        public float FacingYaw { get; private set; }
        public float HeightAboveGround { get; private set; }
        public float StridePhase { get; private set; }

        // The visual pivots at the feet. The actor itself remains on its route.
        public void Bind(Transform visual, bool floating, bool slime)
        {
            if (visual && (visual == transform || !visual.IsChildOf(transform)))
                throw new System.ArgumentException("The visual must be a child of the actor.", nameof(visual));

            if (this.visual)
            {
                this.visual.localPosition = restPosition;
                this.visual.localRotation = restRotation;
                this.visual.localScale = restScale;
            }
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
            reactionTime = 0f;
            previousReactionPose = reactionPose = default;
            ApplyPose();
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
            breathPhase = Mathf.Repeat(breathPhase + dt * breathsPerSecond, 1f);
            idleBobPhase = Mathf.Repeat(idleBobPhase + dt * idleBobsPerSecond, 1f);
            AdvanceReaction(dt);
            ApplyPose();
        }

        private void ApplyPose()
        {
            if (!visual) { HeightAboveGround = 0f; return; }

            float idle = 1f - movement;
            float breath = Mathf.Sin(2f * Mathf.PI * breathPhase) * breathingStretch * idle;
            float idleBob = 0f;
            if (enableIdleBobbing && floating)
                idleBob = Mathf.Sin(2f * Mathf.PI * idleBobPhase) * idleBobHeight;
            else if (enableIdleBobbing && slime)
                idleBob = (1f - Mathf.Cos(2f * Mathf.PI * idleBobPhase)) * .5f * idleBobHeight;

            // One arc per travelled stride, with compression at contact and stretch at the apex.
            float arc = Mathf.Abs(Mathf.Sin(Mathf.PI * StridePhase));
            HeightAboveGround = Mathf.Max(0f, (floating ? floatHeight : 0f) + idleBob * idle
                + arc * hopHeight * movement + reactionPose.Height);
            float stretch = 1f + breath + Mathf.Lerp(-landingSquash, apexStretch, arc) * movement
                + reactionPose.Stretch;
            stretch = Mathf.Max(.1f, stretch);
            float lateral = 1f / Mathf.Sqrt(stretch);
            visual.localPosition = restPosition + Vector3.up * HeightAboveGround;
            visual.localScale = Vector3.Scale(restScale, new Vector3(lateral, stretch, lateral));
            visual.localRotation = heading * Quaternion.Euler(-forwardLean * movement, 0f, bank + reactionPose.Roll)
                * restRotation;
        }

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
            float duration = reaction == Reaction.Happy ? happyDuration : surprisedDuration;
            float t = reactionTime / duration;
            if (t >= 1f)
            {
                reaction = Reaction.None;
                reactionPose = default;
                return;
            }

            var pose = reaction == Reaction.Happy ? HappyPose(t) : SurprisedPose(t);
            // A new cue can interrupt a jump mid-air. Ease from that exact displayed pose.
            float blend = Mathf.SmoothStep(0f, 1f, reactionTime / .1f);
            reactionPose.Height = Mathf.Lerp(previousReactionPose.Height, pose.Height, blend);
            reactionPose.Stretch = Mathf.Lerp(previousReactionPose.Stretch, pose.Stretch, blend);
            reactionPose.Roll = Mathf.Lerp(previousReactionPose.Roll, pose.Roll, blend);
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
                pose.Stretch = .15f * arc;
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
