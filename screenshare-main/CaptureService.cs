using System;
using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Composition;
using Windows.UI.Composition;
using System.Threading;
using WinRT;

namespace SeamlessSwitcher
{
    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [ComVisible(true)]
    interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(
            [In] IntPtr window,
            [In] ref Guid iid);

        IntPtr CreateForMonitor(
            [In] IntPtr monitor,
            [In] ref Guid iid);
    }

    public class CaptureService : IDisposable
    {
        private GraphicsCaptureItem _captureItem;
        private Direct3D11CaptureFramePool _framePool;
        private GraphicsCaptureSession _session;
        private CanvasDevice _canvasDevice;
        private CanvasSwapChain _swapChain;
        private IntPtr _targetHwnd;
        private bool _isPaused;
        private volatile bool _captureItemClosed;
        private Timer _watchdogTimer;
        private readonly object _captureLock = new object();
        private Microsoft.UI.Dispatching.DispatcherQueue _dispatcherQueue;

        public IntPtr CurrentTargetHwnd => _targetHwnd;

        public event EventHandler<CanvasSwapChain> SwapChainCreated;
        public event EventHandler<Windows.Foundation.Size> FrameSizeChanged;
        public event EventHandler WindowClosed;

        public CaptureService()
        {
            _canvasDevice = new CanvasDevice();
        }

        public void StartCapture(IntPtr hwnd)
        {
            StopCapture();
            _targetHwnd = hwnd;
            _dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            StartCaptureInternal();

            _watchdogTimer = new Timer(WatchdogTick, null, 0, 500);
        }

        private void WatchdogTick(object state)
        {
            try
            {
                lock (_captureLock)
                {
                    if (_targetHwnd == IntPtr.Zero) return;

                    if (!WindowManager.IsWindow(_targetHwnd))
                    {
                        StopCapture();
                        WindowClosed?.Invoke(this, EventArgs.Empty);
                        return;
                    }

                    // If WGC closed the capture item (e.g. on minimize), clean up immediately
                    if (_captureItemClosed && _session != null)
                    {
                        StopCaptureInternal();
                        _isPaused = true;
                        _captureItemClosed = false;
                        DrawPlaceholder("Paused / Minimized");
                        return;
                    }

                    bool isIconic = WindowManager.IsIconic(_targetHwnd);
                    if (isIconic && _session != null)
                    {
                        StopCaptureInternal();
                        _isPaused = true;
                        DrawPlaceholder("Paused / Minimized");
                    }
                    else if (!isIconic && _session == null && _targetHwnd != IntPtr.Zero)
                    {
                        _isPaused = false;
                        _captureItemClosed = false;
                        // Must restart on the UI thread so FrameArrived events
                        // are dispatched on a thread with a message loop.
                        _dispatcherQueue?.TryEnqueue(() =>
                        {
                            lock (_captureLock)
                            {
                                if (_session == null && _targetHwnd != IntPtr.Zero)
                                {
                                    StartCaptureInternal();
                                }
                            }
                        });
                    }
                }
            }
            catch (Exception)
            {
                // Keep the watchdog alive even if an error occurs
            }
        }

        private void StartCaptureInternal()
        {
            if (_targetHwnd == IntPtr.Zero) return;

            _captureItemClosed = false;
            _captureItem = CreateItemForWindow(_targetHwnd);
            if (_captureItem == null) return;

            _captureItem.Closed += OnCaptureItemClosed;

            if (_canvasDevice == null || _canvasDevice.IsDeviceLost())
            {
                _canvasDevice?.Dispose();
                _canvasDevice = new CanvasDevice();
            }

            if (_swapChain != null)
            {
                _swapChain.Dispose();
            }

            _swapChain = new CanvasSwapChain(_canvasDevice, Math.Max(1, _captureItem.Size.Width), Math.Max(1, _captureItem.Size.Height), 96, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, CanvasAlphaMode.Premultiplied);
            SwapChainCreated?.Invoke(this, _swapChain);

            _framePool = Direct3D11CaptureFramePool.Create(
                _canvasDevice,
                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                2,
                _captureItem.Size);

            _framePool.FrameArrived += OnFrameArrived;

            _session = _framePool.CreateCaptureSession(_captureItem);
            _session.IsCursorCaptureEnabled = true;
            _session.StartCapture();
        }

        private void StopCaptureInternal()
        {
            _session?.Dispose();
            _framePool?.Dispose();
            _captureItem = null;
            _session = null;
            _framePool = null;
        }

        private void OnCaptureItemClosed(GraphicsCaptureItem sender, object args)
        {
            // WGC fires this when the window is minimized or closed.
            // Flag it so the watchdog knows to clean up and can restart on restore.
            _captureItemClosed = true;
        }

        private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
        {
            try
            {
                if (_captureItemClosed || _swapChain == null) return;

                using var frame = sender.TryGetNextFrame();
                if (frame == null) return;

                if (WindowManager.IsIconic(_targetHwnd))
                {
                    if (!_isPaused)
                    {
                        _isPaused = true;
                        DrawPlaceholder("Paused / Minimized");
                    }
                    return;
                }

                _isPaused = false;

                if (frame.ContentSize.Width != _swapChain.Size.Width || frame.ContentSize.Height != _swapChain.Size.Height)
                {
                    if (frame.ContentSize.Width > 0 && frame.ContentSize.Height > 0)
                    {
                        _swapChain.ResizeBuffers((float)frame.ContentSize.Width, (float)frame.ContentSize.Height);
                        FrameSizeChanged?.Invoke(this, new Windows.Foundation.Size(frame.ContentSize.Width, frame.ContentSize.Height));
                    }
                }

                using (var session = _swapChain.CreateDrawingSession(Microsoft.UI.Colors.Transparent))
                {
                    using var bitmap = CanvasBitmap.CreateFromDirect3D11Surface(_canvasDevice, frame.Surface);
                    session.DrawImage(bitmap);
                }

                _swapChain.Present();
            }
            catch (Exception)
            {
                // Session may have been invalidated by WGC (e.g. window minimized).
                // The watchdog will handle cleanup and restart.
            }
        }

        private void DrawPlaceholder(string text)
        {
            if (_swapChain == null) return;

            using (var session = _swapChain.CreateDrawingSession(Microsoft.UI.Colors.Black))
            {
                session.Clear(Microsoft.UI.Colors.Black);
                var format = new Microsoft.Graphics.Canvas.Text.CanvasTextFormat
                {
                    FontSize = 48,
                    HorizontalAlignment = Microsoft.Graphics.Canvas.Text.CanvasHorizontalAlignment.Center,
                    VerticalAlignment = Microsoft.Graphics.Canvas.Text.CanvasVerticalAlignment.Center
                };
                session.DrawText(text, new System.Numerics.Vector2((float)_swapChain.Size.Width / 2, (float)_swapChain.Size.Height / 2), Microsoft.UI.Colors.White, format);
            }
            _swapChain.Present();
        }

        private void DrawBlackFrame()
        {
            if (_swapChain == null) return;

            using (var session = _swapChain.CreateDrawingSession(Microsoft.UI.Colors.Black))
            {
                session.Clear(Microsoft.UI.Colors.Black);
            }
            _swapChain.Present();
        }

        public void StopCaptureAndShowBlack()
        {
            lock (_captureLock)
            {
                _watchdogTimer?.Dispose();
                _watchdogTimer = null;
                StopCaptureInternal();
                _targetHwnd = IntPtr.Zero;

                if (_canvasDevice == null || _canvasDevice.IsDeviceLost())
                {
                    _canvasDevice?.Dispose();
                    _canvasDevice = new CanvasDevice();
                }

                if (_swapChain == null)
                {
                    _swapChain = new CanvasSwapChain(
                        _canvasDevice,
                        1280,
                        720,
                        96,
                        DirectXPixelFormat.B8G8R8A8UIntNormalized,
                        2,
                        CanvasAlphaMode.Premultiplied);
                    SwapChainCreated?.Invoke(this, _swapChain);
                }

                DrawBlackFrame();
            }
        }

        public void StopCapture()
        {
            lock (_captureLock)
            {
                _watchdogTimer?.Dispose();
                _watchdogTimer = null;
                StopCaptureInternal();
                _swapChain?.Dispose();
                _swapChain = null;
                _targetHwnd = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            StopCapture();
            _canvasDevice?.Dispose();
        }

        private static GraphicsCaptureItem CreateItemForWindow(IntPtr hwnd)
        {
            var factory = Windows.Graphics.Capture.GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
            var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            IntPtr result = factory.CreateForWindow(hwnd, ref iid);
            return result != IntPtr.Zero ? WinRT.MarshalInterface<GraphicsCaptureItem>.FromAbi(result) : null;
        }
    }
}
