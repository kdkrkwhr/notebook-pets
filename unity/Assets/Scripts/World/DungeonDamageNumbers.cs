using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace NoteBuddy.UnityGame
{
    // Damage is copied from the stored turn exactly once at contact. This object
    // never queries or changes game state, and has no clock independent of replay.
    internal sealed class DungeonDamageNumbers : MonoBehaviour
    {
        private sealed class Pop
        {
            internal Text Label;
            internal Vector3 Anchor;
            internal float Age;
            internal bool Incoming;
        }

        private const float Duration = .60f;
        private readonly Pop[] pool = new Pop[4];
        private int cursor;

        private Pop Make()
        {
            var root = new GameObject("Hit value", typeof(RectTransform), typeof(Canvas)) { layer = gameObject.layer };
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 49;
            var child = new GameObject("Damage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                { layer = gameObject.layer };
            child.transform.SetParent(root.transform, false);
            var label = child.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 46;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.rectTransform.sizeDelta = new Vector2(320, 80);
            label.raycastTarget = false;
            label.supportRichText = false;
            var outline = child.AddComponent<Outline>();
            outline.effectColor = new Color(.18f, .07f, .09f, .96f);
            outline.effectDistance = new Vector2(2.4f, -2.4f);
            return new Pop { Label = label };
        }

        internal void Hit(Vector3 position, float amount, bool incoming)
        {
            var pop = pool[cursor] ?? (pool[cursor] = Make());
            cursor = (cursor + 1) % pool.Length;
            pop.Age = 0;
            pop.Anchor = position;
            pop.Incoming = incoming;
            pop.Label.text = "-" + amount.ToString("0.##", CultureInfo.InvariantCulture);
            pop.Label.transform.parent.gameObject.SetActive(true);
        }

        internal void Step(float dt, Camera view)
        {
            foreach (var pop in pool)
            {
                if (pop == null || !pop.Label.gameObject.activeInHierarchy) continue;
                var root = pop.Label.transform.parent;
                pop.Age += dt;
                float t = pop.Age / Duration;
                if (t >= 1f) { root.gameObject.SetActive(false); continue; }
                var point = view.WorldToViewportPoint(pop.Anchor);
                float side = pop.Incoming ? -1 : 1;
                float lift = 1f - (1f - t) * (1f - t);
                float spread = pop.Incoming ? .165f : .205f;
                point.x = Mathf.Clamp(point.x + side * (spread + lift*.042f) / view.aspect, .12f, .88f);
                point.y = Mathf.Clamp(point.y + .025f + lift*.115f, .16f, .78f);
                // Project in front of the arena so neither a large guardian nor its bar hides the value.
                point.z = view.nearClipPlane + .4f;
                root.SetPositionAndRotation(view.ViewportToWorldPoint(point),
                    view.transform.rotation * Quaternion.AngleAxis(side * (1f-lift) * 6f, Vector3.forward));
                float punch = .86f + .36f * Mathf.Exp(-6f*t) * Mathf.Sin(17f*t);
                float span = 2 * point.z * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
                root.localScale = Vector3.one * (punch * span / 800f);
                float alpha = 1f - Mathf.SmoothStep(0, 1, (t-.63f)/.37f);
                pop.Label.color = pop.Incoming ? new Color(1f,.58f,.47f,alpha) : new Color(1f,.91f,.47f,alpha);
            }
        }

        internal void Clear()
        {
            foreach (var pop in pool) if (pop != null) pop.Label.transform.parent.gameObject.SetActive(false);
            cursor = 0;
        }
    }
}
