using System;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // The baked shell is 8.94 x 6.64. Keep the entry edge, rug, housing grid and all saved coordinates fixed.
    // Mesh and light offsets are in Unity space. Navigation uses the opposite Z direction.
    internal static class AtelierRoom
    {
        private const float Side = .44f, Back = .52f;
        private const float WidthScale = 1f + Side / 4.47f, DepthScale = 1f + Back / 6.64f;
        private static readonly Vector3 Wall = Vector3.forward*((3.219f+3.32f)*(DepthScale-1f));
        private static readonly Vector3 Window = new Vector3(-4.369f*(WidthScale-1f),0,Back*.5f);
        internal static readonly Vector3 Bedside = new Vector3(-.36f,0,.50f);
        internal static readonly Vector3 Desk = new Vector3(0,0,.50f);
        internal static readonly Vector3 Chest = new Vector3(.415f,0,0);
        internal static readonly Vector3 Shelf = Wall + Vector3.right*.18f;
        // Lower rims of the existing shades in room.bytes, including the furniture offsets.
        internal static readonly Vector3 ReadingLamp = Bedside + new Vector3(-1.40f, 1.68f, 2.32f);
        internal static readonly Vector3 WritingLamp = Desk + new Vector3(1.49f, 1.71f, 2.41f);

        // As with the grass blades, untextured geometry can use UV0 for paint data.
        // Tag only the fixture meshes. The bookcase sits inside the linen shade's radius.
        internal static void MarkLamps(string path, Vector3[] points, Vector2[] uv)
        {
            bool linen = path.StartsWith("room/독서등/", StringComparison.Ordinal);
            bool enamel = path.StartsWith("room/그림 그리는 책상/", StringComparison.Ordinal);
            for (int i = 0; i < uv.Length; i++)
            {
                uv[i] = Vector2.zero;
                if (linen && points[i].y >= ReadingLamp.y - .01f)
                    uv[i].x = 1f - Mathf.Clamp01((points[i].y - ReadingLamp.y) / .54f) * .74f;
                if (enamel && (points[i] - WritingLamp).sqrMagnitude < .08f)
                    uv[i].y = 1f;
            }
        }

        internal static void Arrange(string path, Vector3[] points, Vector3[] normals)
        {
            if (path == "room" || path.StartsWith("room/나무 마루와 벽/",StringComparison.Ordinal))
            {
                for (int i=0; i<points.Length; i++)
                {
                    points[i].x *= WidthScale;
                    points[i].z = (points[i].z+3.32f)*DepthScale-3.32f;
                    var n = normals[i];
                    normals[i] = new Vector3(n.x/WidthScale,n.y,n.z/DepthScale).normalized;
                }
                return;
            }

            // Translate a whole authored group, including its painted planes, before computing
            // mesh bounds. Frame picking and portrait letterboxing use those same bounds.
            Vector3 offset;
            var parts = path.Split('/');
            if (parts.Length < 2) return;
            switch (parts[1])
            {
                case "둥근 풍경창": offset = Window; break;
                case "버디의 침대":
                case "작은 서가":
                case "독서등": offset = Bedside; break;
                case "압화 표본 액자": offset = Wall + Vector3.right*Bedside.x; break;
                case "나의 첫 그림": offset = Wall; break;
                case "그림 그리는 책상": offset = Desk; break;
                case "화분":
                case "여행 상자": offset = Chest; break;
                default: return;
            }
            for (int i=0; i<points.Length; i++) points[i] += offset;
        }

        internal static Vector2 OnFloor(Vector2 point,Vector3 offset) =>
            point + new Vector2(offset.x,-offset.z);

        internal static Vector4[] Obstacles()
        {
            static Vector4 Shift(Vector3 by,float left,float right,float back,float front) =>
                new Vector4(left+by.x,right+by.x,back-by.z,front-by.z);

            return new[] {
                Shift(Bedside,-4.03f,-1.64f,-2.85f,.50f), Shift(Bedside,-1.65f,.30f,-2.85f,-2.13f),
                Shift(Bedside,-1.76f,-1.06f,-2.68f,-1.95f), Shift(Desk,.52f,3.85f,-2.85f,-1.63f),
                Shift(Desk,1.59f,2.76f,-1.95f,-.82f), Shift(Chest,2.45f,4.02f,.05f,1.45f),
                Shift(Chest,3.11f,4.02f,-1.07f,-.1f)
            };
        }
    }
}
