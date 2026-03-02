using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.Collections.Generic;
using System;
using System.Linq;
using Windows.System;

namespace SeamlessSwitcher
{
    public partial class App : Application, System.ComponentModel.INotifyPropertyChanged
    {
        private SharedSurfaceWindow _sharedSurfaceWindow;
        private FloatingControlWindow _floatingControlWindow;
        private HotkeyManager _hotkeyManager;
        private SettingsWindow _settingsWindow;
        private ActiveWindowTracker _activeWindowTracker;
        private bool _isActiveWindowModeEnabled;
        private H.NotifyIcon.TaskbarIcon _trayIcon;
        private MenuFlyoutItem? _trayShowSwitcherItem;
        private ToggleMenuFlyoutItem? _trayActiveWindowModeItem;
        private AppCommandPipe? _commandPipe;
        private static readonly Uri TrayIconNormalUri = new("ms-appx:///Assets/TrayIcon.ico");
        private static readonly Uri TrayIconActiveUri = new("ms-appx:///Assets/TrayIconActive.ico");

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        public App()
        {
            this.InitializeComponent();
            ShowSwitcherCommand = new RelayCommand(ShowSwitcher);
            SettingsCommand = new RelayCommand(ShowSettings);
            ToggleActiveWindowModeCommand = new RelayCommand(ToggleActiveWindowMode);
            StopSharingCommand = new RelayCommand(StopSharing);
            ExitCommand = new RelayCommand(Exit);
        }

        public System.Windows.Input.ICommand ShowSwitcherCommand { get; }
        public System.Windows.Input.ICommand SettingsCommand { get; }
        public System.Windows.Input.ICommand ToggleActiveWindowModeCommand { get; }
        public System.Windows.Input.ICommand StopSharingCommand { get; }
        public System.Windows.Input.ICommand ExitCommand { get; }

        public bool IsActiveWindowModeEnabled
        {
            get => _isActiveWindowModeEnabled;
            set
            {
                if (_isActiveWindowModeEnabled != value)
                {
                    _isActiveWindowModeEnabled = value;
                    if (_activeWindowTracker != null)
                    {
                        if (_isActiveWindowModeEnabled) _activeWindowTracker.Start();
                        else _activeWindowTracker.Stop();
                    }
                    UpdateActiveWindowModeVisuals();
                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsActiveWindowModeEnabled)));
                }
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            var launchCommands = CollectLaunchCommands(e.Arguments);
            if (TryForwardTaskCommands(launchCommands))
            {
                Environment.Exit(0);
                return;
            }

            string rawCommandLine = string.Join(' ', Environment.GetCommandLineArgs().Skip(1));
            if (launchCommands.Count == 0 &&
                !string.IsNullOrWhiteSpace(rawCommandLine) &&
                AppCommandPipe.TrySend(rawCommandLine, timeoutMilliseconds: 500))
            {
                Environment.Exit(0);
                return;
            }

            TaskbarJumpListHelper.Initialize();

            var settings = SettingsManager.Load();

            _sharedSurfaceWindow = new SharedSurfaceWindow();
            _sharedSurfaceWindow.Activate();

            _floatingControlWindow = new FloatingControlWindow();
            _floatingControlWindow.WindowSelected += OnWindowSelected;

            _hotkeyManager = new HotkeyManager(_sharedSurfaceWindow, settings);
            _hotkeyManager.HotkeyPressed += (s, args) => ShowSwitcher();

            _activeWindowTracker = new ActiveWindowTracker();
            _activeWindowTracker.ActiveWindowChanged += (s, hwnd) =>
            {
                _sharedSurfaceWindow.DispatcherQueue.TryEnqueue(() =>
                {
                    _sharedSurfaceWindow.SwitchToWindow(hwnd);
                });
            };

            _commandPipe = new AppCommandPipe();
            _commandPipe.CommandReceived += command =>
            {
                var commands = CollectLaunchCommands(command);
                _sharedSurfaceWindow.DispatcherQueue.TryEnqueue(() => HandleLaunchCommands(commands));
            };

            CreateTrayIcon();
            RefreshShortcutDependentMenus();
            HandleLaunchCommands(launchCommands);
        }

        private void CreateTrayIcon()
        {
            _trayIcon = new H.NotifyIcon.TaskbarIcon();
            _trayIcon.IconSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(TrayIconNormalUri);
            _trayIcon.ToolTipText = "Seamless Switcher";
            _trayIcon.ContextMenuMode = H.NotifyIcon.ContextMenuMode.PopupMenu;
            _trayIcon.LeftClickCommand = ShowSwitcherCommand;
            _trayIcon.NoLeftClickDelay = true;

            var menu = new MenuFlyout();
            menu.Opening += (s, e) => UpdateTrayMenuLabels();

            _trayShowSwitcherItem = new MenuFlyoutItem { Text = GetShowSwitcherMenuText(), Command = ShowSwitcherCommand };
            menu.Items.Add(_trayShowSwitcherItem);

            _trayActiveWindowModeItem = new ToggleMenuFlyoutItem
            {
                Text = "Follow Active Window",
                IsChecked = IsActiveWindowModeEnabled,
                Command = ToggleActiveWindowModeCommand
            };
            menu.Items.Add(_trayActiveWindowModeItem);

            var stopSharingItem = new MenuFlyoutItem { Text = "Stop Sharing", Command = StopSharingCommand };
            menu.Items.Add(stopSharingItem);

            menu.Items.Add(new MenuFlyoutSeparator());

            var settingsItem = new MenuFlyoutItem { Text = "Settings", Command = SettingsCommand };
            menu.Items.Add(settingsItem);

            menu.Items.Add(new MenuFlyoutSeparator());

            var exitItem = new MenuFlyoutItem { Text = "Exit", Command = ExitCommand };
            menu.Items.Add(exitItem);

            _trayIcon.ContextFlyout = menu;
            _trayIcon.ForceCreate();
            UpdateActiveWindowModeVisuals();
        }

        private void UpdateTrayMenuLabels()
        {
            if (_trayShowSwitcherItem != null)
            {
                _trayShowSwitcherItem.Text = GetShowSwitcherMenuText();
            }

            if (_trayActiveWindowModeItem != null)
            {
                _trayActiveWindowModeItem.IsChecked = IsActiveWindowModeEnabled;
            }
        }

        internal static string GetShowSwitcherMenuText()
        {
            var settings = SettingsManager.Load();
            return $"Show Switcher ({FormatShortcut(settings)})";
        }

        internal static string FormatShortcut(AppSettings settings)
        {
            var parts = new List<string>();
            if ((settings.HotkeyModifiers & HotkeyManager.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((settings.HotkeyModifiers & HotkeyManager.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((settings.HotkeyModifiers & HotkeyManager.MOD_ALT) != 0) parts.Add("Alt");
            if ((settings.HotkeyModifiers & HotkeyManager.MOD_WIN) != 0) parts.Add("Win");

            parts.Add(FormatShortcutKey((VirtualKey)settings.HotkeyKey));

            return string.Join(" + ", parts);
        }

        private static string FormatShortcutKey(VirtualKey key)
        {
            string keyText = key.ToString();

            if (keyText.Length == 1)
            {
                return keyText.ToUpperInvariant();
            }

            if (keyText.StartsWith("Number", StringComparison.Ordinal) &&
                keyText.Length == "Number0".Length &&
                char.IsDigit(keyText[^1]))
            {
                return keyText[^1].ToString();
            }

            return keyText;
        }

        internal void RefreshShortcutDependentMenus()
        {
            UpdateTrayMenuLabels();
            TaskbarJumpListHelper.UpdateTasks(GetShowSwitcherMenuText(), IsActiveWindowModeEnabled);
        }

        private static List<string> CollectLaunchCommands(string? launchArguments)
        {
            var commands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddIfKnown(string? token)
            {
                var command = TaskbarJumpListHelper.ExtractTaskCommand(token);
                if (command != null)
                {
                    commands.Add(command);
                }
            }

            AddIfKnown(launchArguments);
            if (!string.IsNullOrWhiteSpace(launchArguments))
            {
                foreach (string token in launchArguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    AddIfKnown(token);
                }
            }

            foreach (string token in Environment.GetCommandLineArgs().Skip(1))
            {
                AddIfKnown(token);
            }

            return commands.ToList();
        }

        private static bool TryForwardTaskCommands(IReadOnlyList<string> commands)
        {
            if (commands.Count == 0)
            {
                return false;
            }

            bool forwardedAny = false;
            foreach (string command in commands)
            {
                forwardedAny |= AppCommandPipe.TrySend(command, timeoutMilliseconds: 500);
            }

            return forwardedAny;
        }

        private void HandleLaunchCommands(IReadOnlyList<string> commands)
        {
            if (commands.Count == 0)
            {
                return;
            }

            if (commands.Contains(TaskbarJumpListHelper.SettingsArgument, StringComparer.OrdinalIgnoreCase))
            {
                ShowSettings();
                return;
            }

            if (commands.Contains(TaskbarJumpListHelper.ActiveWindowModeArgument, StringComparer.OrdinalIgnoreCase))
            {
                ToggleActiveWindowMode();
                return;
            }

            if (commands.Contains(TaskbarJumpListHelper.StopSharingArgument, StringComparer.OrdinalIgnoreCase))
            {
                StopSharing();
                return;
            }

            if (commands.Contains(TaskbarJumpListHelper.ShowSwitcherArgument, StringComparer.OrdinalIgnoreCase))
            {
                ShowSwitcher();
            }
        }

        private void OnWindowSelected(object sender, IntPtr hwnd)
        {
            IsActiveWindowModeEnabled = false;
            _sharedSurfaceWindow.SwitchToWindow(hwnd);
            _floatingControlWindow.Hide();
        }

        private void ShowSwitcher()
        {
            if (_floatingControlWindow.IsVisibleOnScreen)
            {
                _floatingControlWindow.Hide();
                return;
            }
            _floatingControlWindow.SetCurrentSharedHwnd(_sharedSurfaceWindow.CurrentSharedHwnd);
            _floatingControlWindow.ShowSwitcher(true);
        }

        internal void ShowSwitcherFromTaskbar()
        {
            // Don't reopen if the switcher was just closed (focus returning to SharedSurfaceWindow triggers this)
            if ((DateTimeOffset.UtcNow - _floatingControlWindow.LastHiddenTime).TotalMilliseconds < 500)
                return;
            ShowSwitcher();
        }

        private void ShowSettings()
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(_hotkeyManager);
                _settingsWindow.Closed += (s, e) => _settingsWindow = null;
            }
            TaskbarIconHelper.SetMode(_settingsWindow, IsActiveWindowModeEnabled);
            _settingsWindow.MoveToBottomRight();
            _settingsWindow.Activate();
        }

        private void ToggleActiveWindowMode()
        {
            SetActiveWindowMode(!IsActiveWindowModeEnabled);
        }

        internal void SetActiveWindowMode(bool enabled)
        {
            if (enabled)
            {
                if (IsActiveWindowModeEnabled)
                {
                    return;
                }

                IsActiveWindowModeEnabled = true;
                _floatingControlWindow?.SetActiveWindowModeState(true);
                _floatingControlWindow?.Hide();
                return;
            }

            if (IsActiveWindowModeEnabled)
            {
                StopSharing();
            }
            else
            {
                _floatingControlWindow?.SetActiveWindowModeState(false);
            }
        }

        private void UpdateActiveWindowModeVisuals()
        {
            UpdateTrayMenuLabels();
            UpdateTrayIconVisual();

            if (_sharedSurfaceWindow != null)
            {
                TaskbarIconHelper.SetMode(_sharedSurfaceWindow, IsActiveWindowModeEnabled);
            }

            if (_floatingControlWindow != null)
            {
                TaskbarIconHelper.SetMode(_floatingControlWindow, IsActiveWindowModeEnabled);
            }

            if (_settingsWindow != null)
            {
                TaskbarIconHelper.SetMode(_settingsWindow, IsActiveWindowModeEnabled);
            }

            RefreshShortcutDependentMenus();
        }

        private void UpdateTrayIconVisual()
        {
            if (_trayIcon == null)
            {
                return;
            }

            var iconUri = IsActiveWindowModeEnabled ? TrayIconActiveUri : TrayIconNormalUri;
            _trayIcon.IconSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(iconUri);
        }

        public void StopSharing()
        {
            IsActiveWindowModeEnabled = false;
            _sharedSurfaceWindow?.StopSharing();
            _floatingControlWindow?.Hide();
        }

        public void Exit()
        {
            _commandPipe?.Dispose();
            _trayIcon?.Dispose();
            _hotkeyManager?.Dispose();
            _sharedSurfaceWindow?.Close();
            _floatingControlWindow?.Close();
            Environment.Exit(0);
        }
    }

    public class RelayCommand : System.Windows.Input.ICommand
    {
        private readonly Action _execute;
        public RelayCommand(Action execute) => _execute = execute;
        public event EventHandler CanExecuteChanged;
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => _execute();
    }
}
