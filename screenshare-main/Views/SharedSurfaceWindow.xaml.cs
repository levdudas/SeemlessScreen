using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;

namespace SeamlessSwitcher
{
    public sealed partial class SharedSurfaceWindow : Window
    {
        private CaptureService _captureService;
        private bool _initialActivation = true;

        public SharedSurfaceWindow()
        {
            this.InitializeComponent();
            TaskbarIconHelper.Apply(this);

            // Make it borderless
            var appWindow = GetAppWindowForCurrentWindow();
            var presenter = Microsoft.UI.Windowing.OverlappedPresenter.Create();
            presenter.SetBorderAndTitleBar(false, false);
            appWindow.SetPresenter(presenter);

            // Move completely off-screen
            appWindow.MoveAndResize(new Windows.Graphics.RectInt32(-32000, -32000, 400, 300));

            _captureService = new CaptureService();
            _captureService.SwapChainCreated += OnSwapChainCreated;
            _captureService.FrameSizeChanged += OnFrameSizeChanged;

            this.Activated += SharedSurfaceWindow_Activated;
        }

        private void SharedSurfaceWindow_Activated(object sender, WindowActivatedEventArgs args)
        {
            if (_initialActivation)
            {
                _initialActivation = false;
                return;
            }

            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                if (Application.Current is App app)
                {
                    DispatcherQueue.TryEnqueue(() => app.ShowSwitcherFromTaskbar());
                }
            }
        }

        private void OnFrameSizeChanged(object sender, Windows.Foundation.Size size)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                CapturePanel.Width = size.Width;
                CapturePanel.Height = size.Height;

                var appWindow = GetAppWindowForCurrentWindow();
                appWindow.MoveAndResize(new Windows.Graphics.RectInt32(-32000, -32000, (int)size.Width, (int)size.Height));
            });
        }

        private AppWindow GetAppWindowForCurrentWindow()
        {
            IntPtr hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            Microsoft.UI.WindowId wndId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            return AppWindow.GetFromWindowId(wndId);
        }

        private void OnSwapChainCreated(object sender, Microsoft.Graphics.Canvas.CanvasSwapChain swapChain)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                CapturePanel.SwapChain = swapChain;
                CapturePanel.Width = swapChain.Size.Width;
                CapturePanel.Height = swapChain.Size.Height;

                var appWindow = GetAppWindowForCurrentWindow();
                appWindow.MoveAndResize(new Windows.Graphics.RectInt32(-32000, -32000, (int)swapChain.Size.Width, (int)swapChain.Size.Height));
            });
        }

        public IntPtr CurrentSharedHwnd => _captureService.CurrentTargetHwnd;

        public void SwitchToWindow(IntPtr hwnd)
        {
            _captureService.StartCapture(hwnd);
        }

        public void StopSharing()
        {
            _captureService.StopCaptureAndShowBlack();
        }

        private void Window_Closed(object sender, WindowEventArgs args)
        {
            _captureService?.Dispose();
        }
    }
}
