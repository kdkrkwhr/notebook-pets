using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed class DesktopPetOverlay : MonoBehaviour
    {
        public bool Active { get; private set; }
        public bool MenuOpen { get; private set; }
        public bool ChatOpen { get; private set; }
        public bool OfficeOpen { get; private set; }
        public event Action<string[]> DocumentDropped;
        public Vector2 Foot { get; private set; }
        public event Action PetClicked;
        public event Action Returned;
        public event Action<string> WindowFailed;
        private HideoutWorld world;
        private DesktopPetWindow window;
        private Func<bool> interacting;
        private Rect panel;
        private Vector2 pressedAt, grabOffset;
        private int direction = -1;
        private bool pressed, dragging;
        private float restUntil;

        public void Enter(HideoutWorld home, Func<bool> pause)
        {
            if (Active || !home) return;
            world = home;
            interacting = pause;
            window = new DesktopPetWindow();
            try
            {
                window.Enter();
                Foot = new Vector2(Screen.width * .68f, GroundLine);
                world.EnterDesktop(Foot);
                Active = true;
                restUntil = Time.unscaledTime + 1.8f;
            }
            catch
            {
                try { world.ExitDesktop(); }
                finally { window.Dispose(); window = null; }
                throw;
            }
        }

        internal static float GroundLine => Mathf.Clamp(Screen.height * .018f, 9f, 22f);
        private Vector2 ClampFoot(Vector2 point)
        {
            float side = Mathf.Min(Screen.width * .26f, 94f * world.DesktopScale);
            float top = Mathf.Min(Screen.height * .48f, 163f * world.DesktopScale);
            return new Vector2(Mathf.Clamp(point.x, side, Screen.width - side),
                Mathf.Clamp(point.y, GroundLine, Screen.height - top));
        }

        // The UI supplies its actual client rectangle, in Unity bottom-left pixels.
        public void SetPanel(Rect rect) => panel = rect;
        internal Rect OfficeBounds => Active && OfficeOpen ? panel : default;
        internal bool PanelContains(Vector2 point) => panel.Contains(point);
        public void ClosePanel() { MenuOpen = ChatOpen = OfficeOpen = false; panel = Rect.zero; }
        internal void OpenMenu() { ClosePanel(); MenuOpen = true; }
        public void OpenOffice() { ClosePanel(); OfficeOpen = true; }
        public void OpenChat() { MenuOpen = false; ChatOpen = true; panel = Rect.zero; }

        private void Update()
        {
            if (!Active || world == null) return;
            Vector2 cursor = window.CursorPixel;
            bool hit = world.PetUnderScreenPoint(cursor);
            bool overPanel = (MenuOpen || ChatOpen || OfficeOpen) && panel.Contains(cursor);
            try
            {
                window.Refresh();
                window.SetPassThrough(!pressed && !hit && !overPanel);
            }
            catch (InvalidOperationException ex)
            {
                Leave();
                WindowFailed?.Invoke(ex.Message);
                return;
            }
            if (window.TryReceive(out var path, out var point) && !world.InteractionBusy &&
                (world.PetUnderScreenPoint(point) || (OfficeOpen && panel.Contains(point))))
            {
                DocumentDropped?.Invoke(path);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (MenuOpen || ChatOpen || OfficeOpen) ClosePanel();
                else if (!world.InteractionBusy) Leave();
                return;
            }
            if (Input.GetMouseButtonDown(1) && hit && !pressed)
            {
                if (MenuOpen) ClosePanel();
                else OpenMenu();
            }
            if (Input.GetMouseButtonDown(0) && hit && !overPanel && !world.InteractionBusy)
            {
                ClosePanel();
                pressed = true;
                dragging = false;
                pressedAt = cursor;
                grabOffset = Foot - cursor;
            }
            float speed = 0f;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (pressed)
            {
                dragging |= (cursor - pressedAt).sqrMagnitude >= 36f;
                if (dragging) Foot = ClampFoot(cursor + grabOffset);
                if (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0))
                {
                    bool pet = !dragging && hit;
                    pressed = dragging = false;
                    restUntil = Time.unscaledTime + 4f;
                    if (pet) PetClicked?.Invoke();
                }
            }
            else if (!MenuOpen && !ChatOpen && !OfficeOpen && !hit && !interacting() && Time.unscaledTime >= restUntil)
            {
                float pace = Mathf.Clamp(Screen.height * .052f, 30, 76);
                Vector2 next = Foot + Vector2.right * (direction * pace * dt);
                next.y = Mathf.MoveTowards(next.y, GroundLine, dt * pace * .65f);
                Vector2 clamped = ClampFoot(next);
                speed = dt > 0 ? (clamped.x - Foot.x) / dt : 0;
                if (Mathf.Abs(clamped.x - next.x) > .01f)
                {
                    direction = -direction;
                    restUntil = Time.unscaledTime + 1.2f;
                }
                Foot = clamped;
            }
            Foot = ClampFoot(Foot);
            world.PoseDesktop(Foot, speed);
        }

        public void Leave()
        {
            if (!Active) return;
            Active = false;
            ClosePanel();
            pressed = dragging = false;
            try { if (world) world.ExitDesktop(); }
            finally { window?.Dispose(); window = null; }
            Returned?.Invoke();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) pressed = dragging = false;
        }
        private void OnDisable() => Leave();
        private void OnApplicationQuit() => Leave();
    }
}
