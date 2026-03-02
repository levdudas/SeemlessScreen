using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace SeamlessSwitcher
{
    public static class TaskbarIconHelper
    {
        private static readonly string TrayIconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "TrayIcon.ico");
        private static readonly string TrayIconActivePath = Path.Combine(AppContext.BaseDirectory, "Assets", "TrayIconActive.ico");

        private const int WM_SETICON = 0x0080;
        private const int ICON_BIG = 1;
        private const int ICON_SMALL = 0;
        private const uint IMAGE_ICON = 1;
        private const uint LR_LOADFROMFILE = 0x00000010;
        private const uint LR_DEFAULTSIZE = 0x00000040;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static void Apply(Window window)
        {
            SetMode(window, false);
        }

        public static void SetMode(Window window, bool isActiveWindowMode)
        {
            string iconPath = isActiveWindowMode && File.Exists(TrayIconActivePath)
                ? TrayIconActivePath
                : TrayIconPath;

            if (!File.Exists(iconPath))
            {
                return;
            }

            IntPtr hWnd = WinRT.Interop.WindowNative.GetWindowHandle(window);

            // Use AppWindow.SetIcon for the window icon
            Microsoft.UI.WindowId wndId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            AppWindow.GetFromWindowId(wndId).SetIcon(iconPath);

            // Also use WM_SETICON for reliable taskbar icon updates
            IntPtr hIconBig = LoadImage(IntPtr.Zero, iconPath, IMAGE_ICON, 32, 32, LR_LOADFROMFILE);
            IntPtr hIconSmall = LoadImage(IntPtr.Zero, iconPath, IMAGE_ICON, 16, 16, LR_LOADFROMFILE);

            if (hIconBig != IntPtr.Zero)
            {
                SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_BIG, hIconBig);
            }
            if (hIconSmall != IntPtr.Zero)
            {
                SendMessage(hWnd, WM_SETICON, (IntPtr)ICON_SMALL, hIconSmall);
            }
        }
    }
}
