using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class PetSegmentWaveAnimator : MonoBehaviour
    {
        [Header("Head to tail wave")]
        [SerializeField, Range(0f, 3f)] private float idleHz = .65f;
        [SerializeField, Range(0f, 5f)] private float movingHz = 1.7f;
        [SerializeField, Range(0f, 45f)] private float idleYaw = 10f, movingYaw = 24f;
        [SerializeField, Range(0f, 25f)] private float idlePitch = 4f, movingPitch = 9f;
        [Tooltip("Phase lag per link, in radians.")]
        [SerializeField, Range(0f, 3.14f)] private float phaseOffset = .6f;
        [Tooltip("Seconds of follow lag per link.")]
        [SerializeField, Range(.01f, .25f)] private float followDelay = .075f;

        private List<PetSegmentRig.Link> links;
        private Transform frame;
        private float phase, greetingTime, waveBlend;
        private Plane screenFloor;
        private bool desktop;
        public int SegmentCount => links?.Count ?? 0;

        internal void Bind(Transform restFrame, PetSegmentRig segments)
        {
            frame = restFrame;
            links = segments.Links;
        }

        public void Greet() => greetingTime = 1.5f;

        internal void SetScreenFloor(Camera view, float pixelY)
        {
            desktop = view != null;
            if (desktop)
                screenFloor = new Plane(view.transform.up, view.ScreenToWorldPoint(new Vector3(0f, pixelY, view.nearClipPlane)));
        }

        internal void Step(float dt, float effort, float heading, Vector3 velocity, Vector3 groundNormal)
        {
            if (SegmentCount == 0) return;
            float excited = Mathf.Min(dt, greetingTime);
            greetingTime -= excited;
            float frequency = Mathf.Lerp(idleHz, movingHz, effort);
            phase = Mathf.Repeat(phase + (dt + excited) * frequency * 2f * Mathf.PI, 2f * Mathf.PI);
            waveBlend = dt == 0f ? 0f : Mathf.MoveTowards(waveBlend, 1f, dt * 6f);
            float boost = (greetingTime > 0f ? 2f : 1f) * waveBlend;
            float yaw = Mathf.Lerp(idleYaw, movingYaw, effort) * boost;
            float pitch = Mathf.Lerp(idlePitch, movingPitch, effort) * boost;
            float alpha = 1f - Mathf.Exp(-dt / followDelay);
            // The desktop camera scrolls around a stationary actor. Integrating the supplied
            // velocity gives the same trail there as on a moving dungeon or home actor.
            Vector3 displacement = transform.parent ? transform.parent.TransformVector(velocity * dt) : velocity * dt;
            var head = links[0];
            head.Pivot.localPosition = head.Center;
            head.Pivot.localRotation = Quaternion.identity;
            head.FollowYaw = heading;
            KeepAboveFloor(head, groundNormal);
            for (int i = 1; i < links.Count; i++)
            {
                var parent = links[i - 1];
                var link = links[i];
                float weight = (float)i / (links.Count - 1);
                float wave = phase - i * phaseOffset;
                Vector3 leader = parent.Pivot.position - transform.position;
                if (dt == 0f)
                {
                    // Zone changes, previews and desktop entry explicitly reset the pose.
                    link.FollowYaw = heading;
                    link.FilteredLeader = leader;
                }
                else
                {
                    link.FollowYaw = Mathf.LerpAngle(link.FollowYaw, parent.FollowYaw, alpha);
                    link.FilteredLeader = Vector3.Lerp(link.FilteredLeader - displacement, leader, alpha);
                }
                float lag = Mathf.Clamp(Mathf.DeltaAngle(heading, link.FollowYaw), -55f, 55f);
                var turn = Quaternion.AngleAxis(lag * effort, Vector3.up);
                var bend = turn * Quaternion.AngleAxis(Mathf.Sin(wave) * yaw * weight, link.BendAxis) *
                    Quaternion.AngleAxis(Mathf.Sin(wave + .8f) * pitch * weight, link.Side);
                Vector3 chord = bend * link.Offset;
                Vector3 trail = frame.InverseTransformVector(link.FilteredLeader - leader);
                var offset = chord + Vector3.ClampMagnitude(trail, .4f * chord.magnitude) * effort;
                link.Pivot.localPosition = parent.Pivot.localPosition + offset.normalized * chord.magnitude;
                link.Pivot.localRotation = bend;
                KeepAboveFloor(link, groundNormal);
            }
        }

        private void KeepAboveFloor(PetSegmentRig.Link link, Vector3 normal)
        {
            // Support point of this link's rest bounds against the sampled world plane.
            // Includes its skin below the pivot, its rotation and the outer squash/stretch.
            Matrix4x4 m = link.Pivot.localToWorldMatrix;
            Vector3 center = m.MultiplyPoint3x4(link.Skin.center);
            float floorLift = SkinRadius(m, link.Skin.extents, normal) - Vector3.Dot(normal, center - transform.position);
            Vector3 lift = normal * Mathf.Max(0f, floorLift);
            if (desktop)
            {
                // A tail in front of the feet can project below the taskbar with a pitched camera.
                float below = SkinRadius(m, link.Skin.extents, screenFloor.normal) - screenFloor.GetDistanceToPoint(center + lift);
                if (below > 0f) lift += Vector3.up * (below / Mathf.Max(.01f, screenFloor.normal.y));
            }
            if (lift.sqrMagnitude > 0f) link.Pivot.position += lift;
        }

        private static float SkinRadius(Matrix4x4 m, Vector3 ext, Vector3 normal)
        {
            return ext.x * Mathf.Abs(Vector3.Dot(normal, m.GetColumn(0))) +
                           ext.y * Mathf.Abs(Vector3.Dot(normal, m.GetColumn(1))) +
                           ext.z * Mathf.Abs(Vector3.Dot(normal, m.GetColumn(2)));
        }
    }
}
