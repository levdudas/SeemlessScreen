# UI Redesign Implementation Plan

> **For Claude:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Redesign the Switcher window and tray menu for better action grouping, info hierarchy, visual consistency, and usability.

**Architecture:** Six focused change sets across three files. XAML changes are validated by build. No unit tests exist for WinUI 3 UI — each task ends with a `dotnet build` verification. Tasks are ordered to avoid broken intermediate states.

**Tech Stack:** WinUI 3 (Windows App SDK), C# 12, .NET 9, Segoe Fluent Icons, DWM thumbnails.

---

## Reference: Design Doc

See `docs/plans/2026-02-22-ui-redesign-design.md` for rationale behind each change.

---

## Task 1: Window size, padding, and header XAML

**Files:**
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml`
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml.cs`

**Step 1: Update window size in constructor**

In `FloatingControlWindow.xaml.cs`, locate the constructor (around line 52–57). Change:
```csharp
int width = 840;
int height = 640;
```
to:
```csharp
int width = 900;
int height = 660;
```

**Step 2: Replace header row in XAML**

In `FloatingControlWindow.xaml`, replace the entire `<Grid Grid.Row="0" ...>` block (lines 49–78) with:

```xaml
<Grid Grid.Row="0" Margin="0,0,0,16">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="Auto" />
    </Grid.ColumnDefinitions>

    <TextBlock x:Name="StatusTextBlock"
               Grid.Column="0"
               Text="Not sharing"
               FontSize="13"
               Foreground="{ThemeResource TextFillColorSecondaryBrush}"
               VerticalAlignment="Center" />

    <Button x:Name="CloseButton"
            Grid.Column="1"
            Click="CloseButton_Click"
            Width="32" Height="32"
            Padding="0"
            Background="Transparent"
            BorderThickness="0"
            VerticalAlignment="Center">
        <Button.Resources>
            <SolidColorBrush x:Key="ButtonBackgroundPointerOver" Color="{ThemeResource ControlFillColorSecondaryBrush}" />
            <SolidColorBrush x:Key="ButtonBackgroundPressed" Color="{ThemeResource ControlFillColorTertiaryBrush}" />
        </Button.Resources>
        <FontIcon FontFamily="Segoe Fluent Icons" Glyph="&#xE711;" FontSize="12"
                  Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
    </Button>
</Grid>
```

Also update the outer `<Border>` padding from `Padding="20"` to `Padding="16"`.

And update the GridView margin: `<StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Spacing="10">` — wait, actually the footer `Margin="0,20,0,0"` should become `Margin="0,16,0,0"` (will be done in Task 5).

**Step 3: Add CloseButton_Click handler in code-behind**

In `FloatingControlWindow.xaml.cs`, add after `StopSharingButton_Click`:

```csharp
private void CloseButton_Click(object sender, RoutedEventArgs e)
{
    Hide();
}
```

**Step 4: Build and verify**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64
```
Expected: Build succeeded, 0 errors.

**Step 5: Commit**

```bash
git add screenshare-main/Views/FloatingControlWindow.xaml screenshare-main/Views/FloatingControlWindow.xaml.cs
git commit -m "feat: compact header with status label and close button"
```

---

## Task 2: Header status text — expose GetWindowTitle and wire it up

**Files:**
- Modify: `screenshare-main/WindowManager.cs`
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml.cs`

**Step 1: Add public GetWindowTitle to WindowManager**

In `WindowManager.cs`, add after the existing private `GetWindowTextLength` DllImport (around line 77):

```csharp
public static string GetWindowTitle(IntPtr hWnd)
{
    int length = GetWindowTextLength(hWnd);
    if (length == 0) return string.Empty;
    var sb = new StringBuilder(length + 1);
    GetWindowText(hWnd, sb, sb.Capacity);
    return sb.ToString();
}
```

**Step 2: Add UpdateStatusText in FloatingControlWindow.xaml.cs**

Add this private method:

```csharp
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
```

**Step 3: Call UpdateStatusText from SetCurrentSharedHwnd and RefreshWindows**

In `SetCurrentSharedHwnd`, add `UpdateStatusText();` after `UpdateSharedHighlight();`:

```csharp
public void SetCurrentSharedHwnd(IntPtr hwnd)
{
    _currentSharedHwnd = hwnd;
    UpdateSharedHighlight();
    UpdateStatusText();
}
```

In `RefreshWindows`, add `UpdateStatusText();` after the existing `ActiveWindowModeButton.IsChecked = ...` lines.

**Step 4: Build and verify**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64
```
Expected: Build succeeded, 0 errors.

**Step 5: Commit**

```bash
git add screenshare-main/WindowManager.cs screenshare-main/Views/FloatingControlWindow.xaml.cs
git commit -m "feat: show current sharing status in switcher header"
```

---

## Task 3: Tile template XAML — size, corner radius, info hierarchy, overlay elements

**Files:**
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml`

**Step 1: Replace the WindowTileTemplate DataTemplate**

Locate the `<DataTemplate x:Key="WindowTileTemplate" ...>` block (lines 13–31) and replace it entirely with:

```xaml
<DataTemplate x:Key="WindowTileTemplate" x:DataType="local:WindowInfo">
    <Grid x:Name="TileContainer" Width="260" Height="195" Margin="8"
          Background="{ThemeResource ControlFillColorDefaultBrush}" CornerRadius="8">
        <Grid.RowDefinitions>
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <!-- Thumbnail area -->
        <Border x:Name="ThumbnailPlaceholder" Margin="5"
                BorderBrush="Transparent" BorderThickness="0" CornerRadius="6" />

        <!-- Sharing badge (top-right corner of thumbnail area) -->
        <Border x:Name="SharingBadge"
                Grid.Row="0"
                HorizontalAlignment="Right"
                VerticalAlignment="Top"
                Margin="0,8,8,0"
                Padding="6,2"
                CornerRadius="4"
                Visibility="Collapsed">
            <Border.Background>
                <SolidColorBrush Color="{ThemeResource SystemAccentColor}" />
            </Border.Background>
            <TextBlock Text="Sharing" FontSize="11" Foreground="White" />
        </Border>

        <!-- Info row -->
        <StackPanel Grid.Row="1" Orientation="Horizontal" Margin="10,8,10,10">
            <Image Source="{x:Bind Icon}" Width="20" Height="20" Margin="0,0,8,0"
                   VerticalAlignment="Center" />
            <StackPanel VerticalAlignment="Center">
                <TextBlock Text="{x:Bind Title}" FontSize="13" FontWeight="SemiBold"
                           TextTrimming="CharacterEllipsis" MaxWidth="195" />
                <TextBlock Text="{x:Bind ProcessName}" FontSize="11"
                           Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                           TextTrimming="CharacterEllipsis" MaxWidth="195" />
            </StackPanel>
        </StackPanel>

        <!-- Highlight border overlay (2px accent border, controlled from code-behind) -->
        <Border x:Name="HighlightBorder"
                Grid.RowSpan="2"
                BorderThickness="2"
                BorderBrush="Transparent"
                CornerRadius="8"
                IsHitTestVisible="False" />
    </Grid>
</DataTemplate>
```

**Step 2: Build and verify**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64
```
Expected: Build succeeded, 0 errors.

**Step 3: Commit**

```bash
git add screenshare-main/Views/FloatingControlWindow.xaml
git commit -m "feat: redesign tile template - larger, consistent radius, title primary"
```

---

## Task 4: Currently-sharing indicator — border + badge code-behind

**Files:**
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml.cs`

This task replaces the semi-transparent background highlight with a 2px accent border + "Sharing" badge.

**Step 1: Replace `_hwndToHighlight` dictionary type and add `_hwndToSharingBadge`**

Change the field declarations (around lines 17–19):

```csharp
// Old:
private Dictionary<IntPtr, Grid> _hwndToHighlight = new Dictionary<IntPtr, Grid>();

// New:
private Dictionary<IntPtr, Border> _hwndToHighlight = new Dictionary<IntPtr, Border>();
private Dictionary<IntPtr, Border> _hwndToSharingBadge = new Dictionary<IntPtr, Border>();
```

**Step 2: Remove HighlightBrush and add GetAccentBrush**

Remove the old `HighlightBrush` static field:
```csharp
// DELETE this:
private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush HighlightBrush =
    new(Windows.UI.Color.FromArgb(80, 80, 160, 255));
```

Add a helper method instead:
```csharp
private static Microsoft.UI.Xaml.Media.SolidColorBrush GetAccentBrush()
{
    var color = (Windows.UI.Color)Application.Current.Resources["SystemAccentColor"];
    return new Microsoft.UI.Xaml.Media.SolidColorBrush(color);
}

private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush TransparentBrush =
    new(Windows.UI.Color.FromArgb(0, 0, 0, 0));
```

**Step 3: Update UpdateSharedHighlight**

Replace the method body:

```csharp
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
```

**Step 4: Update RegisterDwmThumbnail signature and body**

Change the method signature from:
```csharp
private void RegisterDwmThumbnail(IntPtr sourceHwnd, Border placeholder, Grid tileGrid)
```
to:
```csharp
private void RegisterDwmThumbnail(IntPtr sourceHwnd, Border placeholder, Border highlightBorder, Border sharingBadge)
```

Inside the method, replace the old highlight/background setup:
```csharp
// OLD - DELETE these lines:
_hwndToHighlight[sourceHwnd] = tileGrid;
tileGrid.Background = sourceHwnd == _currentSharedHwnd
    ? HighlightBrush
    : (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources["ControlFillColorDefaultBrush"];

// NEW - add these lines:
if (highlightBorder != null) _hwndToHighlight[sourceHwnd] = highlightBorder;
if (sharingBadge != null) _hwndToSharingBadge[sourceHwnd] = sharingBadge;

bool isSharing = sourceHwnd == _currentSharedHwnd;
if (highlightBorder != null)
    highlightBorder.BorderBrush = isSharing ? GetAccentBrush() : TransparentBrush;
if (sharingBadge != null)
    sharingBadge.Visibility = isSharing ? Visibility.Visible : Visibility.Collapsed;
```

**Step 5: Update call sites in WindowList_ContainerContentChanging**

Replace the variable lookups and RegisterDwmThumbnail calls:

```csharp
// OLD:
var border = FindVisualChild<Border>(container, "ThumbnailPlaceholder");
var tileGrid = FindVisualChild<Grid>(container, "TileContainer");
if (border != null && tileGrid != null)
{
    RegisterDwmThumbnail(windowInfo.Hwnd, border, tileGrid);
}
else
{
    container.Loaded += (s, e) =>
    {
        var b = FindVisualChild<Border>(container, "ThumbnailPlaceholder");
        var g = FindVisualChild<Grid>(container, "TileContainer");
        if (b != null && g != null)
        {
            RegisterDwmThumbnail(windowInfo.Hwnd, b, g);
        }
    };
}

// NEW:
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
```

**Step 6: Update ClearThumbnails to clear both new dictionaries**

```csharp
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
    _hwndToSharingBadge.Clear();   // add this line
}
```

**Step 7: Build and verify**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64
```
Expected: Build succeeded, 0 errors.

**Step 8: Commit**

```bash
git add screenshare-main/Views/FloatingControlWindow.xaml.cs
git commit -m "feat: replace tile highlight with accent border and Sharing badge"
```

---

## Task 5: Footer action bar — move AWM button, update both button colors

**Files:**
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml`
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml.cs`

**Step 1: Replace the footer Grid in XAML**

Replace the existing `<Grid Grid.Row="2" ...>` block (the footer row) with:

```xaml
<Grid Grid.Row="2" Margin="0,16,0,0">
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="Auto" />
        <ColumnDefinition Width="*" />
        <ColumnDefinition Width="Auto" />
    </Grid.ColumnDefinitions>

    <ToggleButton x:Name="ActiveWindowModeButton" Grid.Column="0"
                  Click="ActiveWindowModeButton_Click"
                  CornerRadius="8" Padding="20,10" FontSize="15" FontWeight="SemiBold"
                  Content="Active Window Mode">
        <ToggleButton.Resources>
            <SolidColorBrush x:Key="ToggleButtonBackground" Color="{ThemeResource SystemAccentColor}" />
            <SolidColorBrush x:Key="ToggleButtonBackgroundChecked" Color="{ThemeResource SystemAccentColorDark1}" />
            <SolidColorBrush x:Key="ToggleButtonBackgroundPointerOver" Color="{ThemeResource SystemAccentColorLight1}" />
            <SolidColorBrush x:Key="ToggleButtonBackgroundPressed" Color="{ThemeResource SystemAccentColorDark2}" />
            <SolidColorBrush x:Key="ToggleButtonBackgroundCheckedPointerOver" Color="{ThemeResource SystemAccentColorLight1}" />
            <SolidColorBrush x:Key="ToggleButtonBackgroundCheckedPressed" Color="{ThemeResource SystemAccentColorDark2}" />
            <SolidColorBrush x:Key="ToggleButtonForeground" Color="White" />
            <SolidColorBrush x:Key="ToggleButtonForegroundChecked" Color="White" />
            <SolidColorBrush x:Key="ToggleButtonForegroundPointerOver" Color="White" />
            <SolidColorBrush x:Key="ToggleButtonForegroundPressed" Color="White" />
            <SolidColorBrush x:Key="ToggleButtonForegroundCheckedPointerOver" Color="White" />
            <SolidColorBrush x:Key="ToggleButtonForegroundCheckedPressed" Color="White" />
        </ToggleButton.Resources>
    </ToggleButton>

    <Button x:Name="StopSharingButton" Grid.Column="2"
            Click="StopSharingButton_Click"
            Content="Stop Sharing"
            Foreground="White" CornerRadius="8" Padding="20,10"
            FontSize="15" FontWeight="SemiBold">
        <Button.Resources>
            <SolidColorBrush x:Key="ButtonBackground" Color="#C42B1C" />
            <SolidColorBrush x:Key="ButtonBackgroundPointerOver" Color="#D5362A" />
            <SolidColorBrush x:Key="ButtonBackgroundPressed" Color="#A82518" />
            <SolidColorBrush x:Key="ButtonForeground" Color="White" />
            <SolidColorBrush x:Key="ButtonForegroundPointerOver" Color="White" />
            <SolidColorBrush x:Key="ButtonForegroundPressed" Color="White" />
        </Button.Resources>
    </Button>
</Grid>
```

**Step 2: Update SetActiveWindowModeState in code-behind to show ✓ prefix**

```csharp
public void SetActiveWindowModeState(bool isActiveWindowModeEnabled)
{
    ActiveWindowModeButton.IsChecked = isActiveWindowModeEnabled;
    ActiveWindowModeButton.Content = isActiveWindowModeEnabled
        ? "✓ Active Window Mode"
        : "Active Window Mode";
}
```

Also update `RefreshWindows` where it sets `ActiveWindowModeButton.IsChecked`:

```csharp
if (Application.Current is App app)
{
    ActiveWindowModeButton.IsChecked = app.IsActiveWindowModeEnabled;
    ActiveWindowModeButton.Content = app.IsActiveWindowModeEnabled
        ? "✓ Active Window Mode"
        : "Active Window Mode";
}
```

**Step 3: Build and verify**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64
```
Expected: Build succeeded, 0 errors.

**Step 4: Commit**

```bash
git add screenshare-main/Views/FloatingControlWindow.xaml screenshare-main/Views/FloatingControlWindow.xaml.cs
git commit -m "feat: move Active Window Mode to footer, update button colors to Fluent palette"
```

---

## Task 6: Tray menu — rename items, add separator, consistent casing

**Files:**
- Modify: `screenshare-main/App.xaml.cs`

**Step 1: Update GetShowSwitcherMenuText**

In `App.xaml.cs` around line 167, change:
```csharp
return $"Show switcher ({FormatShortcut(settings)})";
```
to:
```csharp
return $"Show Switcher ({FormatShortcut(settings)})";
```

**Step 2: Rename "Active window mode" to "Follow Active Window"**

Find the `ToggleMenuFlyoutItem` construction (around line 130–135):
```csharp
_trayActiveWindowModeItem = new ToggleMenuFlyoutItem
{
    Text = "Active window mode",
    ...
};
```
Change `Text` to:
```csharp
Text = "Follow Active Window",
```

**Step 3: Update "Stop sharing" casing and add second separator**

Find:
```csharp
var stopSharingItem = new MenuFlyoutItem { Text = "Stop sharing", Command = StopSharingCommand };
menu.Items.Add(stopSharingItem);

var settingsItem = new MenuFlyoutItem { Text = "Settings", Command = SettingsCommand };
menu.Items.Add(settingsItem);
```

Replace with:
```csharp
var stopSharingItem = new MenuFlyoutItem { Text = "Stop Sharing", Command = StopSharingCommand };
menu.Items.Add(stopSharingItem);

menu.Items.Add(new MenuFlyoutSeparator());

var settingsItem = new MenuFlyoutItem { Text = "Settings", Command = SettingsCommand };
menu.Items.Add(settingsItem);
```

**Step 4: Build and verify**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64
```
Expected: Build succeeded, 0 errors.

**Step 5: Commit**

```bash
git add screenshare-main/App.xaml.cs
git commit -m "feat: update tray menu labels and add separator before Settings"
```

---

## Task 7: Final build check and smoke test

**Step 1: Clean build**

```bash
dotnet build screenshare-main/SeamlessSwitcher.csproj -r win-x64 -c Debug
```
Expected: Build succeeded, 0 errors, 0 warnings (or only pre-existing warnings).

**Step 2: Verify visually (manual)**

Run the app. Check:
- [ ] Switcher window is 900×660, centered
- [ ] Header shows "Not sharing" in small secondary text with X button at right
- [ ] Clicking X closes the switcher (same as Escape)
- [ ] Tiles are 260×195, corner radius 8, title is primary (larger/bold), process name is smaller below
- [ ] Currently-shared window tile shows a 2px accent-colored border + "Sharing" badge in the thumbnail corner
- [ ] Footer has "Active Window Mode" (left) and "Stop Sharing" (right)
- [ ] "Active Window Mode" button uses the Windows accent color
- [ ] "Stop Sharing" button is dark red (#C42B1C)
- [ ] "✓ Active Window Mode" content when mode is active
- [ ] Tray menu shows "Show Switcher (…)", "Follow Active Window", "Stop Sharing", separator, "Settings", separator, "Exit"
- [ ] After sharing a window, reopening the switcher shows "Sharing: [window title]" in the header

**Step 3: Final commit (if any minor fixes were needed)**

```bash
git add -p
git commit -m "fix: ui redesign tweaks from smoke test"
```
