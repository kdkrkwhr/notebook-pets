using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    // Each saved notebook keeps its own surface, accent and contrast direction.
    // Blend a little walnut or parchment into the HUD, never the journal pages.
    internal readonly struct HudPalette
    {
        internal readonly Color Face, Edge, Lip, Highlight, Hover, Text, Hint, Well, Gold, Track, Inlay;

        internal HudPalette(NotebookTheme theme)
        {
            bool dark = theme.Paper.grayscale < .5f;
            Color milk = new Color32(255,245,217,255), wood = new Color32(106,62,38,255);
            Face = Color.Lerp(theme.Surface, dark ? wood : milk, dark ? .43f : .48f);
            Text = Color.Lerp(theme.Ink, dark ? milk : new Color32(69,38,20,255), .67f);
            Hint = Color.Lerp(Text, Face, .22f);
            Edge = Color.Lerp(theme.Frame, new Color32(75,45,30,255), .77f);
            Lip = Color.Lerp(theme.Frame, dark ? new Color32(206,143,84,255) : new Color32(185,119,61,255), .61f);
            Highlight = Color.Lerp(Face, dark ? milk : Color.white, dark ? .24f : .81f);
            Hover = Color.Lerp(Face, dark ? theme.Accent : theme.Gold, dark ? .19f : .15f);
            Well = Color.Lerp(Face, dark ? theme.Page : theme.Frame, dark ? .52f : .35f);
            Gold = Color.Lerp(theme.Gold, dark ? new Color32(255,220,137,255) : wood, .53f);
            Track = Color.Lerp(Well, Text, dark ? .12f : .18f);
            Inlay = Color.Lerp(Face, dark ? milk : wood, .085f);
        }
    }

    public sealed partial class BirthScreen
    {
        private enum HudIcon { Book, Desktop, Door, Settings, Brush, Meal, Snack, Hand, Ball, Sleep, Speech, Send, Coin, Heart }
        private Texture2D hudIcons;
        private Rect tooltipAnchor;
        private string hudTooltip;
        private static HudPalette Hud => NotebookTheme.Current.Hud;
        private static readonly Color HudShade = new Color(.13f,.064f,.032f,.27f);

        private void Icon(Rect r, HudIcon icon)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!hudIcons) hudIcons = Resources.Load<Texture2D>("Hideout/HudIcons");
            if (hudIcons) GUI.DrawTextureWithTexCoords(r,hudIcons,new Rect((int)icon/14f,0,1f/14f,1));
        }

        private static void HudPanel(Rect r, bool hover = false, bool inset = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            var ink = Hud;
            float radius = Mathf.Min(13f, r.height * .34f);
            // Round the same live rect at every UI scale. The lower edge stays
            // darker than the top bevel, like the lip of a wooden key.
            if (!inset) Fill(new Rect(r.x+.7f,r.y+2.1f,r.width,r.height), HudShade, radius);
            Fill(r, ink.Edge, radius);
            var trim = Inset(r, 1f);
            Fill(trim, hover ? ink.Gold : ink.Lip, radius-1);
            var face = Inset(trim, .8f);
            face.height -= 1.25f;
            Fill(face, inset ? ink.Edge : ink.Highlight, radius-1.8f);
            face.yMin += 1f;
            Fill(face, hover ? ink.Hover : inset ? ink.Well : ink.Face, radius-2);
        }

        private float DockWidth(string caption) => narrow ? 36 :
            46 + Mathf.Ceil(ink.Style(13, true).CalcSize(new GUIContent(caption)).x);

        private void HoverHint(Rect r, string label)
        {
            if (r.Contains(Event.current.mousePosition)) { hudTooltip = label; tooltipAnchor = r; }
        }

        private bool HudButton(string id, Rect r, HudIcon icon, string caption, string tooltip, bool available = true,
            bool grouped = false)
        {
            bool enabled = GUI.enabled && available;
            bool hover = r.Contains(Event.current.mousePosition);
            Register(id,r);
            ObserveButtonLabel(id,tooltip);
            if (hover && enabled && (!grouped || caption != tooltip)) HoverHint(r,tooltip);
            using var motion = motions.Button(id, r, enabled);
            bool mini = icon == HudIcon.Send || icon == HudIcon.Speech;
            if (!grouped) HudPanel(r, hover && enabled, mini);
            else if (hover && enabled) Frame(Inset(r, 3), Hud.Gold, Hud.Hover, 8);
            var prev = GUI.color;
            if (!enabled) GUI.color = new Color(prev.r, prev.g, prev.b, prev.a*.53f);
            DrawHudCaption(id, r, icon, caption, grouped);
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

        private void DrawHudCaption(string id, Rect r, HudIcon icon, string caption, bool grouped)
        {
            if (Event.current.type != EventType.Repaint) return;
            float art = Mathf.Min(22, r.height-10);
            if (caption.Length == 0)
            {
                if (grouped) art = r.height * .74f;
                Icon(new Rect(r.center.x-art/2, r.center.y-art/2-.55f, art, art), icon);
                return;
            }

            // Keep short and long translations centred as a single icon/label pair.
            bool stacked = grouped && StackCareIcons;
            int size = stacked ? 17 : (grouped && !GameLanguage.English ? 12 : 13);
            float available = stacked ? r.width - 8 : r.width - art - (grouped ? 12 : 14);
            buttonCaption.text = caption;
            float word = HudLabelWidth(size);
            while (word > available && size > 10) word = HudLabelWidth(--size);
            Rect text;
            if (stacked)
            {
                Icon(new Rect(r.center.x-12, r.y+3, 24, 24), icon);
                text = new Rect(r.x+4, r.y+25, available, r.height-26);
            }
            else
            {
                float tx = grouped ? r.center.x - (art + 4 + word)*.5f : r.x+7;
                if (art >= 19) Dot(tx+art*.5f, r.center.y-.55f, art*.5f+.8f, Hud.Inlay);
                Icon(new Rect(tx,r.center.y-art/2-.55f,art,art),icon);
                text = grouped ? new Rect(tx+art+3, r.y-1, word+2, r.height)
                               : new Rect(tx+art+2, r.y-1, available, r.height);
            }
            CheckDockCaption(id, r, text, caption, size);
            ink.HudText(text, caption, size, Hud.Text, anchor:TextAnchor.MiddleCenter);
        }

        private float HudLabelWidth(int size, bool bold = true)
            => ink.Style(size*2, bold, sansOnly:true).CalcSize(buttonCaption).x * .5f;

        private void DrawHudTooltip()
        {
            if (string.IsNullOrEmpty(hudTooltip) || settingsOpen || resetOpen || AdventureOpen) return;
            bool chat = world.Zone == "room" && homeHint.Contains(tooltipAnchor.center);
            int size = chat && StackCareIcons ? 16 : 13;
            buttonCaption.text = hudTooltip;
            float label = chat ? HudLabelWidth(size, false) : ink.Style(13).CalcSize(buttonCaption).x;
            float width = Mathf.Min(vw - 20, label+22);
            float y = tooltipAnchor.center.y > vh*.5f ? tooltipAnchor.y-33 : tooltipAnchor.yMax+5;
            var box = new Rect(Mathf.Clamp(tooltipAnchor.center.x-width/2,8,vw-width-8),y,width,28);
            if (chat)
            {
                // Keep the chat hint clear of the care actions, including Sleep.
                if (homeHint.xMax + 6 + width <= vw-8)
                    box.position = new Vector2(homeHint.xMax+6, tooltipAnchor.center.y-box.height/2);
                else box.y = homeHint.y - box.height - 5;
            }
            HudPanel(box);
            ink.HudText(box, hudTooltip, size, Hud.Text, false, TextAnchor.MiddleCenter);
        }

        private void BadgeGlint(Rect bounds, AtelierMotion.Counter badge)
        {
            if (!badge.Gained || Event.current.type != EventType.Repaint) return;
            // A leading glint and two small delayed points sit above the number,
            // clear of the last digit even when it rolls over to three figures.
            float t = Mathf.Clamp01(badge.Age / .68f);
            float radius = Mathf.Sin(t * Mathf.PI) * 4.4f;
            float x = bounds.xMax - 4 + 4*t;
            float y = bounds.y + 1 - 9*t;
            var tint = Color.Lerp(Hud.Gold, Color.white, .38f);
            Stroke(x-radius*.73f, y, x+radius*.73f, y, tint, 1.4f);
            Stroke(x, y-radius, x, y+radius, tint, 1.4f);
            Dot(x, y, radius*.407f, Hud.Gold);
            Dot(x-7-6*t, y+1+3*t, radius*.38f, Hud.Gold);
            Dot(x+3+3*t, y+3, radius*.24f, tint);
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
            Fill(track, Hud.Track, 3.5f);
            var level = new Rect(track.x,track.y,track.width*Mathf.Clamp01(badge.Value/100f),track.height);
            Fill(level, fill, 3.5f);
            if (level.width > 5f)
                Fill(new Rect(level.x+2,level.y+1,level.width-4,1.5f), Color.Lerp(fill, Color.white, .34f), .75f);
            ink.HudText(new Rect(x+43, y-1, 23, 18), Mathf.RoundToInt(badge.Value).ToString(), 11, Hud.Text,
                anchor:TextAnchor.MiddleCenter);
            BadgeGlint(bounds, badge);
            HoverHint(bounds, name+"  "+value+" / 100");
        }
    }
}
