using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace SeamlessSwitcher
{
    public class HotkeyManager : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, uint uIdSubclass, IntPtr dwRefData);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, uint uIdSubclass);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        private delegate IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, uint uIdSubclass, IntPtr dwRefData);

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const int WM_HOTKEY = 0x0312;

        private IntPtr _hwnd;
        private int _hotkeyId = 1;
        private SubclassProc _subclassProc;

        public event EventHandler HotkeyPressed;

        public HotkeyManager(Window window, AppSettings settings)
        {
            _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            RegisterHotKey(_hwnd, _hotkeyId, settings.HotkeyModifiers, settings.HotkeyKey);
            
            _subclassProc = new SubclassProc(WindowProc);
            SetWindowSubclass(_hwnd, _subclassProc, 1, IntPtr.Zero);
        }

        public void UpdateHotkey(uint modifiers, uint key)
        {
            UnregisterHotKey(_hwnd, _hotkeyId);
            RegisterHotKey(_hwnd, _hotkeyId, modifiers, key);
        }

        private IntPtr WindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, uint uIdSubclass, IntPtr dwRefData)
        {
            if (uMsg == WM_HOTKEY && wParam.ToInt32() == _hotkeyId)
            {
                HotkeyPressed?.Invoke(this, EventArgs.Empty);
            }
            return DefSubclassProc(hWnd, uMsg, wParam, lParam);
        }

        public void Dispose()
        {
            RemoveWindowSubclass(_hwnd, _subclassProc, 1);
            UnregisterHotKey(_hwnd, _hotkeyId);
        }
    }
}
