using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Accept files only on our own desktop overlay. The native callback copies
    // one name; the Unity thread checks the hit area and handles the document.
    internal sealed class OfficeDrop : IDisposable
    {
        internal struct Drop { internal string[] Paths; internal Vector2 Position; }
        private Drop? pending;

        internal bool Take(out Drop drop)
        {
            drop = pending.GetValueOrDefault();
            if (!pending.HasValue) return false;
            pending = null;
            return true;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private IntPtr window;
        private readonly WindowProc proc;
        private delegate IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, UIntPtr id, UIntPtr data);
        [StructLayout(LayoutKind.Sequential)] private struct Point { internal int X, Y; }
        [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr hwnd, WindowProc fn, UIntPtr id, UIntPtr data);
        [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr hwnd, WindowProc fn, UIntPtr id);
        [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
        [DllImport("shell32.dll")] private static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll")] private static extern void DragFinish(IntPtr drop);
        [DllImport("shell32.dll")] private static extern bool DragQueryPoint(IntPtr drop, out Point point);
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)] private static extern uint DragQueryFileW(IntPtr drop, uint index, StringBuilder path, uint capacity);

        internal OfficeDrop(IntPtr hwnd)
        {
            proc = Receive;
            if (!SetWindowSubclass(hwnd, proc, UIntPtr.Zero, UIntPtr.Zero))
            {
                Debug.LogWarning("Office drop unavailable. Use the document picker.");
                return;
            }
            window = hwnd;
            DragAcceptFiles(hwnd, true);
        }

        private IntPtr Receive(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, UIntPtr id, UIntPtr data)
        {
            const uint DropFiles = 0x0233;
            if (msg != DropFiles) return DefSubclassProc(hwnd, msg, w, l);
            try
            {
                if (DragQueryPoint(w, out var p))
                {
                    uint count = DragQueryFileW(w, uint.MaxValue, null, 0);
                    var paths = new string[count <= 5 ? count : 0];
                    for (uint index = 0; index < paths.Length; index++)
                    {
                        uint length = DragQueryFileW(w, index, null, 0);
                        if (length == 0 || length >= 32768) { paths=Array.Empty<string>(); break; }
                        var name = new StringBuilder((int)length+1);
                        if (DragQueryFileW(w,index,name,length+1) != length) { paths=Array.Empty<string>(); break; }
                        paths[index] = name.ToString();
                    }
                    pending = new Drop { Paths = paths, Position = new Vector2(p.X, p.Y) };
                }
            }
            finally { DragFinish(w); }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (window == IntPtr.Zero) return;
            DragAcceptFiles(window, false);
            RemoveWindowSubclass(window,proc,UIntPtr.Zero);
            window = IntPtr.Zero;
        }
#else
        public void Dispose() {}
#endif
    }
}
