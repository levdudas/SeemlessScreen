# Switcher Sort by Window Size — Implementation Plan

> **For Claude:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Sort the Switcher thumbnails by window pixel area (largest first), using restored size for minimized windows.

**Architecture:** Add `WindowArea` to `WindowInfo`, populate it during enumeration in `WindowManager.GetCapturableWindows()` using `GetWindowRect` (normal windows) or `GetWindowPlacement.rcNormalPosition` (minimized), then change the LINQ sort in `FloatingControlWindow.RefreshWindows()`.

**Tech Stack:** C# 12 / .NET 9.0, WinUI 3 (Windows App SDK), Win32 P/Invoke (`user32.dll`).

---

### Task 1: Add `WindowArea` property to `WindowInfo`

**Files:**
- Modify: `screenshare-main/WindowManager.cs:11-45` (the `WindowInfo` class)

**Step 1: Add the property**

In `WindowManager.cs`, inside the `WindowInfo` class, after the `IsRealWindow` property (line 17), add:

```csharp
public long WindowArea { get; set; }
```

The class should now look like:

```csharp
public class WindowInfo : INotifyPropertyChanged
{
    public IntPtr Hwnd { get; set; }
    public string Title { get; set; } = string.Empty;
    public uint ProcessId { get; set; }
    public bool IsMinimized { get; set; }
    public bool IsRealWindow { get; set; }
    public long WindowArea { get; set; }
    // ... rest unchanged
```

**Step 2: Build to confirm no errors**

In the project root:
```
dotnet build screenshare-main/SeamlessSwitcher.csproj
```
Expected: Build succeeded, 0 errors.

**Step 3: Commit**

```bash
git add screenshare-main/WindowManager.cs
git commit -m "feat: add WindowArea property to WindowInfo"
```

---

### Task 2: Add `GetWindowPlacement` P/Invoke and `WINDOWPLACEMENT` struct

**Files:**
- Modify: `screenshare-main/WindowManager.cs` — the `WindowManager` static class (after the existing `RECT` struct, around line 134)

**Step 1: Add the `WINDOWPLACEMENT` struct**

After the existing `RECT` struct definition (lines 127–134), add:

```csharp
[StructLayout(LayoutKind.Sequential)]
private struct WINDOWPLACEMENT
{
    public int length;
    public int flags;
    public int showCmd;
    public int ptMinPositionX;
    public int ptMinPositionY;
    public int ptMaxPositionX;
    public int ptMaxPositionY;
    public RECT rcNormalPosition;
}
```

Note: `POINT` (two ints) is flattened into individual int fields — this preserves the correct struct layout for the Win32 ABI.

**Step 2: Add the `GetWindowPlacement` DllImport**

After the existing `GetWindowRect` DllImport (lines 102–103), add:

```csharp
[DllImport("user32.dll", SetLastError = true)]
private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
```

**Step 3: Build to confirm no errors**

```
dotnet build screenshare-main/SeamlessSwitcher.csproj
```
Expected: Build succeeded, 0 errors.

**Step 4: Commit**

```bash
git add screenshare-main/WindowManager.cs
git commit -m "feat: add GetWindowPlacement P/Invoke and WINDOWPLACEMENT struct"
```

---

### Task 3: Add `GetWindowAreaForSorting` helper

**Files:**
- Modify: `screenshare-main/WindowManager.cs` — inside the `WindowManager` static class, alongside the other private helpers (e.g. after `IsLargeEnoughForRealWindow`, around line 272)

**Step 1: Add the helper method**

```csharp
private static long GetWindowAreaForSorting(IntPtr hWnd, bool isMinimized)
{
    if (isMinimized)
    {
        var placement = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        if (GetWindowPlacement(hWnd, ref placement))
        {
            int width = Math.Abs(placement.rcNormalPosition.Right - placement.rcNormalPosition.Left);
            int height = Math.Abs(placement.rcNormalPosition.Bottom - placement.rcNormalPosition.Top);
            return (long)width * height;
        }
        return 0;
    }

    if (GetWindowRect(hWnd, out RECT rect))
    {
        int width = Math.Abs(rect.Right - rect.Left);
        int height = Math.Abs(rect.Bottom - rect.Top);
        return (long)width * height;
    }

    return 0;
}
```

- `Marshal.SizeOf<WINDOWPLACEMENT>()` is required by the Win32 API: `GetWindowPlacement` reads `length` to validate the struct size.
- Returns `0` on failure so such windows sort to the end.
- Casts one factor to `long` before multiplying to prevent int overflow on large/multi-monitor windows (e.g. 3840 × 2160 = 8,294,400 — fits in int, but 7680 × 4320 = 33,177,600 — also fits, still safe with long for headroom).

**Step 2: Build to confirm no errors**

```
dotnet build screenshare-main/SeamlessSwitcher.csproj
```
Expected: Build succeeded, 0 errors.

**Step 3: Commit**

```bash
git add screenshare-main/WindowManager.cs
git commit -m "feat: add GetWindowAreaForSorting helper to WindowManager"
```

---

### Task 4: Populate `WindowArea` in `GetCapturableWindows()`

**Files:**
- Modify: `screenshare-main/WindowManager.cs:168-176` (the `WindowInfo` object initializer inside `EnumWindows` callback)

**Step 1: Update the object initializer**

The current initializer (lines 168–175):

```csharp
windows.Add(new WindowInfo
{
    Hwnd = hWnd,
    Title = title,
    ProcessId = processId,
    IsMinimized = IsIconic(hWnd),
    IsRealWindow = IsRealWindow(hWnd)
});
```

Change to:

```csharp
bool isMinimized = IsIconic(hWnd);
windows.Add(new WindowInfo
{
    Hwnd = hWnd,
    Title = title,
    ProcessId = processId,
    IsMinimized = isMinimized,
    IsRealWindow = IsRealWindow(hWnd),
    WindowArea = GetWindowAreaForSorting(hWnd, isMinimized)
});
```

Note: `isMinimized` is captured in a local variable to avoid calling `IsIconic` twice.

**Step 2: Build to confirm no errors**

```
dotnet build screenshare-main/SeamlessSwitcher.csproj
```
Expected: Build succeeded, 0 errors.

**Step 3: Commit**

```bash
git add screenshare-main/WindowManager.cs
git commit -m "feat: populate WindowArea during window enumeration"
```

---

### Task 5: Change sort in `RefreshWindows()`

**Files:**
- Modify: `screenshare-main/Views/FloatingControlWindow.xaml.cs:117`

**Step 1: Replace the sort**

Current line 117:

```csharp
var windows = WindowManager.GetCapturableWindows().OrderBy(w => w.Title).ToList();
```

Replace with:

```csharp
var windows = WindowManager.GetCapturableWindows()
    .OrderByDescending(w => w.WindowArea)
    .ThenBy(w => w.Title)
    .ToList();
```

**Step 2: Build**

```
dotnet build screenshare-main/SeamlessSwitcher.csproj
```
Expected: Build succeeded, 0 errors.

**Step 3: Manual verification**

Run the app. Open the Switcher. Confirm:
- The largest windows (full-screen browser, large editor, etc.) appear first (top-left).
- Smaller windows (narrow tools, small utilities) appear later.
- Minimized windows appear interspersed based on their restored size, not all at the end.
- Windows of identical size are in alphabetical title order within their group.

**Step 4: Commit**

```bash
git add screenshare-main/Views/FloatingControlWindow.xaml.cs
git commit -m "feat: sort Switcher thumbnails by window area, largest first"
```

---

## Summary of Changes

| File | What changes |
|------|-------------|
| `screenshare-main/WindowManager.cs` | `WindowArea` on `WindowInfo`; `WINDOWPLACEMENT` struct; `GetWindowPlacement` P/Invoke; `GetWindowAreaForSorting` helper; populate `WindowArea` in `GetCapturableWindows()` |
| `screenshare-main/Views/FloatingControlWindow.xaml.cs` | Sort in `RefreshWindows()` |
