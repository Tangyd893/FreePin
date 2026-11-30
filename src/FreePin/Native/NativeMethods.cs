using System;
using System.Runtime.InteropServices;

namespace FreePin.Native
{
    internal static class NativeMethods
    {
        public const int SmXVirtualScreen = 76;
        public const int SmYVirtualScreen = 77;
        public const int SmCxVirtualScreen = 78;
        public const int SmCyVirtualScreen = 79;

        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModShift = 0x0004;
        public const uint ModWin = 0x0008;
        public const uint ModNoRepeat = 0x4000;

        public const int WmHotkey = 0x0312;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);

        public const uint WdaExcludeFromCapture = 0x00000011;

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT point);

        public const int VkShift = 0x10;
        public const int VkControl = 0x11;
        public const int VkMenu = 0x12;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        /// <summary>
        /// Physical key state. WPF's Keyboard.Modifiers goes stale when a
        /// modifier is released while another window owns focus - exactly what
        /// happens when Ctrl+1 opens the capture overlay - which silently broke
        /// the "no modifier" tool shortcuts (P/M/T) and the Esc exit key.
        /// </summary>
        public static bool IsKeyDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int index);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);

        private const int DwmwaExtendedFrameBounds = 9;
        private const int DwmwaCloaked = 14;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

        public const int GwlExStyle = -20;
        private const long WsExToolWindow = 0x00000080L;
        private const long WsExAppWindow = 0x00040000L;
        public const int GwlStyle = -16;
        public const long WsExTransparent = 0x00000020L;

        public static void MarkToolWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return;
            long style = GetWindowLongPtr(hWnd, GwlExStyle).ToInt64();
            style = (style | WsExToolWindow) & ~WsExAppWindow;
            SetWindowLongPtr(hWnd, GwlExStyle, new IntPtr(style));
        }

        public static void SetClickThrough(IntPtr hWnd, bool enabled)
        {
            if (hWnd == IntPtr.Zero)
                return;
            long style = GetWindowLongPtr(hWnd, GwlExStyle).ToInt64();
            if (enabled)
                style |= WsExTransparent;
            else
                style &= ~WsExTransparent;
            SetWindowLongPtr(hWnd, GwlExStyle, new IntPtr(style));
        }

        /// <summary>
        /// WPF's message-only helper window is 1x1 but still shows up in Alt+Tab on
        /// some systems. Mark tiny top-level windows as tool windows so Windows hides
        /// them from Alt+Tab and Task View.
        /// </summary>
        public static void HideUtilityWindowsFromTaskSwitcher(int processId)
        {
            EnumWindows((hWnd, lParam) =>
            {
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid != (uint)processId)
                    return true;

                RECT rect;
                if (!GetWindowRect(hWnd, out rect))
                    return true;
                if (rect.Right - rect.Left <= 2 && rect.Bottom - rect.Top <= 2)
                    MarkToolWindow(hWnd);
                return true;
            }, IntPtr.Zero);
        }

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        // ---- clipboard (CF_DIB write) ----
        public const uint CfDib = 8;
        public const uint GmemMoveable = 0x0002;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool OpenClipboard(IntPtr hWndNewOwner);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool CloseClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool EmptyClipboard();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetClipboardData(uint format, IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalFree(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        public static void EnableDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
                if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
                    return;
            }
            catch
            {
                // Fall through for older Windows versions.
            }

            try
            {
                SetProcessDPIAware();
            }
            catch
            {
                // ignored
            }
        }

        public static double GetSystemDpiScale()
        {
            try
            {
                uint dpi = GetDpiForSystem();
                if (dpi > 0)
                    return dpi / 96.0;
            }
            catch
            {
                // ignored
            }

            using (var graphics = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
            {
                return graphics.DpiX / 96.0;
            }
        }

        // ---- DPI diagnostics ----
        public static readonly IntPtr DpiAwarenessUnaware = new IntPtr(-1);
        public static readonly IntPtr DpiAwarenessSystem = new IntPtr(-2);
        public static readonly IntPtr DpiAwarenessPerMonitor = new IntPtr(-3);
        public static readonly IntPtr DpiAwarenessPerMonitorV2 = new IntPtr(-4);

        [DllImport("user32.dll")]
        private static extern IntPtr GetThreadDpiAwarenessContext();

        [DllImport("user32.dll")]
        private static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);

        [DllImport("shcore.dll")]
        private static extern int GetProcessDpiAwareness(IntPtr process, out int value);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        /// <summary>
        /// One-line description of the current DPI context, used to diagnose
        /// captures coming out at a virtualised size (e.g. 2048x1152 on a
        /// 2560x1440 @125% screen).
        /// </summary>
        public static string DescribeDpiContext()
        {
            string thread = "unknown";
            try
            {
                IntPtr context = GetThreadDpiAwarenessContext();
                if (AreDpiAwarenessContextsEqual(context, DpiAwarenessPerMonitorV2))
                    thread = "per-monitor-v2";
                else if (AreDpiAwarenessContextsEqual(context, DpiAwarenessPerMonitor))
                    thread = "per-monitor";
                else if (AreDpiAwarenessContextsEqual(context, DpiAwarenessSystem))
                    thread = "system";
                else if (AreDpiAwarenessContextsEqual(context, DpiAwarenessUnaware))
                    thread = "unaware";
            }
            catch
            {
                // ignored
            }

            string process = "unknown";
            try
            {
                int value;
                if (GetProcessDpiAwareness(GetCurrentProcess(), out value) == 0)
                    process = value == 0 ? "unaware" : value == 1 ? "system" : "per-monitor";
            }
            catch
            {
                // ignored
            }

            System.Drawing.Rectangle bounds = GetVirtualScreenBounds();
            return "虚拟屏幕 " + bounds.Width + "×" + bounds.Height +
                   "，系统 DPI " + GetDpiForSystem() + "，线程 " + thread + "，进程 " + process;
        }

        public static System.Drawing.Rectangle GetVirtualScreenBounds()
        {
            return new System.Drawing.Rectangle(
                GetSystemMetrics(SmXVirtualScreen),
                GetSystemMetrics(SmYVirtualScreen),
                GetSystemMetrics(SmCxVirtualScreen),
                GetSystemMetrics(SmCyVirtualScreen));
        }

        public static bool IsWindowCloaked(IntPtr hWnd)
        {
            int cloaked;
            int result;
            try
            {
                result = DwmGetWindowAttribute(hWnd, DwmwaCloaked, out cloaked, sizeof(int));
            }
            catch
            {
                return false;
            }
            return result == 0 && cloaked != 0;
        }

        public static bool TryGetExtendedFrameBounds(IntPtr hWnd, out RECT rect)
        {
            try
            {
                return DwmGetWindowAttribute(hWnd, DwmwaExtendedFrameBounds,
                    out rect, Marshal.SizeOf(typeof(RECT))) == 0;
            }
            catch
            {
                rect = new RECT();
                return false;
            }
        }

        public static string GetWindowTitle(IntPtr hWnd)
        {
            var buffer = new System.Text.StringBuilder(512);
            int length = GetWindowText(hWnd, buffer, buffer.Capacity);
            return length > 0 ? buffer.ToString() : string.Empty;
        }

        public static string GetWindowClassName(IntPtr hWnd)
        {
            var buffer = new System.Text.StringBuilder(256);
            int length = GetClassName(hWnd, buffer, buffer.Capacity);
            return length > 0 ? buffer.ToString() : string.Empty;
        }
    }
}
