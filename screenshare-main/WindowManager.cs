using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Xaml.Media.Imaging;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SeamlessSwitcher
{
    public class WindowInfo : INotifyPropertyChanged
    {
        public IntPtr Hwnd { get; set; }
        public string Title { get; set; } = string.Empty;
        public uint ProcessId { get; set; }
        public bool IsMinimized { get; set; }
        public bool IsRealWindow { get; set; }
        public int WindowArea { get; set; }

        private string _processName = string.Empty;
        public string ProcessName
        {
            get => _processName;
            set { _processName = value; OnPropertyChanged(); }
        }

        private SoftwareBitmapSource _thumbnail;
        public SoftwareBitmapSource Thumbnail
        {
            get => _thumbnail;
            set { _thumbnail = value; OnPropertyChanged(); }
        }

        private SoftwareBitmapSource _icon;
        public SoftwareBitmapSource Icon
        {
            get => _icon;
            set { _icon = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public static class WindowManager
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, int lParam);
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_NOACTIVATE = 0x08000000L;
        private const uint GW_OWNER = 4;
        private const uint GA_ROOTOWNER = 3;
        private const int DWMWA_CLOAKED = 14;
        private const int MinimumRealWindowWidth = 220;
        private const int MinimumRealWindowHeight = 140;
        private static readonly HashSet<string> NonRealWindowClasses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd",
            "TrayNotifyWnd",
            "NotifyIconOverflowWindow",
            "Progman",
            "WorkerW",
            "Xaml_WindowedPopupClass",
            "Windows.UI.Core.CoreWindow"
        };

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc enumFunc, int lParam);

        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);
        public static string GetWindowTitle(IntPtr hWnd)
        {
            int length = GetWindowTextLength(hWnd);
            if (length == 0) return string.Empty;
            var sb = new StringBuilder(length + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern uint SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        public const uint WDA_NONE = 0x00000000;
        public const uint WDA_MONITOR = 0x00000001;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public int ptMinPositionX;
            public int ptMinPositionY;
            public int ptMaxPositionX;
            public int ptMaxPositionY;
            public RECT rcNormalPosition;
        }

        private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
        {
            return IntPtr.Size == 8
                ? GetWindowLongPtr64(hWnd, nIndex)
                : new IntPtr(GetWindowLong32(hWnd, nIndex));
        }

        public static List<WindowInfo> GetCapturableWindows()
        {
            var windows = new List<WindowInfo>();
            var shellWindow = GetShellWindow();
            uint currentProcessId = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

            EnumWindows(delegate (IntPtr hWnd, int lParam)
            {
                if (hWnd == shellWindow) return true;
                if (!IsWindowVisible(hWnd)) return true;

                int length = GetWindowTextLength(hWnd);
                if (length == 0) return true;

                StringBuilder builder = new StringBuilder(length + 1);
                GetWindowText(hWnd, builder, builder.Capacity);
                string title = builder.ToString();

                // Filter out some basic system windows
                if (title == "Program Manager" || title == "Settings") return true;

                GetWindowThreadProcessId(hWnd, out uint processId);
                
                if (processId == currentProcessId) return true;

                try
                {
                    var proc = System.Diagnostics.Process.GetProcessById((int)processId);
                    if (string.Equals(proc.ProcessName, "TextInputHost", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch { }

                bool isMinimized = IsIconic(hWnd);
                windows.Add(new WindowInfo
                {
                    Hwnd = hWnd,
                    Title = title,
                    ProcessId = processId,
                    IsMinimized = isMinimized,
                    IsRealWindow = IsRealWindow(hWnd),
                    WindowArea = GetWindowAreaForSorting(hWnd, isMinimized)
                });

                return true;
            }, 0);

            return windows;
        }

        public static bool IsRealWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindowVisible(hWnd))
            {
                return false;
            }

            if (IsWindowCloaked(hWnd))
            {
                return false;
            }

            if (HasUnsupportedWindowStyle(hWnd))
            {
                return false;
            }

            if (IsOwnedPopupWindow(hWnd))
            {
                return false;
            }

            if (IsLikelyShellOrPopupWindow(hWnd))
            {
                return false;
            }

            if (!IsIconic(hWnd) && !IsLargeEnoughForRealWindow(hWnd))
            {
                return false;
            }

            return true;
        }

        private static bool IsWindowCloaked(IntPtr hWnd)
        {
            if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, Marshal.SizeOf<int>()) != 0)
            {
                return false;
            }

            return cloaked != 0;
        }

        private static bool HasUnsupportedWindowStyle(IntPtr hWnd)
        {
            long exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
            return (exStyle & WS_EX_TOOLWINDOW) != 0 || (exStyle & WS_EX_NOACTIVATE) != 0;
        }

        private static bool IsOwnedPopupWindow(IntPtr hWnd)
        {
            IntPtr owner = GetWindow(hWnd, GW_OWNER);
            if (owner == IntPtr.Zero)
            {
                return false;
            }

            return GetAncestor(hWnd, GA_ROOTOWNER) != hWnd;
        }

        private static bool IsLikelyShellOrPopupWindow(IntPtr hWnd)
        {
            string className = GetWindowClassName(hWnd);
            if (string.IsNullOrWhiteSpace(className))
            {
                return false;
            }

            if (NonRealWindowClasses.Contains(className))
            {
                return true;
            }

            return className.Contains("Tray", StringComparison.OrdinalIgnoreCase) ||
                   className.Contains("NotifyIcon", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLargeEnoughForRealWindow(IntPtr hWnd)
        {
            if (!GetWindowRect(hWnd, out RECT rect))
            {
                return false;
            }

            int width = Math.Abs(rect.Right - rect.Left);
            int height = Math.Abs(rect.Bottom - rect.Top);
            return width >= MinimumRealWindowWidth && height >= MinimumRealWindowHeight;
        }


        private static int GetWindowAreaForSorting(IntPtr hWnd, bool isMinimized)
        {
            if (isMinimized)
            {
                var placement = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
                if (GetWindowPlacement(hWnd, ref placement))
                {
                    int width = Math.Abs(placement.rcNormalPosition.Right - placement.rcNormalPosition.Left);
                    int height = Math.Abs(placement.rcNormalPosition.Bottom - placement.rcNormalPosition.Top);
                    return width * height;
                }
                return 0;
            }

            if (GetWindowRect(hWnd, out RECT rect))
            {
                int width = Math.Abs(rect.Right - rect.Left);
                int height = Math.Abs(rect.Bottom - rect.Top);
                return width * height;
            }

            return 0;
        }

        private static string GetWindowClassName(IntPtr hWnd)
        {
            StringBuilder classNameBuilder = new StringBuilder(256);
            int classLength = GetClassName(hWnd, classNameBuilder, classNameBuilder.Capacity);
            return classLength > 0 ? classNameBuilder.ToString() : string.Empty;
        }
    }
}
