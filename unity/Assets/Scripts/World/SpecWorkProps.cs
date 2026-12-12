using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // The writing desk and travel chest belong to the baked diorama. These removable pieces use the same paint.
    internal sealed class SpecWorkProps : System.IDisposable
    {
        private static readonly Color32 Wood = new Color32(144,75,45,255), Honey = new Color32(234,159,70,255),
            Brass = new Color32(255,197,73,255), Ink = new Color32(34,87,82,255), Red = new Color32(203,73,51,255),
            Page = new Color32(255,241,185,255), Rim = new Color32(232,201,139,255);
        private readonly Transform root, book, pencil, bench, wheel;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Material paint;
        private bool building;
        internal Vector3 Surface { get; private set; }
        // Turn toward the near corner of the mat or the centre of the writing page.
        internal Vector3 Focus => building ? Surface + new Vector3(-.34f,0,-.40f)
                                           : Surface + book.localRotation * Vector3.left * .20f;

        // The tool, the eyes and the follow-through all use the same contact times.
        internal struct Stroke
        {
            public Vector3 Target;
            public float Press, Lift, Follow;
        }
        private static readonly Vector3 Pin = new Vector3(0,.115f,-.098f);
        private const float Cycle = 1.4f, FirstClick = .42f, SecondClick = 1.02f;

        internal SpecWorkProps(Transform parent, Material material)
        {
            root = new GameObject("Atelier · project").transform;
            root.SetParent(parent,false);
            paint = material;
            var g = new DungeonMesh();
            g.Block(Vector3.zero,.88f,.055f,.56f,Ink);
            for (int side=-1; side<=1; side+=2)
            {
                g.Block(new Vector3(.207f*side,.045f,0),.40f,.05f,.51f,Rim);
                g.Block(new Vector3(.207f*side,.074f,0),.39f,.015f,.5f,Page);
                for (int row=0; row<5; row++)
                    g.Block(new Vector3(.20f*side,.084f,.16f-.074f*row),row==4 ? .16f : .28f,.006f,
                        row==0 ? .034f : .017f,row==0 ? Ink : Wood);
            }
            g.Block(new Vector3(.32f,.09f,-.21f),.065f,.015f,.21f,Red);
            g.Prism(new Vector3(.29f,.106f,-.13f),.118f,.032f,.118f,Red);
            g.Prism(new Vector3(.29f,.126f,-.13f),.058f,.016f,.058f,Brass,5);
            book = Piece("Open notebook",g);

            g = new DungeonMesh();
            g.Prism(new Vector3(0,.02f,0),.007f,.04f,.007f,Ink,6,5);
            g.Prism(new Vector3(0,.082f,0),.035f,.085f,.035f,Page,6,2.45f);
            g.Prism(new Vector3(0,.32f,0),.086f,.39f,.086f,Brass,6);
            g.Prism(new Vector3(0,.53f,0),.092f,.052f,.092f,Ink,8);
            g.Prism(new Vector3(0,.59f,0),.089f,.074f,.089f,Red,8,.84f);
            pencil = Piece("Pencil",g);

            // A folding work surface on the chest. All parts stay inside its solid footprint.
            g = new DungeonMesh();
            g.Block(Vector3.down*.08f,1.45f,.125f,1.10f,Wood);
            for (int i=-1; i<=1; i++)
                g.Block(new Vector3(0,-.014f,i*.36f),1.42f,.045f,.345f,Honey);
            g.Block(new Vector3(-.16f,.026f,0),.9f,.03f,.8f,Ink);
            for (int side=-1; side<=1; side+=2)
            {
                g.Block(new Vector3(-.16f,.052f,.31f*side),.77f,.032f,.024f,Rim);
                g.Block(new Vector3(.48f,.115f,.22f*side),.23f,.215f,.27f,side<0 ? Red : Ink);
                g.Prism(new Vector3(.48f,.26f,.22f*side),.16f,.08f,.16f,Brass,8);
                g.Block(new Vector3(-.16f,.097f,.18f*side),.15f,.15f,.097f,Wood);
            }
            g.Limb(new Vector3(-.16f,.30f,-.28f),new Vector3(-.16f,.30f,.28f),.075f,1,Ink);
            bench = Piece("Travel chest workbench",g);
            g = new DungeonMesh();
            g.Limb(Vector3.forward*-.06f,Vector3.forward*.06f,.46f,1,Brass,12);
            g.Limb(Vector3.forward*-.08f,Vector3.forward*.08f,.33f,1,Red,12);
            g.Limb(Vector3.forward*-.10f,Vector3.forward*.10f,.13f,1,Brass,8);
            // An off-centre pin makes each turn legible even between identical teeth.
            g.Limb(Pin + Vector3.forward*.019f,Pin,.052f,1,Brass,8);
            for (int i=0; i<10; i++)
            {
                var turn = Quaternion.Euler(0,0,i*36);
                g.Form(turn*(Vector3.up*.226f),new Vector3(.085f,.10f,.085f),Brass,4,1,1,turn);
            }
            wheel = Piece("Brass gear",g);
        }

        private Transform Piece(string label, DungeonMesh model)
        {
            var item = new GameObject(label);
            item.transform.SetParent(root,false);
            Mesh mesh = model.Bake(label);
            meshes.Add(mesh);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return item.transform;
        }

        internal void Stage(string phase)
        {
            building = phase == "executing_spec";
            bool showing = phase == "spec_ready" || phase == "execution_done";
            Surface = building ? AtelierRoom.Chest + new Vector3(3.36f,.95f,-.76f)
                               : AtelierRoom.Desk + new Vector3(1.27f,1.13f,2.04f);
            bench.gameObject.SetActive(building);
            wheel.gameObject.SetActive(building);
            book.gameObject.SetActive(!building && !showing);
            pencil.gameObject.SetActive(!building && !showing);
            if (building)
            {
                bench.localPosition = Surface;
                wheel.localPosition = Surface+new Vector3(-.16f,.30f,0);
            }
            else if (!showing)
            {
                book.localPosition = Surface;
                book.localRotation = Quaternion.Euler(0,-18,0);
                book.localScale = Vector3.one;
            }
            if (!showing) MoveTool(0);
        }

        private static float Ease(float start, float end, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        internal static bool Clicked(float before, float after)
        {
            bool Crossed(float mark) => Mathf.FloorToInt((before-mark)/Cycle) != Mathf.FloorToInt((after-mark)/Cycle);
            return Crossed(FirstClick) || Crossed(SecondClick);
        }

        internal Stroke MoveTool(float seconds)
        {
            float t = Mathf.Repeat(seconds, Cycle);
            int pass = Mathf.FloorToInt(seconds / Cycle);
            if (building)
            {
                // Seat the gear, then give it a smaller test turn. Each tooth
                // moves just past its detent before the spring settles.
                float a = t - FirstClick, b = t - SecondClick;
                float Turn(float s) => 1.08f * Ease(-.17f, 0, s) - .08f * Ease(0, .095f, s);
                float Press(float s) => Ease(-.19f, 0, s) - Ease(.025f, .22f, s);
                float Lift(float s) => Ease(-.36f, -.20f, s) - Ease(-.20f, -.025f, s);
                float Follow(float s) => Press(s - .075f) - .58f * Press(s - .16f);
                float angle = (pass % 10) * 108 + 72 * Turn(a) + 36 * Turn(b);
                wheel.localRotation = Quaternion.Euler(0,0,angle);
                return new Stroke {
                    Target = wheel.localPosition + wheel.localRotation * Pin,
                    Press = Press(a) + .74f * Press(b), Lift = Lift(a) + .65f * Lift(b),
                    Follow = Follow(a) + .75f * Follow(b)
                };
            }

            // Write across a printed rule in two short runs. Lift clear of the
            // paper before returning to the next line, even on the wrap to row one.
            int row = pass % 4;
            float ink = Ease(.12f,.25f,t) - Ease(.86f,.98f,t);
            float advance = .45f * Ease(.22f,.49f,t) + .55f * Ease(.52f,.88f,t);
            float sweep = Ease(1.03f,1.36f,t);
            float line = Mathf.Lerp(row, (row+1)%4, sweep);
            float quill = Mathf.Sin(advance * 10 * Mathf.PI) * ink;
            float start = row == 3 ? -.28f : -.34f;
            float end = row == 3 ? -.12f : -.06f;
            float x = Mathf.Lerp(Mathf.Lerp(start, end, advance), row == 2 ? -.28f : -.34f, sweep);
            float y = .088f + .081f * (1-ink) + .038f * Mathf.Sin(sweep*Mathf.PI);
            float z = .086f - .074f * line + .009f * quill;
            pencil.localPosition = Surface + book.localRotation * new Vector3(x,y,z);
            pencil.localRotation = book.localRotation * Quaternion.Euler(-16 + 5*quill,0,28 - 9*advance*(1-sweep) + 9*(1-ink));
            return new Stroke {
                Target = pencil.localPosition, Press = ink * (.84f+.16f*quill),
                Lift = Mathf.Sin(sweep*Mathf.PI), Follow = .28f*(Ease(.22f,.38f,t)-Ease(.9f,1.12f,t))
            };
        }

        internal void Present(float t, Vector3 feet, float height, float lift, Vector3 forward)
        {
            if (t <= 0) return;
            if (!book.gameObject.activeSelf) book.gameObject.SetActive(true);
            var facing = Quaternion.LookRotation(new Vector3(forward.x,0,forward.z));
            book.localPosition = feet+Vector3.up*(lift+height*.32f+.045f*Mathf.Sin(5*t))+
                facing*Vector3.back*Mathf.Max(.47f,height*.42f);
            book.localRotation = facing*Quaternion.Euler(-48+5*Mathf.Sin(4*t),0,3*Mathf.Sin(6*t));
            book.localScale = Vector3.one*Mathf.SmoothStep(0,1,t*3.5f);
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
            foreach (var mesh in meshes) Object.Destroy(mesh);
        }
    }
}
