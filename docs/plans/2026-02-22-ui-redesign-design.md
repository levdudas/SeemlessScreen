# UI Redesign — Design Doc

Date: 2026-02-22

## Overview

Full redesign of the SeamlessSwitcher Switcher window and tray menu. The goals are to fix action grouping, improve tile information hierarchy, add a visible dismiss affordance, adopt consistent Fluent Design language (colors, corner radius), and make tray menu labels self-explanatory.

## Approach Selected

**Approach A: Compact chrome, unified actions.** Slim header showing current sharing status, both primary actions moved to the footer row, tiles made slightly larger with title promoted to primary text, Fluent-correct colors throughout, consistent 8px corner radius.

---

## Section 1: Window & Header

### Window size
- **Was:** 840×640
- **Now:** 900×660

The extra width lets three 260px tiles fit comfortably; the extra height compensates for a taller tile info row.

### Padding
- **Was:** 20px
- **Now:** 16px — gives more content space without looking cramped.

### Header (single compact row, ~44px tall)
- **Left:** Status label — `"Sharing: [window title]"` when a window is actively shared, `"Not sharing"` otherwise. Font: 13px, `TextFillColorSecondaryBrush`.
- **Right:** Small borderless X close button (Segoe Fluent Icons glyph `&#xE8BB;`, 32×32, no background) — calls `Hide()`. Gives a visible dismiss affordance for users who do not know to press Escape.
- **Removed:** The large "Select window to share" heading (24px SemiBold). The window's purpose is self-evident from its thumbnail content.

---

## Section 2: Tile Grid & Tile Layout

### Tile size
- **Was:** 220×180, margin 10
- **Now:** 260×195, margin 8

At 900px − 32px padding = 868px, three 260px tiles with 8px margins (8px left + 8px right per tile = 16px) fit: 3 × (260 + 16) = 828px, leaving 40px comfortable slack.

### Corner radius
- **Was:** 4px
- **Now:** 8px — consistent with WinUI 3 card style.

### Tile info row (bottom strip)
| Field | Was | Now |
|---|---|---|
| Icon | 24px | 20px |
| Primary text | ProcessName 14px SemiBold | **Title** 13px SemiBold |
| Secondary text | Title 12px secondary | **ProcessName** 11px secondary |
| MaxWidth | 160 | 195 |

Window title is promoted to primary because it carries more useful disambiguation (e.g., "Meeting — Google Chrome" vs "YouTube — Google Chrome"). Process name is the label below it.

### Currently-sharing indicator
- **Was:** Semi-transparent blue background overlay (`argb(80, 80, 160, 255)`) covering the tile — obscures the thumbnail.
- **Now:** 2px accent-colored border around the tile (`SystemAccentColor`) + a small "Sharing" text chip badge in the top-right corner of the thumbnail area (8px padding, 12px font, accent fill, white text, 4px corner radius).

---

## Section 3: Footer Action Bar

Both primary actions move to a single footer row, eliminating the current split (Active Window Mode at header top-right, Stop Sharing at footer bottom-right).

### Layout
```
[ ✓ Active Window Mode ]          [ Stop Sharing ]
  left-aligned                     right-aligned
```

### Active Window Mode button
- **Was:** Hardcoded `#0078D4` blue — does not respect the user's Windows accent color.
- **Now:** `{ThemeResource SystemAccentColor}` — adapts to the user's Windows color setting.
- Checked state: slightly darker accent shade (`SystemAccentColorDark1` or equivalent) + a `✓` icon prefix (`&#xE73E;` Segoe Fluent Icon) so the active state is visually unambiguous.
- Remains a `ToggleButton`; behavior is unchanged (only activates, never deactivates via the Switcher).

### Stop Sharing button
- **Was:** `#D32F2F` (Material Design red — wrong design language for a WinUI 3 app).
- **Now:** `#C42B1C` base / `#D5362A` hover / `#A82518` pressed — Fluent-compatible critical red aligned with Windows 11 system error colors.

---

## Section 4: Tray Menu

### Label changes
| Was | Now |
|---|---|
| `Active window mode` | `Follow Active Window` |
| `Show switcher (…)` | `Show Switcher (…)` (casing only) |
| `Stop sharing` | `Stop Sharing` (casing only) |

"Follow Active Window" is clearer than "Active window mode" — it describes behavior rather than naming a mode.

### Separator added
A second separator is added before "Settings" to create two distinct groups:
1. Sharing controls: Show Switcher / Follow Active Window / Stop Sharing
2. App controls: Settings / Exit

**Before:**
```
Show switcher (Ctrl + Shift + S)
Active window mode ✓
Stop sharing
Settings
──────────
Exit
```

**After:**
```
Show Switcher (Ctrl + Shift + S)
Follow Active Window ✓
Stop Sharing
──────────
Settings
──────────
Exit
```

---

## Files to Change

| File | Changes |
|---|---|
| `screenshare-main/Views/FloatingControlWindow.xaml` | Window size, padding, header restructure, tile template, footer layout, all color/radius values |
| `screenshare-main/Views/FloatingControlWindow.xaml.cs` | Header status text update (`SetCurrentSharedHwnd`, `RefreshWindows`), "Sharing" badge show/hide logic, `Hide()` close button handler |
| `screenshare-main/App.xaml.cs` | Rename tray menu item text ("Follow Active Window"), add second separator |

## Out of Scope

- Settings window redesign (minimal impact, only used occasionally)
- Animation / transition effects
- Responsive tile count (fixed 3-column grid is sufficient)
