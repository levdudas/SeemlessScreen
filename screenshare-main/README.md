# Seamless Switcher for Microsoft Teams

Seamless Switcher is a Windows desktop application designed to solve a common problem in Microsoft Teams (and other video conferencing tools): **sharing multiple applications without constantly stopping and restarting your screen share.**

Instead of sharing your entire desktop (which risks exposing private notifications or messy backgrounds) or sharing a single app (which forces you to stop sharing when you need to show a different app), Seamless Switcher creates a single, persistent "Shared Surface" window. You share *this* window in Teams, and use the app to dynamically swap which application is mirrored inside it.

## Features

*   **Seamless Switching:** Swap the application being shared instantly. Teams participants see a smooth transition without the screen share dropping.
*   **Privacy First:** The control UI is completely invisible to the screen capture. You can drag the switcher right over the shared area, and your audience won't see it.
*   **Minimized Window Handling:** If you minimize the app you are currently sharing, the stream pauses and displays a clean "Paused / Minimized" placeholder instead of freezing on an old frame or breaking the capture.
*   **High Performance:** Built on WinUI 3 and the Windows Graphics Capture (WGC) API, ensuring hardware-accelerated, zero-copy rendering with minimal CPU/GPU overhead.
*   **Global Hotkeys:** Quickly bring up the switcher UI from anywhere using `Ctrl + Shift + S`.

## Prerequisites

*   **OS:** Windows 10 (Version 1809 or later) or Windows 11.
*   **.NET SDK:** .NET 9.0 SDK installed on your machine.
*   **Visual Studio:** Visual Studio 2022 (with the "Windows application development" workload) or VS Code with the C# Dev Kit.

## How to Build and Run

1.  **Clone the repository:**
    ```bash
    git clone https://github.com/yourusername/SeamlessSwitcher.git
    cd SeamlessSwitcher
    ```

2.  **Restore dependencies and build:**
    Open a terminal in the project directory and run:
    ```bash
    dotnet restore
    dotnet build -r win-x64
    ```

3.  **Run the application:**
    ```bash
    dotnet run -r win-x64
    ```

## How to Use

1.  **Start the App:** When you launch Seamless Switcher, two things will happen:
    *   A large, black, borderless window titled "Shared Surface" will appear.
    *   A small "Seamless Switcher" icon will appear in your Windows system tray (near the clock).

2.  **Share in Teams:**
    *   Open your Microsoft Teams meeting.
    *   Click the **Share** button.
    *   Choose **Window** (do *not* choose Screen/Desktop).
    *   Select the **Shared Surface** window.

3.  **Select an App to Mirror:**
    *   Press the global hotkey **`Ctrl + Shift + S`** OR right-click the system tray icon and select **Show Switcher**.
    *   A floating "Switcher" window will appear listing all your currently open applications.
    *   Click on the application you want to share.
    *   The "Shared Surface" window will instantly begin mirroring the app you selected.

4.  **Switching Apps:**
    *   Whenever you need to show a different application, simply press `Ctrl + Shift + S` again and pick the new app. The Teams share will update instantly without you needing to touch the Teams controls.

## Known Limitations

*   **Minimized Windows:** Windows cannot capture the contents of a minimized window. If you minimize the target application, the stream will pause and show a placeholder. Restore the window to resume the stream.
*   **DRM Content:** Applications displaying DRM-protected content (like Netflix in a browser) will appear black in the capture stream due to OS-level copyright protection.

## Architecture

This project uses:
*   **WinUI 3 (Windows App SDK):** For the modern UI and native integration with Windows APIs.
*   **Windows Graphics Capture (WGC):** For high-performance, individual window capture.
*   **Win2D:** For rendering the captured DirectX frames into the UI swap chain.
*   **H.NotifyIcon:** For the system tray implementation.