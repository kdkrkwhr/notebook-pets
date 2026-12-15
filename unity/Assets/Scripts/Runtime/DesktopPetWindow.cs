using System;
using UnityEngine;
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
using System.Runtime.InteropServices;
using System.Text;
#endif

namespace NoteBuddy.UnityGame
{
    public sealed class DesktopPetWindow : IDisposable
    {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
        private const int Style = -16, ExStyle = -20;
        private const int Popup = unchecked((int)0x80000000), Frame = 0x00CF0000;
        private const int Maximized = 0x01000000, Minimized = 0x20000000;
        private const int Layered = 0x80000, Transparent = 0x20, Topmost = 0x8;
        private const int ExtendedFrame = 0x20301; // Static edge, client edge, window edge and dialog frame.
        private const uint NoSize = 0x1, NoMove = 0x2, NoActivate = 0x10, FrameChanged = 0x20;
        private static readonly IntPtr HwndTopmost = new IntPtr(-1), HwndNotTopmost = new IntPtr(-2);
        private IntPtr window;
        private OfficeDrop drop;
        private int originalStyle, originalExStyle;
        private NativeRect originalRect;
        private Placement placement;
        private bool passThrough;
        private float nextRefresh;

        [StructLayout(LayoutKind.Sequential)]
        private struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
            public bool Matches(NativeRect other) =>
                Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Placement
        {
            public uint Length, Flags, Show;
            public Point Min, Max;
            public NativeRect Normal;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Margins { public int Left, Right, Top, Bottom; }
        private delegate bool EnumCallback(IntPtr hwnd, IntPtr data);

        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();
        [DllImport("user32")] private static extern bool EnumWindows(EnumCallback callback, IntPtr data);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
        [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32")] private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32")] private static extern int GetWindowLongW(IntPtr hwnd, int index);
        [DllImport("user32")] private static extern int SetWindowLongW(IntPtr hwnd, int index, int value);
        [DllImport("user32")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
        [DllImport("user32")] private static extern bool GetClientRect(IntPtr hwnd, out NativeRect rect);
        [DllImport("user32")] private static extern bool GetCursorPos(out Point point);
        [DllImport("user32")] private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
        [DllImport("user32")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref Placement info);
        [DllImport("user32")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref Placement info);
        [DllImport("user32")] private static extern bool ShowWindow(IntPtr hwnd, int mode);
        [DllImport("user32")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr order, int x, int y, int width, int height, uint flags);
        [DllImport("dwmapi")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);

        internal static IntPtr FindPlayerWindow()
        {
            uint ownProcess = GetCurrentProcessId();
            IntPtr found = IntPtr.Zero;
            var name = new StringBuilder(128);
            EnumWindows((hwnd, data) => {
                GetWindowThreadProcessId(hwnd, out uint process);
                if (process != ownProcess || !IsWindowVisible(hwnd)) return true;
                if (GetClassName(hwnd, name, name.Capacity) == 0 || name.ToString() != "UnityWndClass") return true;
                found = hwnd;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        private static NativeRect WorkArea(IntPtr hwnd)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref info) || info.Work.Width <= 0 || info.Work.Height <= 0)
                throw new InvalidOperationException(GameLanguage.Text("모니터의 작업 영역을 읽을 수 없어요.", "Could not read the monitor work area."));
            return info.Work;
        }

        private bool WriteStyle(int index, int value)
        {
            // A previous style of zero is valid. Read back the 32-bit style to verify the change.
            SetWindowLongW(window, index, value);
            return GetWindowLongW(window, index) == value;
        }

        private bool Position(IntPtr order, NativeRect r, uint flags) =>
            SetWindowPos(window, order, r.Left, r.Top, r.Width, r.Height, flags);
#endif

        public void Enter()
        {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
            if (window != IntPtr.Zero) return;
            IntPtr hwnd = FindPlayerWindow();
            if (hwnd == IntPtr.Zero) throw new InvalidOperationException(GameLanguage.Text("버디의 게임 창을 찾을 수 없어요.", "Could not find the game window."));
            placement = new Placement { Length = (uint)Marshal.SizeOf<Placement>() };
            if (!GetWindowPlacement(hwnd, ref placement) || !GetWindowRect(hwnd, out originalRect))
                throw new InvalidOperationException(GameLanguage.Text("게임 창의 원래 위치를 읽을 수 없어요.", "Could not read the original window position."));
            originalStyle = GetWindowLongW(hwnd, Style);
            originalExStyle = GetWindowLongW(hwnd, ExStyle);
            NativeRect area = WorkArea(hwnd);
            window = hwnd;
            try
            {
                if ((originalStyle & (Maximized | Minimized)) != 0) ShowWindow(hwnd, 9); // SW_RESTORE
                int borderless = (originalStyle & ~(Frame | Maximized | Minimized)) | Popup;
                int overlayStyle = (originalExStyle & ~ExtendedFrame) | Layered | Transparent;
                if (!WriteStyle(Style, borderless) || !WriteStyle(ExStyle, overlayStyle))
                    throw new InvalidOperationException(GameLanguage.Text("게임 창을 바탕화면 모드로 전환할 수 없어요.", "Could not switch the game window to desktop mode."));
                var glass = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                if (DwmExtendFrameIntoClientArea(hwnd, ref glass) < 0)
                    throw new InvalidOperationException(GameLanguage.Text("Windows에서 투명한 바탕화면 창을 만들 수 없어요.", "Windows could not create a transparent desktop window."));
                if (!Position(HwndTopmost, area, FrameChanged | NoActivate))
                    throw new InvalidOperationException(GameLanguage.Text("바탕화면에 버디 창을 놓을 수 없어요.", "Could not place your buddy on the desktop."));
                drop = new OfficeDrop(hwnd);
                passThrough = true;
                nextRefresh = 0;
            }
            catch
            {
                Dispose();
                throw;
            }
#endif
        }

        public void Refresh()
        {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
            if (window == IntPtr.Zero || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .4f;
            if (IsIconic(window)) return;
            NativeRect area = WorkArea(window);
            if (GetWindowRect(window, out var current) && current.Matches(area)) return;
            if (!Position(HwndTopmost, area, NoActivate))
                throw new InvalidOperationException(GameLanguage.Text("변경된 모니터 작업 영역에 버디 창을 맞출 수 없어요.", "Could not fit the buddy window to the new monitor work area."));
#endif
        }

        public Vector2 CursorPixel
        {
            get
            {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
                if (window != IntPtr.Zero)
                {
                    if (GetCursorPos(out var point) && ScreenToClient(window, ref point) &&
                        GetClientRect(window, out var client) && client.Width > 0 && client.Height > 0)
                        return new Vector2(point.X * (float)Screen.width / client.Width,
                            (client.Height - 1 - point.Y) * (float)Screen.height / client.Height);
                    return new Vector2(-1, -1);
                }
#endif
                return Input.mousePosition;
            }
        }

        public void SetPassThrough(bool enabled)
        {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
            if (window == IntPtr.Zero || enabled == passThrough) return;
            int current = GetWindowLongW(window, ExStyle);
            if (!WriteStyle(ExStyle, enabled ? current | Transparent : current & ~Transparent))
                throw new InvalidOperationException(GameLanguage.Text("버디 창의 마우스 입력 상태를 변경할 수 없어요.", "Could not update mouse input for the buddy window."));
            passThrough = enabled;
#endif
        }

        public bool TryReceive(out string[] path, out Vector2 position)
        {
            path = null;
            position = Vector2.zero;
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
            if (drop != null && drop.Take(out var file) && GetClientRect(window, out var r) && r.Width > 0 && r.Height > 0)
            {
                path = file.Paths;
                position = new Vector2(file.Position.x * Screen.width / r.Width,
                    (r.Height - 1 - file.Position.y) * Screen.height / r.Height);
                return true;
            }
#endif
            return false;
        }

        public void Dispose()
        {
#if !UNITY_EDITOR && UNITY_STANDALONE_WIN
            if (window == IntPtr.Zero) return;
            if (IsWindow(window))
            {
                drop?.Dispose();
                drop = null;
                var zero = new Margins();
                bool restored = DwmExtendFrameIntoClientArea(window, ref zero) >= 0;
                restored &= WriteStyle(Style, originalStyle & ~(Maximized | Minimized));
                // Windows manages WS_EX_TOPMOST through SetWindowPos, independently of the other bits.
                int top = GetWindowLongW(window, ExStyle) & Topmost;
                restored &= WriteStyle(ExStyle, (originalExStyle & ~Topmost) | top);
                IntPtr order = (originalExStyle & Topmost) != 0 ? HwndTopmost : HwndNotTopmost;
                restored &= Position(order, originalRect, FrameChanged | NoActivate | NoSize | NoMove);
                restored &= SetWindowPlacement(window, ref placement);
                if ((originalStyle & (Maximized | Minimized)) == 0)
                    restored &= Position(order, originalRect, NoActivate);
                if (!restored) Debug.LogWarning(GameLanguage.Text("Windows에서 버디 창의 원래 상태를 모두 복원하지 못했어요.", "Windows could not fully restore the original game window."));
            }
            window = IntPtr.Zero;
#endif
        }
    }
}
