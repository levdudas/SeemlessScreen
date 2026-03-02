using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using System;
using System.Linq;
using System.Collections.Generic;
using Windows.System;

namespace SeamlessSwitcher
{
    public sealed partial class FloatingControlWindow : Window
    {
        public event EventHandler<IntPtr> WindowSelected;
        private Dictionary<IntPtr, IntPtr> _activeThumbnails = new Dictionary<IntPtr, IntPtr>();
        private Dictionary<IntPtr, Border> _thumbToBorder = new Dictionary<IntPtr, Border>();
        private Dictionary<IntPtr, Border> _hwndToBorder = new Dictionary<IntPtr, Border>();
        private Dictionary<IntPtr, Border> _hwndToHighlight = new Dictionary<IntPtr, Border>();
        private Dictionary<IntPtr, Border> _hwndToSharingBadge = new Dictionary<IntPtr, Border>();
        private ScrollViewer _scrollViewer;
        private IntPtr _currentSharedHwnd;
        public bool IsVisibleOnScreen { get; private set; }
        public DateTimeOffset LastHiddenTime { get; private set; }
        private bool _isDraggingWindow;
        private POINT _dragStartCursorPosition;
        private Windows.Graphics.PointInt32 _dragStartWindowPosition;
        private UIElement? _dragSourceElement;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        public FloatingControlWindow()
        {
            this.InitializeComponent();
            TaskbarIconHelper.Apply(this);

            WindowList.Loaded += WindowList_Loaded;

            var appWindow = GetAppWindowForCurrentWindow();
            var presenter = Microsoft.UI.Windowing.OverlappedPresenter.Create();
            presenter.SetBorderAndTitleBar(false, false);
            appWindow.SetPresenter(presenter);

            // Center the window
            var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(appWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
            int width = 900;
            int height = 660;
            int x = (displayArea.WorkArea.Width - width) / 2;
            int y = (displayArea.WorkArea.Height - height) / 2;
            appWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, width, height));

            // Exclude from capture
            IntPtr hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WindowManager.SetWindowDisplayAffinity(hWnd, WindowManager.WDA_EXCLUDEFROMCAPTURE);

            RefreshWindows();
        }

        private AppWindow GetAppWindowForCurrentWindow()
        {
            IntPtr hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            Microsoft.UI.WindowId wndId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            return AppWindow.GetFromWindowId(wndId);
        }

        private void WindowList_Loaded(object sender, RoutedEventArgs e)
        {
            _scrollViewer = FindVisualChild<ScrollViewer>(WindowList);
            if (_scrollViewer != null)
            {
                _scrollViewer.ViewChanged += ScrollViewer_ViewChanged;
            }
        }

        private void ScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            UpdateAllThumbnailPositions();
        }

        private void UpdateAllThumbnailPositions()
        {
            foreach (var kvp in _thumbToBorder)
            {
                UpdateThumbnailPosition(kvp.Key, kvp.Value);
            }
        }

        public void SetCurrentSharedHwnd(IntPtr hwnd)
        {
            _currentSharedHwnd = hwnd;
            UpdateSharedHighlight();
            UpdateStatusText();
        }

        private static Microsoft.UI.Xaml.Media.SolidColorBrush GetAccentBrush()
        {
            var color = (Windows.UI.Color)Application.Current.Resources["SystemAccentColor"];
            return new Microsoft.UI.Xaml.Media.SolidColorBrush(color);
        }

        private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush TransparentBrush =
            new(Windows.UI.Color.FromArgb(0, 0, 0, 0));

        private void UpdateSharedHighlight()
        {
            var accentBrush = GetAccentBrush();
            foreach (var kvp in _hwndToHighlight)
            {
                bool isSharing = kvp.Key == _currentSharedHwnd;
                kvp.Value.BorderBrush = isSharing ? accentBrush : TransparentBrush;
                if (_hwndToSharingBadge.TryGetValue(kvp.Key, out var badge))
                    badge.Visibility = isSharing ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void UpdateStatusText()
        {
            if (_currentSharedHwnd == IntPtr.Zero)
            {
                StatusTextBlock.Text = "Not sharing";
                return;
            }
            var title = WindowManager.GetWindowTitle(_currentSharedHwnd);
            StatusTextBlock.Text = string.IsNullOrEmpty(title) ? "Sharing" : $"Sharing: {title}";
        }

        public void RefreshWindows()
        {
            ClearThumbnails();
            var windows = WindowManager.GetCapturableWindows()
                .OrderByDescending(w => w.WindowArea)
                .ThenBy(w => w.Title)
                .ToList();
            WindowList.ItemsSource = windows;

            if (Application.Current is App app)
            {
                ActiveWindowModeButton.IsChecked = app.IsActiveWindowModeEnabled;
                ActiveWindowModeButton.Content = app.IsActiveWindowModeEnabled
                    ? "✓ Active Window Mode"
                    : "Active Window Mode";
            }

            UpdateStatusText();
            // Load icons asynchronously
            foreach (var window in windows)
            {
                _ = LoadWindowAssetsAsync(window);
            }
        }

        private void ClearThumbnails()
        {
            foreach (var thumb in _activeThumbnails.Values)
            {
                DwmThumbnailManager.DwmUnregisterThumbnail(thumb);
            }
            _activeThumbnails.Clear();
            _thumbToBorder.Clear();
            _hwndToBorder.Clear();
            _hwndToHighlight.Clear();
            _hwndToSharingBadge.Clear();
        }

        private async System.Threading.Tasks.Task LoadWindowAssetsAsync(WindowInfo window)
        {
            // Load Process Name
            await System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    var process = System.Diagnostics.Process.GetProcessById((int)window.ProcessId);
                    var name = process.ProcessName;
                    DispatcherQueue.TryEnqueue(() => window.ProcessName = name);
                }
                catch { }
            });

            // Load Icon
            var iconSource = await IconHelper.GetIconAsync(window.Hwnd);
            if (iconSource != null)
            {
                DispatcherQueue.TryEnqueue(() => window.Icon = iconSource);
            }
        }

        public void Hide()
        {
            EndWindowDrag();
            ClearThumbnails();
            var appWindow = GetAppWindowForCurrentWindow();
            appWindow.Hide();
            IsVisibleOnScreen = false;
            LastHiddenTime = DateTimeOffset.UtcNow;
        }

        public void ShowSwitcher(bool refreshWindows)
        {
            if (refreshWindows)
            {
                RefreshWindows();
            }

            var appWindow = GetAppWindowForCurrentWindow();
            appWindow.Show();
            Activate();

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WindowManager.SetForegroundWindow(hwnd);
            IsVisibleOnScreen = true;
        }

        public void SetActiveWindowModeState(bool isActiveWindowModeEnabled)
        {
            ActiveWindowModeButton.IsChecked = isActiveWindowModeEnabled;
            ActiveWindowModeButton.Content = isActiveWindowModeEnabled
                ? "✓ Active Window Mode"
                : "Active Window Mode";
        }

        private void WindowList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is WindowInfo selected)
            {
                WindowSelected?.Invoke(this, selected.Hwnd);
            }
        }

        private void WindowList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var windowInfo = args.Item as WindowInfo;
            if (windowInfo == null) return;

            if (args.InRecycleQueue)
            {
                if (_activeThumbnails.TryGetValue(windowInfo.Hwnd, out IntPtr thumbHandle))
                {
                    DwmThumbnailManager.DwmUnregisterThumbnail(thumbHandle);
                    _activeThumbnails.Remove(windowInfo.Hwnd);
                    _thumbToBorder.Remove(thumbHandle);
                    _hwndToBorder.Remove(windowInfo.Hwnd);
                    _hwndToHighlight.Remove(windowInfo.Hwnd);
                    _hwndToSharingBadge.Remove(windowInfo.Hwnd);
                }
                return;
            }

            var container = args.ItemContainer as GridViewItem;
            if (container == null) return;

            var placeholder = FindVisualChild<Border>(container, "ThumbnailPlaceholder");
            var highlightBorder = FindVisualChild<Border>(container, "HighlightBorder");
            var sharingBadge = FindVisualChild<Border>(container, "SharingBadge");
            if (placeholder != null)
            {
                RegisterDwmThumbnail(windowInfo.Hwnd, placeholder, highlightBorder, sharingBadge);
            }
            else
            {
                container.Loaded += (s, e) =>
                {
                    var b = FindVisualChild<Border>(container, "ThumbnailPlaceholder");
                    var hb = FindVisualChild<Border>(container, "HighlightBorder");
                    var sb2 = FindVisualChild<Border>(container, "SharingBadge");
                    if (b != null)
                        RegisterDwmThumbnail(windowInfo.Hwnd, b, hb, sb2);
                };
            }
        }

        private void RegisterDwmThumbnail(IntPtr sourceHwnd, Border placeholder, Border highlightBorder, Border sharingBadge)
        {
            if (_activeThumbnails.ContainsKey(sourceHwnd)) return;

            IntPtr targetHwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

            if (DwmThumbnailManager.DwmRegisterThumbnail(targetHwnd, sourceHwnd, out IntPtr thumbHandle) == 0)
            {
                _activeThumbnails[sourceHwnd] = thumbHandle;
                _thumbToBorder[thumbHandle] = placeholder;
                _hwndToBorder[sourceHwnd] = placeholder;
                if (highlightBorder != null) _hwndToHighlight[sourceHwnd] = highlightBorder;
                if (sharingBadge != null) _hwndToSharingBadge[sourceHwnd] = sharingBadge;

                bool isSharing = sourceHwnd == _currentSharedHwnd;
                if (highlightBorder != null)
                    highlightBorder.BorderBrush = isSharing ? GetAccentBrush() : TransparentBrush;
                if (sharingBadge != null)
                    sharingBadge.Visibility = isSharing ? Visibility.Visible : Visibility.Collapsed;

                placeholder.SizeChanged += (s, e) => UpdateThumbnailPosition(thumbHandle, placeholder);
                UpdateThumbnailPosition(thumbHandle, placeholder);
            }
        }

        private void UpdateThumbnailPosition(IntPtr thumbHandle, Border placeholder)
        {
            if (placeholder.ActualWidth == 0 || placeholder.ActualHeight == 0) return;

            var transform = placeholder.TransformToVisual(null);
            var point = transform.TransformPoint(new Windows.Foundation.Point(0, 0));
            double scale = placeholder.XamlRoot.RasterizationScale;

            int left = (int)(point.X * scale);
            int top = (int)(point.Y * scale);
            int right = (int)((point.X + placeholder.ActualWidth) * scale);
            int bottom = (int)((point.Y + placeholder.ActualHeight) * scale);

            bool isVisible = true;
            if (_scrollViewer != null)
            {
                var svTransform = _scrollViewer.TransformToVisual(null);
                var svPoint = svTransform.TransformPoint(new Windows.Foundation.Point(0, 0));
                int svTop = (int)(svPoint.Y * scale);
                int svBottom = (int)((svPoint.Y + _scrollViewer.ActualHeight) * scale);

                if (bottom <= svTop || top >= svBottom)
                {
                    isVisible = false;
                }
                else
                {
                    // Clip the thumbnail to the scroll viewer bounds
                    if (top < svTop) top = svTop;
                    if (bottom > svBottom) bottom = svBottom;
                }
            }

            var props = new DwmThumbnailManager.DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = DwmThumbnailManager.DWM_TNP_VISIBLE | DwmThumbnailManager.DWM_TNP_RECTDESTINATION | DwmThumbnailManager.DWM_TNP_OPACITY,
                fVisible = isVisible,
                opacity = 255,
                rcDestination = new DwmThumbnailManager.RECT(left, top, right, bottom)
            };

            DwmThumbnailManager.DwmUpdateThumbnailProperties(thumbHandle, ref props);
        }

        private T FindVisualChild<T>(DependencyObject parent, string name = null) where T : FrameworkElement
        {
            for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T element && (name == null || element.Name == name))
                {
                    return element;
                }
                var result = FindVisualChild<T>(child, name);
                if (result != null) return result;
            }
            return null;
        }

        private void TitleBar_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var properties = e.GetCurrentPoint(null).Properties;
            if (!properties.IsLeftButtonPressed ||
                sender is not UIElement dragElement ||
                !CanStartWindowDrag(e))
            {
                return;
            }

            EndWindowDrag();

            var appWindow = GetAppWindowForCurrentWindow();
            _dragStartWindowPosition = appWindow.Position;
            if (!GetCursorPos(out _dragStartCursorPosition))
            {
                return;
            }

            _dragSourceElement = dragElement;
            _isDraggingWindow = true;

            dragElement.CapturePointer(e.Pointer);
            e.Handled = true;
        }

        private void TitleBar_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_isDraggingWindow) return;

            var point = e.GetCurrentPoint(null);
            if (!point.Properties.IsLeftButtonPressed)
            {
                EndWindowDrag();
                e.Handled = true;
                return;
            }

            if (!GetCursorPos(out var cursorPosition))
            {
                return;
            }

            int deltaX = cursorPosition.X - _dragStartCursorPosition.X;
            int deltaY = cursorPosition.Y - _dragStartCursorPosition.Y;

            var appWindow = GetAppWindowForCurrentWindow();
            appWindow.Move(new Windows.Graphics.PointInt32(
                _dragStartWindowPosition.X + deltaX,
                _dragStartWindowPosition.Y + deltaY));

            e.Handled = true;
        }

        private void TitleBar_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_isDraggingWindow) return;

            EndWindowDrag();
            e.Handled = true;
        }

        private void TitleBar_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            if (!_isDraggingWindow) return;
            EndWindowDrag();
        }

        private void TitleBar_PointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (!_isDraggingWindow) return;
            EndWindowDrag();
        }

        private void EndWindowDrag()
        {
            _isDraggingWindow = false;
            _dragSourceElement?.ReleasePointerCaptures();
            _dragSourceElement = null;
        }

        private bool CanStartWindowDrag(PointerRoutedEventArgs e)
        {
            if (e.OriginalSource is not DependencyObject source)
            {
                return false;
            }

            // Keep thumbnail selection and button interactions clickable.
            if (FindAncestor<GridViewItem>(source) != null ||
                FindAncestor<ButtonBase>(source) != null ||
                FindAncestor<ScrollBar>(source) != null)
            {
                return false;
            }

            return true;
        }

        private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
        {
            while (element != null)
            {
                if (element is T match)
                {
                    return match;
                }

                element = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element);
            }

            return null;
        }

        private void ActiveWindowModeButton_Click(object sender, RoutedEventArgs e)
        {
            if (Application.Current is App app)
            {
                ActiveWindowModeButton.IsChecked = true;
                app.SetActiveWindowMode(true);
                Hide();
            }
        }

        private void StopSharingButton_Click(object sender, RoutedEventArgs e)
        {
            if (Application.Current is App app)
            {
                app.StopSharing();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private void Grid_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                Hide();
            }
        }
    }
}
