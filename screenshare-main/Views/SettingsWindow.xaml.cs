using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using System;

namespace SeamlessSwitcher
{
    public sealed partial class SettingsWindow : Window
    {
        private bool _isRecording = false;
        private AppSettings _settings;
        private HotkeyManager _hotkeyManager;

        public SettingsWindow(HotkeyManager hotkeyManager)
        {
            this.InitializeComponent();
            TaskbarIconHelper.Apply(this);
            _hotkeyManager = hotkeyManager;
            _settings = SettingsManager.Load();
            UpdateShortcutText();

            var appWindow = GetAppWindowForCurrentWindow();
            appWindow.Resize(new Windows.Graphics.SizeInt32(400, 250));
            
            this.Content.KeyDown += Content_KeyDown;
        }

        private Microsoft.UI.Windowing.AppWindow GetAppWindowForCurrentWindow()
        {
            IntPtr hWnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            Microsoft.UI.WindowId wndId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            return Microsoft.UI.Windowing.AppWindow.GetFromWindowId(wndId);
        }

        public void MoveToBottomRight()
        {
            var appWindow = GetAppWindowForCurrentWindow();
            var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(appWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
            var size = appWindow.Size;
            const int margin = 16;

            int x = displayArea.WorkArea.X + Math.Max(0, displayArea.WorkArea.Width - size.Width - margin);
            int y = displayArea.WorkArea.Y + Math.Max(0, displayArea.WorkArea.Height - size.Height - margin);

            appWindow.Move(new Windows.Graphics.PointInt32(x, y));
        }

        private void UpdateShortcutText()
        {
            ShortcutTextBox.Text = App.FormatShortcut(_settings);
        }

        private void RecordButton_Click(object sender, RoutedEventArgs e)
        {
            _isRecording = true;
            StatusText.Visibility = Visibility.Visible;
            RecordButton.IsEnabled = false;
            this.Content.Focus(FocusState.Programmatic);
        }

        private void Content_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (!_isRecording) return;

            var key = e.Key;
            if (key == VirtualKey.Control || key == VirtualKey.Shift || key == VirtualKey.Menu || key == VirtualKey.LeftWindows || key == VirtualKey.RightWindows)
            {
                return; // Wait for a non-modifier key
            }

            uint modifiers = 0;
            var ctrlState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
            var shiftState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
            var altState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu);
            var winState = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.LeftWindows);

            if ((ctrlState & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down) modifiers |= HotkeyManager.MOD_CONTROL;
            if ((shiftState & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down) modifiers |= HotkeyManager.MOD_SHIFT;
            if ((altState & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down) modifiers |= HotkeyManager.MOD_ALT;
            if ((winState & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down) modifiers |= HotkeyManager.MOD_WIN;

            if (modifiers == 0) return; // Require at least one modifier

            _settings.HotkeyModifiers = modifiers;
            _settings.HotkeyKey = (uint)key;

            SettingsManager.Save(_settings);
            _hotkeyManager.UpdateHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey);

            UpdateShortcutText();
            if (Application.Current is App app)
            {
                app.RefreshShortcutDependentMenus();
            }

            _isRecording = false;
            StatusText.Visibility = Visibility.Collapsed;
            RecordButton.IsEnabled = true;
        }
    }
}
