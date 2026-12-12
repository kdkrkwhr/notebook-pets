using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Resolve once when a conversation starts. Use both sides of the pair and
    // small three-quarter angles, without moving or hiding scenery or characters.
    internal static class VillageFraming
    {
        internal static Vector2 Choose(Vector3 buddy, Vector3 host, float yaw)
        {
            var span = host - buddy;
            float profile = Mathf.Atan2(span.z, span.x) * Mathf.Rad2Deg;
            float best = float.MaxValue;
            var chosen = new Vector2(0, .43f);
            for (int side=0; side<2; side++)
                for (int offset=-5; offset<=5; offset++)
                    for (int tilt=0; tilt<3; tilt++)
                    {
                        float angle = profile + 180f*side + offset * 7.5f;
                        float turn = Mathf.DeltaAngle(yaw*Mathf.Rad2Deg, angle);
                        float elevation = .415f + .086f*tilt;
                        float radians = angle*Mathf.Deg2Rad;
                        var back = new Vector3(Mathf.Sin(radians), 0, -Mathf.Cos(radians));
                        var right = new Vector3(-back.z, 0, back.x);
                        float pitch = Mathf.Tan(elevation);
                        float score = Mathf.Abs(turn)*.004f + offset*offset*.068f + tilt*.36f;
                        if (back.z > .1f) score += .85f;
                        if (score >= best) continue;
                        foreach (var p in VillageLayout.Lamps) Test(p,.23f,2.28f);
                        foreach (var p in VillageLayout.Trees) Test(p,1.16f,3.65f);
                        foreach (var p in VillageLayout.Stalls) Test(p,1.72f,2.95f);
                        foreach (var p in VillageLayout.Benches) Test(p,1f,1f);
                        Test(VillageLayout.Fountain,1.03f,1.56f);
                        Test(VillageLayout.Sites[(int)VillageRole.Board],.86f,1.9f);
                        Test(VillageLayout.Sites[(int)VillageRole.Portal],1.12f,2.55f);
                        if (score >= best) continue;
                        best = score;
                        chosen = new Vector2(turn,elevation);

                        void Test(Vector2 at, float radius, float height)
                        {
                            var ground = VillageLayout.Ground(at);
                            score += Occlusion(ground - buddy, radius, height, back, right, pitch);
                            score += Occlusion(ground - host, radius, height, back, right, pitch);
                        }
                    }
            return chosen;
        }

        private static float Occlusion(Vector3 delta, float radius, float height,
            Vector3 back, Vector3 right, float pitch)
        {
            float depth = Vector3.Dot(delta, back);
            if (depth <= 0f) return 0f;
            float gap = Mathf.Abs(Vector3.Dot(delta, right)) - radius;
            if (gap >= .86f) return 0f;
            // Project the nearest edge of the obstacle onto the plane of each
            // speaker. Hands and feet matter, but the eyes have higher priority.
            float cover = delta.y + height - Mathf.Max(0,depth-radius)*pitch;
            return Mathf.Clamp01((.86f-gap)/.45f) * Mathf.Clamp01((cover+.08f)/.86f) * 12f;
        }
    }
}
