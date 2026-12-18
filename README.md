# ⚡ VoltCode ModMatrix

Always-on-top WPF modifier and utility matrix for Windows featuring latched Ctrl/Shift/Alt/Win keys, a dynamic on-the-fly Action button (shortcuts or Unicode text insertion), hold-to-repeat edit and navigation strips, multi-monitor support, and a customizable glass UI.

## Key Features

* **Modifier Latching & Hold Lock Override**
  * Toggle `CONTROL KEY`, `SHIFT KEY`, `ALTERNATE KEY`, and `WINDOWS KEY` without stealing focus (`WS_EX_NOACTIVATE`).
  * Supports OSK-style auto-unlatching after a keypress (default) or persistent **HOLD LOCK OVERRIDE** so modifiers stay down until manually clicked again.
  * Software-armed `WINDOWS KEY` intercepts the next keypress via a low-level keyboard hook (`WH_KEYBOARD_LL`) so Windows never gets stuck with a held Win key.
* **Dynamic On-the-Fly Action Button**
  * Click the **✎** icon to open the **CONFIGURE ACTION & KEYSTROKE COMMAND** drawer directly in the app.
  * Customize the **LABEL**, capture a **SHORTCUT** (with a dedicated **Clear** button), or enter an **INSERT TEXT** string.
  * Mutual exclusivity ensures that when **INSERT TEXT** is filled, pressing the button types the string via Unicode `SendInput` (preserving your clipboard) without firing the shortcut.
  * Settings persist automatically to `%AppData%\VoltModMatrix\config.json`.
* **Quick Edit, Utility & Navigation Strips**
  * **Row 4 (Quick Edit):** `SELECT ALL`, `PRINT SCREEN` (auto-hides window during capture), `CUT`, `COPY`, `PASTE`, `ENTER` (hold-to-repeat), `PASTE PLAIN` (`Ctrl+Shift+V`).
  * **Row 5 (Utility):** `UNDO`, `REDO`, `SAVE`, `DELETE` (hold-to-repeat), `BACKSPACE` (hold-to-repeat), `HOME`, `END`.
  * **Row 6 (Navigation):** `DESELECT ALL`, `START`, `SAVE ALL` (`Ctrl+Shift+S`), `PAGE UP` (hold-to-repeat), `PAGE DOWN` (hold-to-repeat), `SPACE` (hold-to-repeat), `ESCAPE`.
* **Multi-Monitor, Docking & Glass UI**
  * **ANCHOR** presets: Snap Top-Left, Top-Right, Bottom-Left, Bottom-Right, Vertical Strip, Horizontal Bar, Float, and **Centre**.
  * **Next Display** button cycles the window across connected monitors (auto-disables on single-monitor setups).
  * **Duplicate** launches an additional instance on the next unoccupied display.
  * **OPACITY** slider (50% minimum to 100% maximum; starts at 100%).
  * Three bottom-perimeter resize grips (Lower-Left, Lower-Center, Lower-Right) with minimum bounds (`260 × 320`) so buttons remain accessible.
  * Optional audio confirmation (**SOUND EFFECTS**) and **ALWAYS ON TOP** toggle.

## Requirements

* Windows 10 / 11
* .NET Desktop Runtime (matching the project target framework in `VoltCodeModMatrix.csproj`)

## Building from Source

1. Clone the repository:
   ```bash
   git clone [https://github.com/tsaggu/VoltCodeModMatrix.git](https://github.com/tsaggu/VoltCodeModMatrix.git)
