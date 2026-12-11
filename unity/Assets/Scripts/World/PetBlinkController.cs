using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    [DisallowMultipleComponent]
    public sealed class PetBlinkController : MonoBehaviour
    {
        [Tooltip("Optional eye transforms inside the visual. Empty uses eye, pupil and 눈 part names.")]
        [SerializeField] private Transform[] eyeOverrides = Array.Empty<Transform>();
        [SerializeField] private Vector2 blinkInterval = new Vector2(2.5f, 5f);
        [SerializeField, Min(.02f)] private float blinkDuration = .12f;
        [SerializeField, Range(0f, 1f)] private float closedScale = .10f;

        private struct Eye
        {
            public Transform Part;
            public Vector3 OpenScale, OpenPosition, CenterOffset;
        }

        private readonly List<Eye> eyes = new List<Eye>();
        private float elapsed, nextBlink;

        public void Bind(Transform visual)
        {
            ApplyOpening(1f);
            eyes.Clear();
            if (!visual) return;

            var candidates = new HashSet<Transform>();
            foreach (var part in eyeOverrides)
                if (part && part != visual && part.IsChildOf(visual)) candidates.Add(part);
            if (candidates.Count == 0)
                foreach (var part in visual.GetComponentsInChildren<Transform>(true))
                    if (part != visual && IsEyeName(part.name)) candidates.Add(part);

            foreach (var part in candidates)
            {
                var parent = part.parent;
                while (parent != visual && !candidates.Contains(parent)) parent = parent.parent;
                if (parent != visual) continue;

                // Stroke vertices carry their recipe coordinates, so their mesh origin
                // can be far from the eye. Preserve its center as its height changes.
                var meshFilter = part.GetComponent<MeshFilter>();
                float centerY = meshFilter && meshFilter.sharedMesh ? meshFilter.sharedMesh.bounds.center.y : 0f;
                eyes.Add(new Eye {
                    Part = part, OpenScale = part.localScale, OpenPosition = part.localPosition,
                    CenterOffset = part.localRotation * Vector3.up * (centerY * part.localScale.y)
                });
            }
            ScheduleBlink();
        }

        internal static bool IsEyeName(string partName)
        {
            if (partName.IndexOf("brow", StringComparison.OrdinalIgnoreCase) >= 0 || partName.Contains("눈썹"))
                return false;
            return partName.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   partName.IndexOf("pupil", StringComparison.OrdinalIgnoreCase) >= 0 || partName.Contains("눈");
        }

        private void ScheduleBlink()
        {
            float minimum = Mathf.Max(.02f, blinkInterval.x);
            nextBlink = UnityEngine.Random.Range(minimum, Mathf.Max(minimum, blinkInterval.y));
            elapsed = 0f;
        }

        private void Update()
        {
            if (eyes.Count == 0) return;
            elapsed += Time.deltaTime;
            if (elapsed < nextBlink) return;
            float phase = (elapsed - nextBlink) / Mathf.Max(.02f, blinkDuration);
            if (phase >= 1f)
            {
                ApplyOpening(1f);
                ScheduleBlink();
                return;
            }
            // Brief full closure between a quick downstroke and a slower release.
            float opening = phase < .42f
                ? Mathf.SmoothStep(1f, closedScale, phase / .42f)
                : Mathf.SmoothStep(closedScale, 1f, (phase - .58f) / .42f);
            ApplyOpening(opening);
        }

        private void ApplyOpening(float opening)
        {
            foreach (var eye in eyes)
            {
                if (!eye.Part) continue;
                var scale = eye.OpenScale;
                scale.y *= opening;
                eye.Part.localScale = scale;
                eye.Part.localPosition = eye.OpenPosition + eye.CenterOffset * (1f - opening);
            }
        }

        private void OnDisable()
        {
            ApplyOpening(1f);
            if (eyes.Count > 0) ScheduleBlink();
        }
    }
}
