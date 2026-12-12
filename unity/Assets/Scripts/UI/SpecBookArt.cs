using UnityEngine;
using static NoteBuddy.UnityGame.BookInk;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private Texture2D specPaperStock;
        private static readonly Color BookLeather = new Color32(92, 49, 31, 255);
        private static readonly Color BookBrass = new Color32(218, 167, 86, 255);
        private static readonly Color BookIvory = new Color32(255, 249, 227, 255);

        // Both leaves share a single sheet of flecked paper. Keep it independent
        // of the game RNG and release the CPU pixels after the first upload.
        private static Texture2D MakeSpecPaper()
        {
            const int n = 512;
            var pixels = new Color32[n * n];
            uint seed = 314159;
            for (int y = 0; y < n; y++)
            {
                float v = (y + .5f) / n;
                float fibre = 0;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n;
                    seed = unchecked(1664525u * seed + 1013904223u);
                    float tooth = ((seed >> 24) - 127.5f) / 128;
                    fibre = .79f * fibre + tooth;
                    float rim = Mathf.Min(Mathf.Min(u, 1-u), Mathf.Min(v, 1-v));
                    float edge = Mathf.Clamp01(1 - 12 * rim);
                    float shade = 6 * edge * edge + 5 * (1-v) + 8 * (u-.5f) * (u-.5f)
                        + 2.5f * tooth + .8f * fibre;
                    pixels[y*n+x] = new Color32((byte)Mathf.Min(255, 255-shade*.72f),
                        (byte)(249-shade), (byte)(227-shade*1.48f), 255);
                }
            }
            var paper = new Texture2D(n, n, TextureFormat.RGBA32, false) {
                name = "SpecForge paper", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            paper.SetPixels32(pixels);
            paper.Apply(false, true);
            return paper;
        }

        private void DrawBinding(Rect spread, Rect left, Rect right, bool stacked)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!specPaperStock) specPaperStock = MakeSpecPaper();
            var cover = Inset(spread, -10);
            cover.height += 3;
            Fill(new Rect(cover.x+2,cover.y+6,cover.width,cover.height),new Color(.09f,.04f,.02f,.43f),18);
            Frame(cover,new Color32(52,31,24,255),BookLeather,18,2);
            Frame(Inset(cover,4),BookBrass,new Color32(133,73,38,255),15,1);
            void DrawLeaf(Rect leaf)
            {
                for (int i = 3; i > 0; --i)
                {
                    var edge = new Rect(leaf.x-i,leaf.y+i*2,leaf.width+2*i,leaf.height);
                    Frame(edge,SpecRule,new Color32(243,220,176,255),11);
                }
                Fill(leaf,BookIvory,10);
                GUI.DrawTexture(Inset(leaf,1),specPaperStock,ScaleMode.StretchToFill,true,0,Color.white,0,9);
            }
            DrawLeaf(left);
            DrawLeaf(right);

            // The paper catches a line of light just before it falls into the gutter.
            for (int i = 16; i > 0; --i)
            {
                float d = 1.55f * i;
                var fold = stacked ? new Rect(left.x+1,left.yMax-d,left.width-2,2*d)
                    : new Rect(left.xMax-d,left.y+1,2*d,left.height-2);
                Fill(fold,new Color(.39f,.17f,.05f,.052f-.0028f*i));
            }
            Fill(stacked ? new Rect(left.x,left.yMax-1,left.width,2)
                : new Rect(left.xMax-1,left.y,2,left.height),new Color(.41f,.20f,.09f,.7f));
            for (int i = 1; i <= 5; ++i)
            {
                float x = stacked ? left.x+left.width*i/6 : left.xMax;
                float y = stacked ? left.yMax : left.y+left.height*i/6;
                float dx = stacked ? 0 : 8, dy = stacked ? 7 : 0;
                for (int sign=-1; sign<=1; sign+=2)
                {
                    Dot(x+sign*dx,y+sign*dy,3.8f,BookBrass);
                    Dot(x+sign*dx,y+sign*dy,2.8f,BookLeather);
                }
                Stroke(x-dx,y-dy+1,x+dx,y+dy+1,BookLeather,3.4f);
                Stroke(x-dx,y-dy,x+dx,y+dy,BookIvory,2);
            }
            // A short ribbon is clear of the scroll track and never covers the text.
            float tab = right.xMax-42, top = right.y-7, h = stacked ? 27 : 47;
            Fill(new Rect(tab-11,top+2,25,h+2),new Color(.22f,.10f,.06f,.23f),2);
            Fill(new Rect(tab-12,top,24,h),SpecRust,2);
            Fill(new Rect(tab-10,top+1,20,h-1),new Color32(184,66,45,255));
            for (int i=0; i<9; ++i)
            {
                float w = 12-i*1.35f;
                Fill(new Rect(tab-12,top+h+i-1,w,1.2f),SpecRust);
                Fill(new Rect(tab+12-w,top+h+i-1,w,1.2f),SpecRust);
            }
            Stroke(tab-9,top+2,tab-9,top+h,BookBrass,1);
            Stroke(tab+9,top+2,tab+9,top+h,BookBrass,1);
            float centre = top+h*.54f;
            Stroke(tab-4,centre,tab+4,centre,BookIvory,1.5f);
            Stroke(tab,centre-5,tab,centre+5,BookIvory,1.5f);
            Dot(tab,centre,2.5f,BookBrass);
        }

        // Scroll input and the clipping rectangle still belong to BeginScrollView.
        // Paint a brass grip over its thumb using the same track geometry.
        private static void DrawSpecScroll(Rect area, float full, float scroll)
        {
            if (Event.current.type != EventType.Repaint || full <= area.height) return;
            float proportion = Mathf.Clamp01(scroll / (full-area.height));
            var track = new Rect(area.xMax-17,area.y,17,area.height);
            Fill(track,SpecPaper);
            track.yMin += GUI.skin.verticalScrollbarUpButton.fixedHeight;
            track.yMax -= GUI.skin.verticalScrollbarDownButton.fixedHeight;
            float length = Mathf.Min(track.height,Mathf.Max(18,track.height*area.height/full));
            var grip = new Rect(track.x+3,track.y+(track.height-length)*proportion,11,length);
            Fill(new Rect(track.x+7,track.y,3,track.height),SpecRule,1.5f);
            Frame(grip,SpecGreen,new Color32(78,134,108,255),5);
            for (int i=-1; i<=1; i++) Fill(new Rect(grip.x+2,grip.center.y+3*i,7,1.3f),BookIvory);
            for (int i=0; i<9; i++)
            {
                var fade = SpecPaper;
                fade.a = 1-i/9f;
                if (proportion > 0) Fill(new Rect(area.x,area.y+i,area.width-18,1.3f),fade);
                if (proportion < 1) Fill(new Rect(area.x,area.yMax-i-1.3f,area.width-18,1.3f),fade);
            }
        }

        private void DrawSpecKey(string id, Rect box, string label, bool enabled, bool hover, bool primary)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool confirm = id == "spec.confirm", save = id == "spec.save";
            bool locked = id == "spec.execute" && !projectSpec.verifyPassed;
            bool filled = enabled && primary;
            var accent = confirm ? SpecRust : SpecGreen;
            var text = !enabled ? SpecMuted : filled ? BookIvory : id == "spec.execute" ? SpecGreen : SpecInk;
            var face = !enabled ? (Color)new Color32(219,207,181,255) : filled ? accent : BookIvory;
            if (hover) face = Color.Lerp(face,filled ? Color.white : BookBrass,filled ? .12f : .22f);
            if (enabled && GUI.GetNameOfFocusedControl() == id) Fill(Inset(box,-2),BookBrass,7);
            Frame(box,BookLeather,Color.Lerp(BookLeather,face,.58f),6);
            box.height -= 2;
            Frame(box,BookLeather,face,6,1.2f);
            if (filled) Frame(Inset(box,3),Color.Lerp(face,BookIvory,.36f),face,4);
            int size = filled ? 16 : 15;
            buttonCaption.text = label;
            float textWidth = box.width - (locked ? 29 : 12);
            float width = ink.Style(size,true,sansOnly:true).CalcSize(buttonCaption).x;
            while (size>11 && width>textWidth)
                width = ink.Style(--size,true,sansOnly:true).CalcSize(buttonCaption).x;
            if (locked)
            {
                float x = box.center.x-width/2-15, y = box.center.y;
                Frame(new Rect(x+1,y-7,9,12),text,face,4,2);
                Fill(new Rect(x,y-1,11,9),text,2);
                Dot(x+5.5f,y+3,1.4f,face);
                box.xMin += 19;
            }
            else if (save && width+37 < box.width)
            {
                float x = box.center.x-width/2-16, y = box.center.y;
                Fill(new Rect(x,y-7,12,14),text,2);
                Fill(new Rect(x+3,y-6,6,4),face);
                Fill(new Rect(x+2,y+1,8,5),face);
                box.xMin += 20;
            }
            ink.HudText(box,label,size,text,true,TextAnchor.MiddleCenter);
        }
    }
}
