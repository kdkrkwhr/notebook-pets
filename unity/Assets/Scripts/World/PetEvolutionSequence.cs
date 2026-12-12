using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        private bool activityPaused;
        private const int PortraitLayer = 29;
        private EvolutionShot evolution;
        private bool ActivityBlocked => activityPaused || evolution != null;

        private sealed class EvolutionShot
        {
            public RecipeBuddy Next;
            public Action Finished;
            public EvolutionGlow Glow;
            public Camera PortraitCamera;
            public int ViewMask, BuddyLayer;
            public Quaternion CameraRotation, CloseRotation;
            public Vector3 CameraPosition, Ground;
            public Color SunColor, Tint;
            public float CameraSize, Near, SunIntensity, Facing, Face, Height, Width, Time, Flash;
            public bool Hopped;
        }

        public void SetActivityPaused(bool paused)
        {
            if (activityPaused == paused) return;
            activityPaused = paused;
            if (!paused) { EndSpecWork(); return; }
            EndManualMovement();
            touch.Clear();
            idleSeconds = 0f;
        }

        public void ApplyGrowth(string recipe, string species, int stage, string element)
        {
            if (!pet || pet.Matches(recipe, species, stage, element)) return;
            if (evolution != null && evolution.Next && evolution.Next.Matches(recipe, species, stage, element)) return;
            EndEvolution();
            ReplaceBuddy(RecipeBuddy.Spawn(transform, recipe, species, 0, true, stage, element), pet.Animator.FacingYaw);
        }

        private void ReplaceBuddy(RecipeBuddy next, float facing)
        {
            EndManualMovement();
            next.Equipment.Apply(equipmentIds, next.RenderLayer);
            pet.gameObject.SetActive(false);
            Destroy(pet.gameObject);
            pet = next;
            PlacePet();
            pet.Animator.ResetFacing(facing);
            pet.Pose(0f, Vector3.zero);
            pet.gameObject.SetActive(true);
        }

        public void PlayEvolution(string recipe, string species, int stage, string element, Action finished)
        {
            EndEvolution();
            if (!pet || pet.Matches(recipe, species, stage, element))
            {
                finished?.Invoke();
                return;
            }
            RecipeBuddy next = null;
            try
            {
                next = RecipeBuddy.Spawn(transform, recipe, species, 0, true, stage, element);
                next.Equipment.Apply(equipmentIds, next.RenderLayer);
                float facing = pet.Animator.FacingYaw;
                if (view && sun && !desktop && Zone != null && isActiveAndEnabled)
                {
                    var oldBounds = pet.VisibleBounds();
                    var newBounds = next.VisibleBounds();
                    var ext = Vector3.Max(oldBounds.extents, newBounds.extents);
                    next.gameObject.SetActive(false);
                    evolution = new EvolutionShot {
                        Next = next, Finished = finished, Facing = facing, Ground = pet.transform.position,
                        Height = Mathf.Max(oldBounds.max.y - pet.transform.position.y, newBounds.max.y - next.transform.position.y),
                        Width = new Vector2(ext.x, ext.z).magnitude, Face = pet.FaceHeight,
                        Tint = RecipeBuddy.ElementTint(element),
                        CameraPosition = view.transform.position, CameraRotation = view.transform.rotation,
                        Near = view.nearClipPlane, CameraSize = view.orthographicSize,
                        SunIntensity = sun.intensity, SunColor = sun.color,
                        ViewMask = view.cullingMask, BuddyLayer = next.RenderLayer,
                        CloseRotation = Quaternion.Euler(14f, view.transform.eulerAngles.y + 5f, 0f)
                    };
                    touch.Clear();
                    EndManualMovement();
                    evolution.Glow = EvolutionGlow.Create(transform, evolution.Ground, evolution.Tint, PortraitLayer);
                    // Draw the buddy after the yard on a separate depth buffer; walls and furniture can
                    // be immediately in front of a companion at a valid saved location.
                    evolution.PortraitCamera = new GameObject("진화 캐릭터 카메라").AddComponent<Camera>();
                    evolution.PortraitCamera.transform.SetParent(view.transform, false);
                    pet.SetRenderLayer(PortraitLayer);
                    next.SetRenderLayer(PortraitLayer);
                    view.cullingMask &= ~(1 << PortraitLayer);
                    SyncPortraitCamera(evolution);
                    return;
                }
                ReplaceBuddy(next, facing);
            }
            catch (Exception e)
            {
                Debug.LogWarning("진화 연출을 마치고 저장된 모습으로 돌아갑니다. " + e.Message);
                if (evolution != null) { EndEvolution(); return; }
                if (next && next != pet) Destroy(next.gameObject);
            }
            finished?.Invoke();
        }

        private static float Ease(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private void SyncPortraitCamera(EvolutionShot shot)
        {
            var portrait = shot.PortraitCamera;
            portrait.CopyFrom(view);
            portrait.clearFlags = CameraClearFlags.Depth;
            portrait.cullingMask = 1 << PortraitLayer;
            portrait.depth = view.depth + 1f;
            portrait.useOcclusionCulling = false;
        }

        private void AdvanceEvolution()
        {
            var shot = evolution;
            try
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .12f);
                float t = shot.Time += dt;
                const float change = 2.30f;
                if (t >= change && shot.Next)
                {
                    ReplaceBuddy(shot.Next, shot.Facing);
                    shot.Next = null;
                }
                if (t >= 3.48f && !shot.Hopped)
                {
                    shot.Hopped = true;
                    pet.Animator.PlayHappyBounce();
                }
                float lift = .46f * pet.BodyHeight * Ease(t, .84f, 1.98f) * (1f - Ease(t, 2.72f, 3.46f));
                float close = Ease(t, 0f, .88f) * (1f - Ease(t, 4.49f, 5.58f));
                float look = Mathf.DeltaAngle(shot.Facing, shot.CloseRotation.eulerAngles.y + 9f);
                float spin = look * close + 360f * Ease(t, 1.29f, 2.98f);
                pet.Pose(dt, Vector3.zero);
                pet.SetPresentation(lift, spin);
                float focusOnBody = Ease(t, .92f, 1.88f);
                float size = Mathf.Lerp(Mathf.Max(.47f, pet.BodyHeight * .46f),
                    Mathf.Max(shot.Height * .71f, shot.Width / Mathf.Max(.25f, view.aspect) * 1.13f), focusOnBody);
                Vector3 focus = shot.Ground + Vector3.up * (Mathf.Lerp(shot.Face, shot.Height * .53f, focusOnBody) + lift * .82f);
                float distance = Mathf.Max(4f, shot.Width * 2f + 2f);
                var rotation = Quaternion.Slerp(shot.CameraRotation, shot.CloseRotation, close);
                var homeFocus = shot.CameraPosition + shot.CameraRotation * (Vector3.forward * HomeCameraDistance);
                var aim = Vector3.Lerp(homeFocus, focus, close);
                view.transform.SetPositionAndRotation(aim + rotation * (Vector3.back * Mathf.Lerp(HomeCameraDistance, distance, close)),
                    rotation);
                view.orthographicSize = Mathf.Lerp(shot.CameraSize, size, close);
                view.nearClipPlane = Mathf.Lerp(shot.Near, Mathf.Max(.08f, distance - shot.Width - 1f), close);
                SyncPortraitCamera(shot);
                float glow = Ease(t, .63f, 1.54f) * (1f - Ease(t, 2.72f, 3.55f));
                shot.Flash = .78f * Ease(t, 2.10f, change) * (1f - Ease(t, change, 2.68f));
                sun.color = Color.Lerp(shot.SunColor, Color.Lerp(Color.white, shot.Tint, .2f), glow);
                sun.intensity = shot.SunIntensity + .32f * glow;
                shot.Glow.Draw(t, glow, shot.Height, view);
                if (t >= 5.58f) EndEvolution();
            }
            catch (Exception e)
            {
                Debug.LogWarning("진화 연출을 종료합니다. " + e.Message);
                EndEvolution();
            }
        }

        private void OnGUI()
        {
            if (evolution == null || evolution.Flash <= .002f || Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            var matrix = GUI.matrix;
            int depth = GUI.depth;
            GUI.depth = -10000;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = new Color(1f, .97f, .87f, evolution.Flash);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.matrix = matrix;
            GUI.depth = depth;
        }

        // Also used when changing scene or disabling the player mid-shot: the service has already saved growth.
        private void EndEvolution()
        {
            var shot = evolution;
            if (shot == null) return;
            evolution = null;
            try
            {
                if (shot.Next && pet) ReplaceBuddy(shot.Next, shot.Facing);
                else if (shot.Next) Destroy(shot.Next.gameObject);
                if (pet)
                {
                    pet.SetRenderLayer(shot.BuddyLayer);
                    pet.SetPresentation(0f, 0f);
                    pet.Animator.ResetFacing(shot.Facing);
                    pet.Pose(0f, Vector3.zero);
                }
                if (view)
                {
                    view.transform.SetPositionAndRotation(shot.CameraPosition, shot.CameraRotation);
                    view.orthographicSize = shot.CameraSize;
                    view.nearClipPlane = shot.Near;
                    view.cullingMask = shot.ViewMask;
                }
                if (sun) { sun.color = shot.SunColor; sun.intensity = shot.SunIntensity; }
            }
            finally
            {
                if (shot.PortraitCamera)
                {
                    shot.PortraitCamera.enabled = false;
                    Destroy(shot.PortraitCamera.gameObject);
                }
                if (shot.Glow) { shot.Glow.gameObject.SetActive(false); Destroy(shot.Glow.gameObject); }
                shot.Finished?.Invoke();
            }
        }
    }
}
