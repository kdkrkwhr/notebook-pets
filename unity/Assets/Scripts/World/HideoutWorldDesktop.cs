using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class HideoutWorld
    {
        // Fixed world scale keeps a standing 1.36-unit recipe about 120 pixels
        // tall even on an ultrawide desktop or when the taskbar changes size.
        private float DesktopPixelsPerUnit => 96f * desktopPetScale;
        private float desktopPetScale = 1;
        private bool desktopPaper;
        private bool desktop;
        private Vector2 desktopFoot, homeLocation;
        private float desktopSpeed, homeFacing;
        private Color homeBackground;

        public void EnterDesktop(Vector2 footPixels)
        {
            if (ActivityBlocked || !pet || !view || Zone == null || !isActiveAndEnabled) return;
            if (desktop) { PoseDesktop(footPixels, 0); return; }
            if (Visiting) ReturnFromAnnex();
            if (Visiting) return;
            EndTrail();
            ExitPhotoMode();
            visuals.SetWorldVisible(false);
            desktopPetScale = DesktopAppearance.Scale;
            desktopPaper = DesktopAppearance.Paper;
            EndHousingEdit();
            CancelCare();
            touch.Clear();
            StopWalking();
            effects.Clear();
            homeLocation = location;
            homeFacing = pet.Animator.FacingYaw;
            homeBackground = view.backgroundColor;
            desktop = true;
            desktopFoot = footPixels;
            desktopSpeed = 0;
            if (yard) yard.gameObject.SetActive(false);
            if (room) room.gameObject.SetActive(false);
            stage.gameObject.SetActive(false);
            location = Vector2.zero;
            PlacePet();
            pet.Animator.ResetFacing(-15f);
            pet.Pose(0, Vector3.zero);
            view.backgroundColor = Color.clear;
            DesktopCameraPose();
        }

        public void PoseDesktop(Vector2 footPixels, float horizontalPixelsPerSecond)
        {
            if (!desktop) return;
            desktopFoot = footPixels;
            desktopSpeed = horizontalPixelsPerSecond;
            DesktopCameraPose();
        }

        private void DesktopCameraPose()
        {
            view.orthographicSize = Mathf.Max(1f, view.pixelHeight) / (2f * DesktopPixelsPerUnit);
            var cameraPose = view.transform;
            cameraPose.rotation = Quaternion.LookRotation(new Vector3(0, -.38f, 1f), Vector3.up);
            Vector2 offset = (desktopFoot - view.pixelRect.center) / DesktopPixelsPerUnit;
            cameraPose.position = transform.position - cameraPose.forward * 27f - cameraPose.right * offset.x - cameraPose.up * offset.y;
            pet.Segments.SetScreenFloor(view, DesktopPetOverlay.GroundLine);
            UpdateDesktopPaper();
        }

        private List<Vector2> DesktopServingRoute(out Vector2 meal)
        {
            Vector3 pixel = view.WorldToScreenPoint(pet.transform.position);
            var rect = view.pixelRect;
            float roomNeeded = (pet.FeedingReach + 1.4f) * DesktopPixelsPerUnit;
            float side = -Mathf.Sin(pet.Animator.FacingYaw * Mathf.Deg2Rad);
            if (Mathf.Abs(side) < .25f) side = pixel.x < rect.center.x ? 1f : -1f;
            if (rect.xMax - pixel.x < roomNeeded) side = -1f;
            if (pixel.x - rect.xMin < roomNeeded) side = 1f;
            float towardsUser = pixel.y < rect.yMin + 35f ? -.25f : .25f;
            Vector2 direction = new Vector2(Mathf.Sign(side), towardsUser).normalized;
            var approach = location + .85f * direction;
            meal = approach + pet.FeedingReach * direction;
            return new List<Vector2> { approach };
        }

        public void ExitDesktop()
        {
            if (!desktop) return;
            CancelCare();
            touch.Clear();
            StopWalking();
            effects.Clear();
            desktop = false;
            if (paperBacking) paperBacking.SetActive(false);
            visuals.SetWorldVisible(true);
            pet.Segments.SetScreenFloor(null, 0f);
            desktopSpeed = 0;
            location = homeLocation;
            stage.gameObject.SetActive(true);
            if (yard) yard.gameObject.SetActive(Zone == "yard");
            if (room) room.gameObject.SetActive(Zone == "room");
            hasCameraPose=false;
            view.backgroundColor = homeBackground;
            PlacePet();
            pet.Animator.ResetFacing(homeFacing);
            pet.Pose(0, Vector3.zero);
            CameraPose();
        }
    }
}
