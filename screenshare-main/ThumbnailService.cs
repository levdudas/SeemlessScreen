using System;
using System.Threading.Tasks;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Microsoft.Graphics.Canvas;
using Windows.Graphics.Imaging;
using WinRT;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

namespace SeamlessSwitcher
{
    public static class ThumbnailService
    {
        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, ref BITMAPINFO lpbi, uint uUsage);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
            public uint[] bmiColors;
        }

        private const uint PW_RENDERFULLCONTENT = 0x00000002;
        private const uint DIB_RGB_COLORS = 0;

        public static async Task<SoftwareBitmap> GetThumbnailAsync(IntPtr hwnd)
        {
            var tcs = new TaskCompletionSource<SoftwareBitmap>();
            GraphicsCaptureSession session = null;
            Direct3D11CaptureFramePool framePool = null;
            CanvasDevice canvasDevice = null;

            try
            {
                var factory = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
                var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
                IntPtr result = factory.CreateForWindow(hwnd, ref iid);
                var captureItem = result != IntPtr.Zero ? MarshalInterface<GraphicsCaptureItem>.FromAbi(result) : null;

                if (captureItem != null)
                {
                    canvasDevice = new CanvasDevice();
                    framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                        canvasDevice,
                        DirectXPixelFormat.B8G8R8A8UIntNormalized,
                        1,
                        captureItem.Size);

                    session = framePool.CreateCaptureSession(captureItem);
                    session.IsCursorCaptureEnabled = false;

                    framePool.FrameArrived += async (s, a) =>
                    {
                        using var frame = s.TryGetNextFrame();
                        if (frame != null)
                        {
                            try
                            {
                                var softwareBitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Premultiplied);
                                tcs.TrySetResult(softwareBitmap);
                            }
                            catch { tcs.TrySetResult(null); }
                        }
                        else
                        {
                            tcs.TrySetResult(null);
                        }
                    };

                    session.StartCapture();
                }
                else
                {
                    tcs.TrySetResult(null);
                }
            }
            catch
            {
                tcs.TrySetResult(null);
            }

            var timeoutTask = Task.Delay(300);
            var completedTask = await Task.WhenAny(tcs.Task, timeoutTask);
            
            SoftwareBitmap resultBitmap = null;
            if (completedTask == tcs.Task)
            {
                resultBitmap = await tcs.Task;
            }

            // Cleanup WGC resources to prevent leaks
            try { session?.Dispose(); } catch { }
            try { framePool?.Dispose(); } catch { }
            try { canvasDevice?.Dispose(); } catch { }

            if (resultBitmap == null)
            {
                resultBitmap = await GetPrintWindowThumbnailAsync(hwnd);
            }

            return resultBitmap;
        }

        private static Task<SoftwareBitmap> GetPrintWindowThumbnailAsync(IntPtr hwnd)
        {
            return Task.Run(() =>
            {
                if (!GetWindowRect(hwnd, out RECT rect)) return null;

                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;

                if (width <= 0 || height <= 0) return null;

                IntPtr hdcWindow = GetWindowDC(hwnd);
                IntPtr hdcMemDC = CreateCompatibleDC(hdcWindow);
                IntPtr hbmScreen = CreateCompatibleBitmap(hdcWindow, width, height);
                IntPtr hbmOld = SelectObject(hdcMemDC, hbmScreen);

                bool success = PrintWindow(hwnd, hdcMemDC, PW_RENDERFULLCONTENT);

                SoftwareBitmap softwareBitmap = null;

                if (success)
                {
                    BITMAPINFO bmi = new BITMAPINFO();
                    bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                    bmi.bmiHeader.biWidth = width;
                    bmi.bmiHeader.biHeight = -height; // top-down
                    bmi.bmiHeader.biPlanes = 1;
                    bmi.bmiHeader.biBitCount = 32;
                    bmi.bmiHeader.biCompression = 0; // BI_RGB

                    byte[] pixels = new byte[width * height * 4];
                    GetDIBits(hdcMemDC, hbmScreen, 0, (uint)height, pixels, ref bmi, DIB_RGB_COLORS);

                    // Force opaque alpha
                    for (int i = 0; i < pixels.Length; i += 4)
                    {
                        pixels[i + 3] = 255; 
                    }

                    softwareBitmap = new SoftwareBitmap(BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
                    softwareBitmap.CopyFromBuffer(pixels.AsBuffer());
                }

                SelectObject(hdcMemDC, hbmOld);
                DeleteObject(hbmScreen);
                DeleteDC(hdcMemDC);
                ReleaseDC(hwnd, hdcWindow);

                return softwareBitmap;
            });
        }
    }
}
