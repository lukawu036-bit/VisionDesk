# VisionDesk 0.5.0 user guide

VisionDesk uses a color webcam to estimate when you're at your desk and which screen you're facing. Scroll a reference document while typing on another screen, turn a game guide page with a nod, or just track time at your desk. **The master switch is off every time you start the app. Stepping away pauses the timer. VisionDesk never locks your PC.**

## Download, run and update

VisionDesk has been verified only on **Windows 11 x64** with .NET Framework 4.8 and the system ONNX Runtime supporting OrtApi v12. Camera features require an RGB webcam. You can use them without Windows Hello or an infrared camera. Dual-screen features need two monitors arranged side by side in Windows **Extend** mode.

1. In the project's [downloads folder](https://github.com/lukawu036-bit/VisionDesk/tree/main/downloads), choose `VisionDesk-win-x64-en-US.zip` for English or `VisionDesk-win-x64-zh-CN.zip` for Simplified Chinese. Download and extract the entire archive, open the `VisionDesk` folder and double-click `VisionDesk.exe`. No installer or administrator privileges are required. To create a desktop shortcut, right-click `VisionDesk.exe` and choose **Show more options > Send to > Desktop (create shortcut)**.
2. Keep the DLLs, `models`, `guides` and `language.txt` beside the executable. At startup, VisionDesk reads `en-US` or `zh-CN` from `language.txt`. Each ZIP includes guides in its own language. To switch languages, exit VisionDesk and open the other extracted package.
3. Both editions share settings, calibration, photos, highlights and custom guides under `%LOCALAPPDATA%\VisionDesk`. **Run only one edition at a time.** Custom guides keep their original language.
4. Updates are manual. Exit the old version from the system tray, download the new ZIP, extract it into a fresh folder and start the new executable. The app picks up your existing data. To check the English download, run `Get-FileHash .\VisionDesk-win-x64-en-US.zip -Algorithm SHA256` in PowerShell from your download folder and compare the result with its entry in `SHA256SUMS.txt`.

## First run

- On the **Dashboard**, choose your features, then turn on **Master** at the top right. Only **Desk timer**, **Auto mode** and **Storage alerts** are selected on a fresh profile. **Save photos** and **Douyin gestures** start off.
- Select **Work**, **Gaming** or **Meeting** at the top right. Choosing a mode manually disables automatic switching. Auto mode uses the foreground application and full-screen state, so it can misclassify a window. If you switch between documents during a call, select Meeting manually to free the camera for your meeting app.
- Minimize to the system tray. Double-click the tray icon to restore the dashboard. Right-click for the master switch and the exit command. Closing the main window exits VisionDesk. Use Tab to move between buttons, Space or Enter to select and Esc to return to the dashboard.

### Remote access

VisionDesk leaves your power, sleep, audio, network and Remote Desktop settings alone. Existing Windows sleep and lock policies still apply. VisionDesk switches Master off when it detects a Windows remote session, a disconnected console or a locked session. Turn it back on manually when you return.

Some third-party remote control tools share the local console. Windows may report those connections as local. **Turn Master off before using these tools.**

## Douyin gestures

1. Choose **Automatic** or **Work** on the dashboard. Enable **Douyin gestures** and **Master**. A single screen and a color webcam are enough. Screen calibration is optional.
2. Select **Try it**. Show one open hand or raise one finger. Keep the whole hand in view and hold still until the indicator says you are ready. Move vertically about a hand's length over half a second. **Swipe up for the next video and down for the previous one.** With one finger raised, VisionDesk tracks the fingertip. Lower your hand or return to the starting position and pause before repeating.
3. Close practice and bring the video feed in the Douyin Windows app to the foreground. While the practice window is open, gestures only update the preview. Switching apps, choosing Gaming or Meeting manually, or turning off either switch pauses video control.

This feature targets the Douyin desktop app (`douyin.exe`) only. Browser tabs are excluded. Each recognized swipe sends one wheel event to the video area. Keep the player visible and close comments, search panels and overlays. The effect of a wheel event depends on the current page layout. VisionDesk leaves the pointer and focus in place and pauses Smart scrolling during gesture control.

Gesture processing is local and saves no images. Without a hand in view, only the palm detector runs for this feature. After about three seconds without a hand, the landmark model is released. Leaving Douyin and practice releases the gesture models. Other enabled features may still use the webcam.

## Work across two screens

### Calibrate left and right

Turn on Master and choose Work. Enable **Smart scrolling**, **Move pointer** or **Game guides** with guide gestures. In **Calibration**, select **Set left**. During the three-second countdown, turn to face the center of the left screen and hold your head level until the reading is saved. Repeat with **Set right**.

VisionDesk takes the median of three consecutive steady readings. It waits up to about three more seconds if you are still moving. If the readings remain unsteady or the two directions differ by less than 6°, your previous value stays in place. Recalibrate after moving your chair, camera or displays.

Check the detected screen in **Live preview**, then tilt your head up or down. The meter shows your angle relative to neutral and the page turn threshold. You can practice here without turning any guide pages.

### Scroll the other screen

1. Turn on **Smart scrolling**. For example, type in Word on the right and leave the pointer inside that active window.
2. Place a PDF reader or browser over the center of the left monitor. Maximizing the window helps.
3. Turn toward the left screen, hold briefly and use your mouse wheel. The document scrolls while the pointer and keyboard focus stay in Word. Turn back to resume normal scrolling.

Smart scrolling works independently of Move pointer. Both windows must be compatible. Examples include Word, Excel, WPS, Edge, Chrome, Firefox, Acrobat, SumatraPDF and Foxit Reader. VisionDesk routes only physical vertical wheel events. It waits for a stable direction for at least 300 ms, and a direction expires after 700 ms without a valid sample. Routing stops during a drag, while a modifier key is down, in Gaming or Meeting mode, and during detected remote sessions.

The destination app must handle background wheel messages. Elevated windows, readers embedded in another process and some web pages may ignore them. Try a maximized browser or PDF reader running with normal permissions. Windows can accept a message even if the app ignores it. Disable Smart scrolling to restore normal wheel handling.

### Other desk features

| Feature | How it works |
| --- | --- |
| Desk timer | Counts time when a face is present. Pauses while you're away, in Meeting mode or with Master off. Restarts from zero when you relaunch the app. |
| Move pointer | After calibration, turn toward a monitor in Work mode and press **Ctrl + Alt + J** to move the pointer to its center. Only the shortcut moves the pointer. It never clicks or switches windows. |
| Posture alerts | Enable in Work mode. Sit upright, relax your face and select **Set usual posture** in Calibration. Leaning in or looking down for 20 seconds triggers a reminder. Reminders are at least three minutes apart. |

## Game guides

1. Turn on Master and **Game guides**. When Auto mode recognizes a game, the guide appears on the opposite screen. You can also choose Gaming manually and select a title in **Game guides**. **General Tips** is the fallback for an unmatched game.
2. Use the card buttons or roll the wheel over the card to turn pages. VisionDesk remembers the page for each game. Closing the card disables Game guides. Selecting **Open link** launches your default browser, which may take focus.
3. For hands-free reading, calibrate both screens in Work mode, return to Gaming and turn on **Guide gestures**. Face the center of the guide with your head level. Wait for the card to brighten and show the tilt instructions. Tilt down for about half a second for the next page or up for the previous one. Each gesture turns one page. Level your head before the next turn. The guide tolerates a brief loss of direction. It cannot turn a page while your face is missing. Looking back at your game dims the card. The display brightness stays unchanged.
   - **Page turn sensitivity** in **Game guides** applies to both directions. Start at **8°**. Try **6°** if a comfortable nod falls short, or **10°** or **13°** if the guide turns pages while you read.
4. Turn off Guide gestures to read with buttons and the wheel alone. Manual reading needs no camera, although other active features such as Desk timer or Game highlights can still use it.

The package includes 43 pages across General Tips and 13 games. These cover Stardew Valley, Assetto Corsa, F1 24, Cyberpunk 2077, Clair Obscur: Expedition 33, Red Dead Redemption 2, Counter-Strike 2, Apex Legends, Aimlabs, Ready or Not, Split Fiction, 007 First Light and Phantom Blade Zero.

Guide matching uses the foreground executable name. VisionDesk does not inspect game memory, saves, quests or screen images. Local tools can supply custom JSON using the [guide integration instructions](guides-api.en.md). The app watches for updates while the card is open. Select **Reload** in Game guides to refresh manually.

## Highlights, replays and photos

- **Game highlights** marks a wide smile or open mouth in Gaming mode. It may miss reactions or mark ordinary expressions. Markers are at least 25 seconds apart and the latest 100 are kept. By default, a marker records the time and trigger. Photos and replays are separate options.
- **OBS replay** requires the WebSocket server and replay buffer in OBS. Enable both and manually start the replay buffer in OBS. Turn on Game highlights and OBS replay in VisionDesk, then use **Set OBS password** and **Check replay buffer** under **Highlights**. On a marker, VisionDesk asks OBS at `127.0.0.1:4455` to save its current buffer. OBS controls what is captured, the clip length and the output folder. VisionDesk never starts recording or starts the buffer.
- **Save photos** enables **Take photo** under **Photos**. If Game highlights is also on, VisionDesk tries to save one webcam photo for each marker. When manual photos are the only camera feature, the camera opens for the shot and is released afterward.
- **Storage alerts** warns at 90% of the photo limit and again when the limit is reached or the next photo won't fit. Saving then pauses. Disabling alerts leaves the limit in place. Under **Photos**, choose **Edit limit** to set an integer from 1 to 102400 MB. The default is 100 MB.

## Local data and troubleshooting

| Path | Contents |
| --- | --- |
| `%LOCALAPPDATA%\VisionDesk\preferences.json` | Feature preferences, camera selection, calibration, guide page positions and highlights. The OBS password stays in memory and is cleared when Master is switched off. |
| `%LOCALAPPDATA%\VisionDesk\Photos` | JPEG photos. The limit counts image files directly inside this folder, excluding subfolders and OBS clips. One MB equals 1,048,576 bytes here. |
| `%LOCALAPPDATA%\VisionDesk\Guides` | Custom guides. A matching guide ID overrides the built-in guide. |

In **Photos**, select **Open folder**, move or delete unwanted photos yourself, then select **Refresh**. VisionDesk periodically checks usage when relevant features are active. It never deletes or overwrites photos automatically.

Camera analysis runs locally. VisionDesk never uploads camera frames. It writes a photo to disk only when **Save photos** is enabled. Head direction and relative distance are estimates. The app does not verify identity or track exact gaze.

**Efficiency mode** is on by default. It analyzes about two frames per second for presence alone and four for pose or expressions. When you start a page turn, sampling speeds up for less than half a second. After about five seconds without a face, VisionDesk releases the detailed face model and samples about once per second. The dashboard shows the app's working set and CPU use as a share of total system capacity.

When you switch off Master or the last feature that needs the camera, VisionDesk stops capture in the background and releases the inference models and pending images. An open window and system components still use some memory.

If no frames arrive, check Windows camera access for desktop apps, close other apps using the webcam exclusively and select a color camera under **Settings**. Switching cameras turns Master off and resets calibration. Turn Master back on and recalibrate.

## Components

VisionDesk uses [MediaPipe BlazeFace and Face Mesh ONNX exports](https://github.com/yakhyo/mediapipe-face-mesh-onnx), [AForge.NET 2.2.5](https://github.com/andrewkirillov/AForge.NET) and the system ONNX Runtime. See `models/NOTICE.txt`, `models/LICENSE.txt`, `AForge-NOTICE.txt` and the accompanying GPL and LGPL texts in the release for attribution and license details.
