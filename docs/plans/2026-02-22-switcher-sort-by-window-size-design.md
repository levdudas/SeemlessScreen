# Design: Sort Switcher Thumbnails by Window Size

**Date:** 2026-02-22
**Status:** Approved

## Summary

Sort the thumbnails displayed in the Switcher (FloatingControlWindow) by the actual pixel area of each window, largest first. Windows with equal area break ties alphabetically by title.

## Motivation

The current sort is alphabetical by title, which gives no visual hierarchy. Sorting by size puts the most prominent windows (large editors, browsers, documents) at the front, matching how users visually prioritise windows on their desktop.

## Approach

Store the window area on `WindowInfo` at enumeration time, then sort by it in the UI layer.

## Changes

### 1. `WindowInfo` — new property

```csharp
public long WindowArea { get; set; }
```

Area is `width × height` in pixels. `long` avoids overflow on multi-monitor/high-DPI setups.

### 2. `WindowManager` — new P/Invoke + helper

Import `GetWindowPlacement` and its `WINDOWPLACEMENT` struct.

Add private helper:

```csharp
private static long GetWindowAreaForSorting(IntPtr hWnd, bool isMinimized)
```

- **Normal window:** call `GetWindowRect` → `width * height`
- **Minimized window:** call `GetWindowPlacement` → read `rcNormalPosition` → `width * height`

Using `GetWindowPlacement.rcNormalPosition` for minimized windows gives the restored size so they sort naturally alongside non-minimized windows rather than being penalised for being off-screen.

### 3. `WindowManager.GetCapturableWindows()` — populate area

When constructing each `WindowInfo`:

```csharp
WindowArea = GetWindowAreaForSorting(hWnd, IsIconic(hWnd))
```

### 4. `FloatingControlWindow.RefreshWindows()` — sort change

```csharp
// Before
var windows = WindowManager.GetCapturableWindows().OrderBy(w => w.Title).ToList();

// After
var windows = WindowManager.GetCapturableWindows()
    .OrderByDescending(w => w.WindowArea)
    .ThenBy(w => w.Title)
    .ToList();
```

## Files Changed

| File | Change |
|------|--------|
| `screenshare-main/WindowManager.cs` | Add `WindowArea` to `WindowInfo`; add `GetWindowPlacement` P/Invoke + `GetWindowAreaForSorting` helper; populate `WindowArea` in `GetCapturableWindows()` |
| `screenshare-main/Views/FloatingControlWindow.xaml.cs` | Change sort in `RefreshWindows()` |

## Constraints / Notes

- No UI layout changes required.
- `GetWindowPlacement` is not currently imported — one new P/Invoke needed.
- `RECT` struct is already defined privately in `WindowManager`; `WINDOWPLACEMENT` needs to be added.
- Secondary sort by title ensures deterministic order for windows of identical size.
