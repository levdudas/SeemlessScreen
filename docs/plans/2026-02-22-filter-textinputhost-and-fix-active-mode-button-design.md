# Filter TextInputHost + Fix Active Window Mode Button — Design

**Date:** 2026-02-22
**Status:** Approved

## Summary

Two independent fixes to the Switcher UI:

1. **TextInputHost filter** — The Windows Input Experience process (`TextInputHost.exe`) appears as a window in the Switcher. It should be hidden.
2. **Active Window Mode button** — The button is a `ToggleButton` that can both activate and deactivate Active Window Mode. It should only ever activate (or stay activated); deactivation remains available via the system tray menu.

---

## Fix 1: Filter TextInputHost

**File:** `screenshare-main/WindowManager.cs` — `GetCapturableWindows()`

After retrieving `processId` and filtering out the current process, add a process name check:

```csharp
try
{
    var proc = System.Diagnostics.Process.GetProcessById((int)processId);
    if (string.Equals(proc.ProcessName, "TextInputHost", StringComparison.OrdinalIgnoreCase))
        return true;
}
catch { }
```

The `processId` is already available at this point. The lookup is fast and a try-catch handles any race condition where the process exits between enumeration and name lookup.

---

## Fix 2: Active Window Mode button always activates

**File:** `screenshare-main/Views/FloatingControlWindow.xaml.cs` — `ActiveWindowModeButton_Click`

Current behavior: reads `IsChecked`, can call `SetActiveWindowMode(false)` when button is unchecked.

New behavior: always sets `IsChecked = true` and calls `SetActiveWindowMode(true)`.

```csharp
private void ActiveWindowModeButton_Click(object sender, RoutedEventArgs e)
{
    if (Application.Current is App app)
    {
        ActiveWindowModeButton.IsChecked = true;
        app.SetActiveWindowMode(true);
        Hide();
    }
}
```

Active Window Mode can still be deactivated via the system tray `ToggleMenuFlyoutItem`, which calls `ToggleActiveWindowMode()` → `SetActiveWindowMode(false)`.

---

## Files Changed

| File | Change |
|------|--------|
| `screenshare-main/WindowManager.cs` | Skip `TextInputHost` process in `GetCapturableWindows()` |
| `screenshare-main/Views/FloatingControlWindow.xaml.cs` | `ActiveWindowModeButton_Click` always activates |
