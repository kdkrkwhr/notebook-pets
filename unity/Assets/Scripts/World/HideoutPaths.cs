using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Authored coordinates are (+X right, +Z toward viewer) in both zones.
    internal sealed class HideoutPaths
    {
        private readonly List<Vector4> furniture = new List<Vector4>();
        private const float Grid = .24f;
        private readonly Vector4 limits;
        private readonly Vector4[] blocks;
        private readonly bool outside;
        public readonly Vector2 Door;
        public readonly Vector2 Spawn;
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1,0), new Vector2Int(0,1), new Vector2Int(-1,0), new Vector2Int(0,-1),
            new Vector2Int(1,1), new Vector2Int(-1,1), new Vector2Int(-1,-1), new Vector2Int(1,-1)
        };
        // Source bank profiles. The bridge is cut out during segment clipping.
        private static readonly Vector3[] Banks = {
            new Vector3(-5,4.46f,6.05f), new Vector3(-3.6f,4.25f,5.85f),
            new Vector3(-2,3.9f,5.6f), new Vector3(-.6f,3.47f,5.12f),
            new Vector3(1.1f,3.48f,5.05f), new Vector3(2.1f,3.68f,5.31f),
            new Vector3(3.4f,4.05f,5.82f), new Vector3(5,4.15f,6f)
        };

        // Use the same bank profile as the route solver. The stream is authored in +Z toward the viewer.
        internal static Vector3 CreekPoint(float z, float across, float height)
        {
            for (int i = 1; i < Banks.Length; i++)
            {
                if (Banks[i].x < z && i < Banks.Length - 1) continue;
                var a = Banks[i-1];
                var b = Banks[i];
                var bank = Vector3.Lerp(a, b, Mathf.InverseLerp(a.x, b.x, z));
                return new Vector3(Mathf.LerpUnclamped(bank.y, bank.z, across), height, -bank.x);
            }
            return Vector3.zero;
        }

        internal HideoutPaths(bool yard)
        {
            outside = yard;
            if (yard)
            {
                limits = new Vector4(-7.05f,30f,-6f,7f);
                Door = new Vector2(-2.53f,1.06f);
                Spawn = new Vector2(-.88f,2.46f);
                var fixedYard = new List<Vector4> {
                    new Vector4(-4.96f,.97f,-3.65f,.74f), new Vector4(-6.51f,-5.65f,-3.45f,-2.25f),
                    new Vector4(-5.26f,-4.35f,-4.4f,-3.47f), new Vector4(1.47f,2.2f,-4.15f,-3.12f),
                    new Vector4(5.60f,6.38f,-2.13f,-1.22f), new Vector4(6.01f,6.73f,-3.85f,-3.07f),
                    new Vector4(-.93f,-.29f,.99f,1.65f), new Vector4(-5.05f,-4.28f,.80f,1.46f),
                    new Vector4(-4.29f,-3.58f,.40f,1.09f), new Vector4(-5.40f,-3.02f,2.04f,3.47f)
                };
                fixedYard.AddRange(VillageLayout.Obstacles());
                blocks = fixedYard.ToArray();
            }
            else
            {
                limits = new Vector4(-4.03f,4.02f,-2.85f,3.02f);
                Door = new Vector2(-.25f,2.81f);
                Spawn = new Vector2(-.25f,2.12f);
                blocks = new[] {
                    new Vector4(-4.03f,-1.64f,-2.85f,.50f), new Vector4(-1.65f,.30f,-2.85f,-2.13f),
                    new Vector4(-1.76f,-1.06f,-2.68f,-1.95f), new Vector4(.52f,3.85f,-2.85f,-1.63f),
                    new Vector4(1.59f,2.76f,-1.95f,-.82f), new Vector4(2.45f,4.02f,.05f,1.45f),
                    new Vector4(3.11f,4.02f,-1.07f,-.1f)
                };
            }
        }

        internal AtelierAudio.Surface FootstepSurface(Vector2 at)
        {
            if (!outside) return AtelierAudio.Surface.Wood;
            return at.x < 8.1f && Height(at) > 0f ? AtelierAudio.Surface.Bridge : AtelierAudio.Surface.Grass;
        }

        public float Height(Vector2 at)
        {
            if (outside && at.x >= 22f) return VillageLayout.Height(at.x);
            if (!outside || at.y < .69f || at.y > 1.85f) return 0;
            if (at.x >= 2.88f && at.x < 3.24f) return .17f * (at.x - 2.88f) / .36f;
            if (at.x >= 3.24f && at.x <= 5.49f) return .17f + .13f * Mathf.Sin(Mathf.PI * (at.x-3.24f) / 2.25f);
            if (at.x > 5.49f && at.x <= 5.87f) return .17f * (5.87f-at.x) / .38f;
            return 0;
        }

        // Clip a segment to a convex obstacle, one inward-facing plane at a
        // time. The test covers thin corners and river bends between grid cells.
        private struct Interval
        {
            public float Begin, End;
            public Vector2 Normal;

            public bool Clip(float start, float delta, Vector2 outward)
            {
                if (Mathf.Abs(delta) < .000001f) return start >= 0;
                float t = -start / delta;
                if (delta < 0) End = Mathf.Min(End, t);
                else if (t >= Begin) { Begin = t; Normal = outward; }
                return Begin <= End;
            }
        }

        private static bool HitsRiver(Vector2 p, Vector2 d, Vector3 a, Vector3 b, float low, float high,
                                      out Interval hit)
        {
            hit = new Interval { End = 1 };
            if (high < low) return false;
            float leftSlope = (b.y - a.y) / (b.x - a.x), rightSlope = (b.z - a.z) / (b.x - a.x);
            float left = a.y + leftSlope * (p.y - a.x) - .17f, right = a.z + rightSlope * (p.y - a.x) + .17f;
            return hit.Clip(p.y-low,d.y,Vector2.down) && hit.Clip(high-p.y,-d.y,Vector2.up) &&
                   hit.Clip(p.x-left,d.x-leftSlope*d.y,new Vector2(-1,leftSlope)) &&
                   hit.Clip(right-p.x,rightSlope*d.y-d.x,new Vector2(1,-rightSlope));
        }

        internal void SetFurniture(IEnumerable<Vector4> footprints)
        {
            furniture.Clear();
            furniture.AddRange(footprints);
        }

        private static bool HitsBox(Vector2 a, Vector2 d, Vector4 box, out Interval hit)
        {
            hit = new Interval { End = 1 };
            return hit.Clip(a.x-box.x,d.x,Vector2.left) && hit.Clip(box.y-a.x,-d.x,Vector2.right) &&
                hit.Clip(a.y-box.z,d.y,Vector2.down) && hit.Clip(box.w-a.y,-d.y,Vector2.up);
        }

        internal bool Visible(Vector2 a, Vector2 b)
        {
            if (!(b.x >= limits.x && b.x <= limits.y && b.y >= limits.z && b.y <= limits.w)) return false;
            Vector2 d = b - a;
            foreach (var box in blocks) if (HitsBox(a,d,box,out _)) return false;
            foreach (var box in furniture) if (HitsBox(a,d,box,out _)) return false;
            if (outside)
                for (int i = 1; i < Banks.Length; i++)
                {
                    var from = Banks[i-1]; var to = Banks[i];
                    if (HitsRiver(a,d,from,to,from.x,Mathf.Min(to.x,.96999f),out _) ||
                        HitsRiver(a,d,from,to,Mathf.Max(from.x,1.57001f),to.x,out _)) return false;
                }
            return true;
        }

        public bool Walkable(Vector2 point) => Visible(point, point);

        // Sweep the same expanded footprints used by click routes. Spend the rest of the
        // frame travelling along the first surface, stopping at a second surface in a corner.
        internal Vector2 Slide(Vector2 start, Vector2 delta)
        {
            var position = start;
            var firstStop = start;
            for (int pass = 0; pass < 2 && delta.sqrMagnitude > 1e-12f; pass++)
            {
                Vector2 target = position + delta;
                float first = float.PositiveInfinity;
                Vector2 normal = Vector2.zero;
                void Contact(float fraction, Vector2 outward)
                {
                    if (fraction < first) { first = fraction; normal = outward; }
                }
                if (target.x < limits.x) Contact((limits.x-position.x)/delta.x,Vector2.right);
                if (target.x > limits.y) Contact((limits.y-position.x)/delta.x,Vector2.left);
                if (target.y < limits.z) Contact((limits.z-position.y)/delta.y,Vector2.up);
                if (target.y > limits.w) Contact((limits.w-position.y)/delta.y,Vector2.down);
                foreach (var box in blocks)
                    if (HitsBox(position,delta,box,out var hit)) Contact(hit.Begin,hit.Normal);
                foreach (var box in furniture)
                    if (HitsBox(position,delta,box,out var hit)) Contact(hit.Begin,hit.Normal);
                if (outside)
                    for (int i = 1; i < Banks.Length; i++)
                    {
                        var from = Banks[i-1]; var to = Banks[i];
                        if (HitsRiver(position,delta,from,to,from.x,Mathf.Min(to.x,.96999f),out var hit))
                            Contact(hit.Begin, hit.Normal);
                        if (HitsRiver(position,delta,from,to,Mathf.Max(from.x,1.57001f),to.x,out hit))
                            Contact(hit.Begin, hit.Normal);
                    }
                if (float.IsPositiveInfinity(first))
                {
                    // The controller receives a single straight displacement. Two legal
                    // segments around closely spaced obstacles can have an obstructed chord.
                    return pass == 0 || Visible(start, target) ? target : firstStop;
                }
                position += delta * Mathf.Max(0, first - .0005f / delta.magnitude);
                if (pass == 0) firstStop = position;
                normal.Normalize();
                delta = (delta - Vector2.Dot(delta, normal) * normal) * (1f-first);
            }
            return Visible(start, position) ? position : firstStop;
        }

        private static Vector2 Point(Vector2Int cell) => new Vector2(cell.x * Grid, cell.y * Grid);

        public List<Vector2> Route(Vector2 start, Vector2 end)
        {
            if (!Walkable(end)) return null;
            if (Visible(start,end)) return new List<Vector2> { end };
            var origin = Vector2Int.RoundToInt(start / Grid);
            var seed = origin;
            if (!Visible(start,Point(seed)))
            {
                bool found = false;
                foreach (var direction in Directions)
                {
                    seed = origin + direction;
                    if (Visible(start,Point(seed))) { found = true; break; }
                }
                if (!found) return null;
            }
            var parents = new Dictionary<Vector2Int,Vector2Int> { [seed] = seed };
            // A* visits the bridge and village approach without flooding the entire enlarged map.
            var costs = new Dictionary<Vector2Int,float> { [seed] = 0 };
            var queue = new SortedSet<(float rank,int serial,Vector2Int cell)>(
                Comparer<(float rank,int serial,Vector2Int cell)>.Create((a,b) =>
                    a.rank == b.rank ? a.serial.CompareTo(b.serial) : a.rank.CompareTo(b.rank)));
            var visited = new HashSet<Vector2Int>();
            int serial = 0;
            queue.Add((0,serial++,seed));
            while (queue.Count > 0)
            {
                var first = queue.Min;
                queue.Remove(first);
                var current = first.cell;
                if (!visited.Add(current)) continue;
                var here = Point(current);
                if ((here-end).sqrMagnitude < Grid*Grid*2.75f && Visible(here,end))
                {
                    var nodes = new List<Vector2> { end };
                    while (current != seed) { nodes.Add(Point(current)); current = parents[current]; }
                    nodes.Add(Point(seed));
                    nodes.Reverse();
                    var path = new List<Vector2>();
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        while (i+1 < nodes.Count && Visible(start,nodes[i+1])) i++;
                        start = nodes[i];
                        path.Add(start);
                    }
                    return path;
                }
                foreach (var direction in Directions)
                {
                    var next = current + direction;
                    float cost = costs[current] + (direction.x != 0 && direction.y != 0 ? 1.41421356f : 1f);
                    if (visited.Contains(next) || costs.TryGetValue(next,out float previous) && previous <= cost ||
                        !Visible(here,Point(next))) continue;
                    parents[next] = current;
                    costs[next] = cost;
                    queue.Add((cost+Vector2.Distance(Point(next),end)/Grid,serial++,next));
                }
            }
            return null;
        }
    }
}
