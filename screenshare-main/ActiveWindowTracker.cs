using System;
using System.Threading;

namespace SeamlessSwitcher
{
    public class ActiveWindowTracker : IDisposable
    {
        private Timer _timer;
        private IntPtr _lastHwnd = IntPtr.Zero;
        private uint _currentProcessId;

        public event EventHandler<IntPtr> ActiveWindowChanged;

        public ActiveWindowTracker()
        {
            _currentProcessId = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        }

        public void Start()
        {
            IntPtr foregroundHwnd = WindowManager.GetForegroundWindow();
            _lastHwnd = WindowManager.IsRealWindow(foregroundHwnd) ? foregroundHwnd : IntPtr.Zero;
            _timer = new Timer(CheckActiveWindow, null, 0, 250);
        }

        public void Stop()
        {
            _timer?.Dispose();
            _timer = null;
        }

        private void CheckActiveWindow(object state)
        {
            IntPtr hwnd = WindowManager.GetForegroundWindow();
            if (hwnd != _lastHwnd && hwnd != IntPtr.Zero)
            {
                // Check if it's our own app
                WindowManager.GetWindowThreadProcessId(hwnd, out uint processId);
                if (processId == _currentProcessId) return;

                // Check if it's desktop/shell
                if (hwnd == WindowManager.GetShellWindow()) return;

                // Check if it's a valid capturable window
                if (!WindowManager.IsWindowVisible(hwnd)) return;
                if (!WindowManager.IsRealWindow(hwnd)) return;

                _lastHwnd = hwnd;
                ActiveWindowChanged?.Invoke(this, hwnd);
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
