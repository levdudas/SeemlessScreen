# Filter TextInputHost + Fix Active Window Mode Button — Implementation Plan

> **For Claude:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Hide the TextInputHost process from the Switcher window list, and make the Active Window Mode button in the Switcher always activate (never deactivate).

**Architecture:** Two independent one-method edits. Fix 1 adds a process-name guard in `WindowManager.GetCapturableWindows()`. Fix 2 replaces the toggle logic in `FloatingControlWindow.ActiveWindowModeButton_Click` with always-on logic.

**Tech Stack:** C# 12 / .NET 9.0, WinUI 3 (Windows App SDK), `System.Diagnostics.Process`.

---

### Task 1: Filter TextInputHost in `GetCapturableWindows()`

**Files:**
- Modify: `screenshare-main/WindowManager.cs` — inside the `EnumWindows` callback in `GetCapturableWindows()`

**Context:**
The `EnumWindows` callback currently has this sequence (around lines 164–167):

```csharp
GetWindowThreadProcessId(hWnd, out uint processId);

if (processId == currentProcessId) return true;
```

`TextInputHost.exe` (the Windows Input Experience / touch keyboard host) passes all existing filters and shows up in the list. We block it by checking the process name immediately after the current-process guard.

**Step 1: Add the TextInputHost filter**

After the line `if (processId == currentProcessId) return true;`, insert:

```csharp
try
{
    var proc = System.Diagnostics.Process.GetProcessById((int)processId);
    if (string.Equals(proc.ProcessName, "TextInputHost", StringComparison.OrdinalIgnoreCase))
        return true;
}
catch { }
```

The `System.Diagnostics` namespace is already imported at the top of the file (used in `LoadWindowAssetsAsync`). The try-catch handles the race condition where the process exits between enumeration and name lookup.

**Step 2: Build**

```
dotnet build c:\SeemlessScreen-claude\screenshare-main\SeamlessSwitcher.csproj
```
Expected: 0 errors.

**Step 3: Commit**

```bash
cd /c/SeemlessScreen-claude
git add screenshare-main/WindowManager.cs
git commit -m "fix: exclude TextInputHost process from Switcher window list

Co-Authored-By: Claude Sonnet 4.6 <noreply@anthropic.com>"
```

---

### Task 2: Active Window Mode button always activates

**Files:**
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml.cs` — `ActiveWindowModeButton_Click` (around line 445)

**Context:**
The current handler reads `IsChecked` from the `ToggleButton` and passes it to `SetActiveWindowMode`. This means clicking the button while Active Window Mode is already on unchecks it and deactivates the mode. The desired behavior: the button in the Switcher only ever activates (never deactivates). Deactivation remains available via the system tray menu (`ToggleActiveWindowMode`).

**Current code (lines 445–456):**

```csharp
private void ActiveWindowModeButton_Click(object sender, RoutedEventArgs e)
{
    if (Application.Current is App app)
    {
        bool enabled = ActiveWindowModeButton.IsChecked ?? false;
        app.SetActiveWindowMode(enabled);
        if (enabled)
        {
            Hide();
        }
    }
}
```

**Step 1: Replace the handler body**

Replace the entire method body with:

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

**Step 2: Build**

```
dotnet build c:\SeemlessScreen-claude\screenshare-main\SeamlessSwitcher.csproj
```
Expected: 0 errors.

**Step 3: Manual verification**

Run the app:
- Open the Switcher. Click "Active Window Mode" once → mode activates, Switcher hides.
- Open the Switcher again (hotkey). The button should appear checked/highlighted. Click it again → mode stays active, Switcher hides again (does NOT deactivate).
- Deactivate via tray menu → mode turns off, button becomes unchecked next time Switcher opens.

**Step 4: Commit**

```bash
cd /c/SeemlessScreen-claude
git add screenshare-main/Views/FloatingControlWindow.xaml.cs
git commit -m "fix: Active Window Mode button always activates, never deactivates

Co-Authored-By: Claude Sonnet 4.6 <noreply@anthropic.com>"
```

---

## Summary of Changes

| File | Change |
|------|--------|
| `screenshare-main/WindowManager.cs` | Skip `TextInputHost` process in `GetCapturableWindows()` |
| `screenshare-main/Views/FloatingControlWindow.xaml.cs` | `ActiveWindowModeButton_Click` always forces `IsChecked = true` and calls `SetActiveWindowMode(true)` |
