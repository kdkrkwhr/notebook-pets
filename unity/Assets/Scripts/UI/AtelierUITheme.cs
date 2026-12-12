using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private enum HudIcon { Book, Desktop, Door, Settings, Brush, Meal, Snack, Hand, Ball, Sleep, Speech, Send, Coin, Heart }
        private Texture2D hudIcons;
        private Rect tooltipAnchor;
        private string hudTooltip;
        private static readonly Color HudShade = new Color(.035f,.035f,.06f,.27f);

        private void Icon(Rect r, HudIcon icon)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!hudIcons) hudIcons = Resources.Load<Texture2D>("Hideout/HudIcons");
            if (hudIcons) GUI.DrawTextureWithTexCoords(r,hudIcons,new Rect((int)icon/14f,0,1f/14f,1));
        }

        private static void HudPanel(Rect r, bool hover = false)
        {
            Fill(new Rect(r.x+1,r.y+2,r.width,r.height), HudShade, 5);
            Frame(r, hover ? Green : DarkLine, hover ? NotebookTheme.Current.Hover : Paper, 5, 1.4f);
        }

        private float DockWidth(string caption) => narrow ? 36 :
            46 + Mathf.Ceil(ink.Style(13, true).CalcSize(new GUIContent(caption)).x);

        private void HoverHint(Rect r, string label)
        {
            if (r.Contains(Event.current.mousePosition)) { hudTooltip = label; tooltipAnchor = r; }
        }

        private bool HudButton(string id, Rect r, HudIcon icon, string caption, string tooltip, bool available = true)
        {
            bool enabled = GUI.enabled && available;
            bool hover = r.Contains(Event.current.mousePosition);
            Register(id,r);
            ObserveButtonLabel(id,tooltip);
            if (hover && enabled) HoverHint(r,tooltip);
            using var motion = motions.Button(id, r, enabled);
            HudPanel(r,hover && enabled);
            float art = Mathf.Min(23,r.height-9);
            float tx = caption.Length == 0 ? r.center.x-art*.5f : r.x+8;
            var prev = GUI.color;
            if (!enabled) GUI.color = new Color(prev.r, prev.g, prev.b, prev.a*.53f);
            Icon(new Rect(tx,r.center.y-art/2,art,art),icon);
            if (caption.Length != 0)
                ink.Text(new Rect(tx+art+4,r.y,r.xMax-tx-art-10,r.height),caption,13,Ink,true,anchor:TextAnchor.MiddleCenter);
            GUI.color = prev;
            bool before = GUI.enabled;
            GUI.enabled = enabled;
            GUI.SetNextControlName(id);
            bool pressed = BookButton(r);
            GUI.enabled = before;
#if UNITY_STANDALONE_WIN
            pressed |= HudProbePressed(id,enabled);
#endif
            return pressed;
        }

        private void DrawHudTooltip()
        {
            if (string.IsNullOrEmpty(hudTooltip) || settingsOpen || resetOpen || AdventureOpen) return;
            float width = Mathf.Min(vw - 20, ink.Style(13).CalcSize(new GUIContent(hudTooltip)).x+22);
            float y = tooltipAnchor.center.y > vh*.5f ? tooltipAnchor.y-33 : tooltipAnchor.yMax+5;
            var box = new Rect(Mathf.Clamp(tooltipAnchor.center.x-width/2,8,vw-width-8),y,width,28);
            Frame(box, Line, Paper, 5);
            ink.Text(box,hudTooltip,13,Ink,anchor:TextAnchor.MiddleCenter);
        }

        private void BadgeGlint(Rect bounds, AtelierMotion.Counter badge)
        {
            if (!badge.Gained || Event.current.type != EventType.Repaint) return;
            float progress = badge.Age / .68f;
            float radius = Mathf.Sin(progress * Mathf.PI) * 4f;
            float x = bounds.xMax - 2 + progress * 3f;
            float y = bounds.y + 4 - progress * 8;
            Stroke(x-radius, y, x+radius, y, Amber, 1.6f);
            Stroke(x, y-radius, x, y+radius, Amber, 1.6f);
            Dot(x-7, y+4, radius*.4f, Green);
        }

        private void Gauge(float x, float y, HudIcon icon, int value, Color fill, string name)
        {
            var bounds = new Rect(x,y,64,17);
            var badge = icon == HudIcon.Meal ? fullnessBadge : bondBadge;
            badge.Sync(value);
            using var motion = new AtelierMotion.Scope(bounds.center,
                badge.Gained ? AtelierMotion.Bounce(badge.Age, .13f) : 1f);
            Icon(new Rect(x,y,17,17),icon);
            var track = new Rect(x+19,y+5,24,7);
            Fill(track, Line, 3);
            Fill(new Rect(track.x,track.y,track.width*Mathf.Clamp01(badge.Value/100f),track.height), fill, 3);
            ink.Text(new Rect(x+43, y-1, 23, 18), Mathf.RoundToInt(badge.Value).ToString(), 11, Forest,
                true, anchor:TextAnchor.MiddleCenter);
            BadgeGlint(bounds, badge);
            HoverHint(bounds, name+"  "+value+" / 100");
        }
    }
}
