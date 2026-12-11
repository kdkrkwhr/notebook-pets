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
        private static readonly Color HudCream = new Color(.995f,.976f,.91f,.94f);
        private static readonly Color HudEdge = new Color(.48f,.52f,.39f,.78f);
        private static readonly Color HudShade = new Color(.12f,.17f,.09f,.16f);

        private void Icon(Rect r, HudIcon icon)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!hudIcons) hudIcons = Resources.Load<Texture2D>("Hideout/HudIcons");
            if (hudIcons) GUI.DrawTextureWithTexCoords(r,hudIcons,new Rect((int)icon/14f,0,1f/14f,1));
        }

        private void Pill(Rect r, bool hover = false)
        {
            Fill(new Rect(r.x,r.y+2,r.width,r.height), HudShade, r.height/2);
            Frame(r, hover ? Green : HudEdge, hover ? Paper : HudCream, r.height/2);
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
            Pill(r,hover && enabled);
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
            Fill(box, Forest, 8);
            ink.Text(box,hudTooltip,13,Paper,anchor:TextAnchor.MiddleCenter);
        }

        private void Gauge(float x, float y, HudIcon icon, int value, Color fill, string name)
        {
            var bounds = new Rect(x,y,64,17);
            Icon(new Rect(x,y,17,17),icon);
            var track = new Rect(x+20,y+5,42,7);
            Fill(track, Hex("DCDDCB"), 4);
            Fill(new Rect(track.x,track.y,track.width*Mathf.Clamp01(value/100f),track.height), fill, 4);
            HoverHint(bounds, name+"  "+value+" / 100");
        }
    }
}
