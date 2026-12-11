using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    internal sealed class PetFeedingInteraction : MonoBehaviour
    {
        private static readonly float[] ServingDistances = { 1.05f, .56f, 1.65f, 2.35f };
        private static readonly int[] ServingAngles = { 0, 30, -30, 60, -60, 90, -90, 120, -120, 150, -150, 180 };
        private Transform portions;
        private Mesh bowl, oval;
        private Material paint;
        private MaterialPropertyBlock tint;

        // Food and pet stop at separate points. The complete dish must fit the
        // authored floor, and the pet must have a clear final reach to its meal.
        internal static bool TryPlan(HideoutPaths paths, Vector2 origin, float yaw, float reach,
                                     out Vector2 meal, out List<Vector2> approachRoute)
        {
            foreach (float distance in ServingDistances)
            foreach (float angle in ServingAngles)
            {
                float radians = (yaw + angle) * Mathf.Deg2Rad;
                Vector2 forward = new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));
                var approach = origin + forward * distance;
                meal = approach + forward * reach;
                if (!paths.Walkable(approach) || !paths.Visible(approach, meal) || !DishFits(paths, meal)) continue;
                approachRoute = paths.Route(origin, approach);
                if (approachRoute != null && approachRoute.Count > 0) return true;
            }
            approachRoute = null;
            meal = default;
            return false;
        }

        private static bool DishFits(HideoutPaths paths, Vector2 center)
        {
            const float radius = .43f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f;
                if (!paths.Visible(center, center + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a)))) return false;
            }
            return true;
        }

        public static PetFeedingInteraction Serve(Transform parent, Vector3 ground, Vector3 normal, bool snack)
        {
            var dish = new GameObject(snack ? "구운 뼈다귀 과자" : "도자기 밥그릇").AddComponent<PetFeedingInteraction>();
            dish.transform.SetParent(parent, false);
            dish.transform.localPosition = ground + normal * .012f;
            dish.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal);
            dish.paint = Scenery.Paint();
            dish.tint = new MaterialPropertyBlock();
            dish.oval = BuddyGeometry.Solid("oval");
            dish.portions = new GameObject("먹이").transform;
            dish.portions.SetParent(dish.transform, false);
            if (snack) dish.MakeBiscuit();
            else dish.MakeMeal();
            return dish;
        }

        private int bites;
        public bool TakeBites(float progress)
        {
            int next=InteractionJuiceController.BiteStage(progress);
            if(next<=bites) return false;
            bites=next;
            portions.localScale=Vector3.one*(next==3?0:next==2?.48f:.76f);
            return true;
        }

        private void Part(Transform parent, string label, Mesh mesh, Vector3 pos, Vector3 scale, Color color)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = scale;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            tint.SetColor("_Tint", color);
            renderer.SetPropertyBlock(tint);
        }

        private void MakeMeal()
        {
            // Cross section goes up the outer wall, over the lip and down the
            // inner wall. It remains a hollow glazed bowl from every camera angle.
            Vector2[] profile = {
                new Vector2(0,0), new Vector2(.25f,0), new Vector2(.28f,.025f), new Vector2(.38f,.13f),
                new Vector2(.405f,.215f), new Vector2(.395f,.25f), new Vector2(.35f,.25f),
                new Vector2(.325f,.18f), new Vector2(.25f,.095f), new Vector2(0,.075f)
            };
            const int sides = 32;
            var vertices = new Vector3[profile.Length * sides];
            var colors = new Color[vertices.Length];
            var faces = new List<int>();
            for (int i = 0; i < profile.Length; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides;
                float angle = j * Mathf.PI * 2 / sides;
                vertices[a] = new Vector3(profile[i].x * Mathf.Cos(angle), profile[i].y, profile[i].x * Mathf.Sin(angle));
                colors[a] = i <= 3 ? new Color(.27f,.66f,.66f) : new Color(1f,.90f,.68f);
                if (i + 1 < profile.Length) faces.AddRange(new[]{ a, a+sides, b, b, a+sides, b+sides });
            }
            bowl = new Mesh { name = "유약을 바른 그릇", vertices = vertices, colors = colors };
            bowl.SetTriangles(faces, 0);
            bowl.RecalculateNormals();
            Part(transform, "그릇", bowl, Vector3.zero, Vector3.one, Color.white);
            portions.localPosition = Vector3.up * .14f;
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 2.4f, radius = .22f * Mathf.Sqrt(i / 9f);
                Vector3 center = new Vector3(radius * Mathf.Cos(angle), .15f - radius * .37f, radius * Mathf.Sin(angle));
                Part(portions, "사료", oval, center, new Vector3(.16f,.13f,.16f),
                    i % 3 == 0 ? new Color(.95f,.58f,.22f) : new Color(.62f,.31f,.15f));
            }
        }

        private void MakeBiscuit()
        {
            portions.localRotation = Quaternion.Euler(0, -23, 0);
            Color baked = new Color(.98f,.68f,.33f);
            Part(portions, "비스킷", oval, Vector3.up*.105f, new Vector3(.59f,.20f,.20f), baked);
            foreach (int end in new[]{ -1, 1 })
            foreach (int side in new[]{ -1, 1 })
                Part(portions, "둥근 가장자리", oval, new Vector3(end*.24f,.11f,side*.085f),
                    new Vector3(.22f,.22f,.22f), baked);
            for (int i = -1; i < 2; i++)
                Part(portions, "깨", oval, new Vector3(i*.095f,.197f,.012f), new Vector3(.042f,.016f,.046f),
                    new Color(.43f,.24f,.12f));
        }

        private void OnDestroy()
        {
            if (bowl) Destroy(bowl);
            if (oval) Destroy(oval);
            if (paint) Destroy(paint);
        }
    }
}
