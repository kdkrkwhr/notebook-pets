using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // All animation uses unscaled time. Only repaint is transformed; pointer,
    // keyboard, IME and automated focus targets keep their original rectangles.
    internal sealed class AtelierMotion
    {
        internal readonly struct Scope : IDisposable
        {
            private readonly Matrix4x4 previous;
            private readonly bool changed;

            internal Scope(Vector2 center, float scale)
            {
                changed = Event.current.type == EventType.Repaint && Mathf.Abs(scale - 1f) > .0001f;
                previous = default;
                if (!changed) return;
                previous = GUI.matrix;
                GUIUtility.ScaleAroundPivot(Vector2.one * scale, center);
            }

            public void Dispose()
            {
                if (changed) GUI.matrix = previous;
            }
        }

        private struct State
        {
            internal int Frame;
            internal float Start, Hover;
        }

        private readonly Dictionary<string, State> states = new Dictionary<string, State>(128);
        private const int Capacity = 512;
        internal int Count => states.Count;
        internal void Clear() => states.Clear();

        private State Read(string id, float start)
        {
            if (states.TryGetValue(id, out var state) && Time.frameCount <= state.Frame + 2) return state;
            if (states.Count >= Capacity) states.Clear();
            return new State { Start = start, Frame = -1 };
        }

        internal static float Bounce(float elapsed, float strength, bool snapScale = false)
        {
            if (elapsed < 0 || elapsed >= .4f) return 1f;
            float scale = 1f - strength * Mathf.Exp(-11f*elapsed) * Mathf.Cos(23f*elapsed);
            // The text-heavy spread would otherwise draw at new scales on every open.
            // Limit its scale error to 1/2048 while keeping the original easing and duration.
            return snapScale ? Mathf.Round(scale * 1024f) / 1024f : scale;
        }

        internal Scope Panel(string id, Rect bounds, float strength = .068f, bool snapScale = false)
        {
            if (Event.current.type != EventType.Repaint) return default;
            var state = Read(id, Time.unscaledTime);
            state.Frame = Time.frameCount;
            states[id] = state;
            return new Scope(bounds.center, Bounce(Time.unscaledTime - state.Start, strength, snapScale));
        }

        internal Scope Button(string id, Rect bounds, bool enabled)
        {
            Event e = Event.current;
            if (e.type != EventType.Repaint && e.type != EventType.MouseDown && e.type != EventType.MouseUp)
                return default;
            var state = Read(id, -1f);
            bool hover = enabled && GUI.enabled && bounds.Contains(e.mousePosition);
            if (hover && e.button == 0 && (e.type == EventType.MouseDown || e.type == EventType.MouseUp))
                state.Start = Time.unscaledTime;
            if (state.Frame != Time.frameCount && e.type == EventType.Repaint)
            {
                float blend = 1f - Mathf.Exp(-22f * Mathf.Min(.1f, Time.unscaledDeltaTime));
                state.Hover = Mathf.Lerp(state.Hover, hover ? 1f : 0f, blend);
            }
            state.Frame = Time.frameCount;
            states[id] = state;
            float maxGrowth = Mathf.Min(.044f, 4f / Mathf.Max(1, bounds.width));
            float push = Bounce(Time.unscaledTime - state.Start, Mathf.Min(.078f, maxGrowth * 2f));
            return new Scope(bounds.center, (1 + state.Hover * maxGrowth) * push);
        }

        internal sealed class Counter
        {
            private bool initialized;
            private int target;
            private float start, time = -1f;
            internal float Value { get; private set; }
            internal float Age => Time.unscaledTime - time;
            internal bool Gained => initialized && target > start && Age < .68f;

            internal void Sync(int value)
            {
                if (!initialized)
                {
                    initialized = true;
                    Value = start = target = value;
                }
                if (target != value)
                {
                    start = Value;
                    target = value;
                    time = Time.unscaledTime;
                }
                Value = Mathf.SmoothStep(start, target, Age / .48f);
            }

            internal void Reset() => initialized = false;
        }
    }
}
