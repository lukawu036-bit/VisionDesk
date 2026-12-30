# VisionDesk 0.5.0 development and packaging

[English user guide](README.en.md) · [简体中文使用指南](README.zh-CN.md) · [Guide integration](guides-api.en.md) · [攻略接入指南](guides-api.md)

## Build and test

VisionDesk is a C# 5 WinForms application for Windows x64. The verified environment is Windows 11 x64, .NET Framework 4.8 and the system ONNX Runtime with OrtApi v12. Run PowerShell 7 from the repository root. The scripts invoke the 64-bit .NET Framework C# compiler and use the libraries and models in `vendor`. Close previous builds before replacing their files.

```powershell
.\build.ps1
.\test.ps1
.\tests\GuideParity.ps1
pwsh -File .\release.ps1
```

- `build.ps1` builds the native executable and checks the desktop controls and off-screen layouts. The Chinese and English output folders are `dist/VisionDesk` and `dist/VisionDesk-en-US`.
- `test.ps1` includes the build and exercises camera filtering, presence tracking, calibration, highlights, photo limits, settings, simulated OBS, wheel handling and guides. Face inference tests are skipped when their local sample is missing. `tests/camera.ps1 -Enumerate` is an optional, read-only device inventory.
- `tests/GuideParity.ps1` checks the paired catalogs in `guides` and `guides-en`. Keep IDs, process aliases, page counts and order aligned. The stricter starter-guide checks do not apply to user-authored JSON.
- `release.ps1` creates `VisionDesk-win-x64-zh-CN.zip`, `VisionDesk-win-x64-en-US.zip` and `SHA256SUMS.txt` in [downloads](https://github.com/lukawu036-bit/VisionDesk/tree/main/downloads). Each archive must extract to one `VisionDesk` folder. Keep both versions of the manual and integration guide in source. Ship the matching files as `README.md` and `guides-api.md`, with links that resolve inside the extracted folder.

## Optional offline benchmarks

Supply your own permitted, local portrait as `tests/FaceSample.jpg` before running these commands. Use one clearly visible, front-facing face with good lighting. A sample used for testing must stay outside commits and release archives. No sample is required to build the app.

```powershell
.\tests\SessionBench.ps1
.\tests\Benchmark.ps1
.\tests\AssistBench.ps1 -Seconds 9
```

| Script | Measurement |
| --- | --- |
| `SessionBench.ps1` | Drives the in-memory host with simulated 640×360 RGB24 input at 15 fps. Checks the off, presence-only and posture modes and the shutdown path. |
| `Benchmark.ps1` | Runs the detector and landmark models at fixed sampling rates. Reports mean and 95th-percentile latency, process CPU usage, working set and private bytes. |
| `AssistBench.ps1` | Compares posture, scroll direction, steady reading and synthetic head gestures in fresh processes with four detailed analyses per second. A nine-second run offers 135 input frames and performs 36 inferences after warmup. It draws page changes off screen without installing a system hook or contacting another app. |

These workloads reuse a still image. They exclude real camera capture, driver conversion, gameplay, OBS recording and physical wheel events. Process CPU usage is normalized across logical processors. Short runs have timer and scheduling noise. Compare repeated measurements with matching workloads and report the sample rate and test duration.

## Maintenance

- Keep feature keys in `Settings.cs` stable and new optional features off by default. Preserve existing preferences and migrate the schema version when necessary. Master, the OBS password and live sensor state stay out of the settings file.
- `Host.cs` owns mode changes, resource lifetimes and session checks. Exercise each individual switch, the master switch and remote-session shutdown. Absence only pauses the timer. Do not add system locking, sleep, muting, network changes or automatic window actions to that path.
- Put both interface labels in `L.T(zh, en)`. `Language.cs` reads `language.txt` once at startup. The packages share one binary and use `zh-CN` or `en-US`. The selected package supplies the matching `guides` folder. Both editions share the current Windows account's local data. Run only one edition at a time.
- `Dashboard.cs`, `GuidePanel.cs`, `Menus.cs` and `Paint.cs` handle interaction and layout. Check both languages and keyboard navigation. The dashboard fits eleven switches. Its final row has independent hit targets for practice and the gesture switch.
- `Douyin.cs` owns gesture sessions. Window changes, leaving Work mode or turning off the feature invalidate pending observations. `DouyinWindow.cs` checks the active desktop client, local session, window ownership and target coordinates before posting one signed wheel event. There is no global input fallback. `SwipePreview.cs` only visualizes numeric observations.
- `Palm.cs` and `HandTracker.cs` use the two OpenCV Zoo models on demand. The worker samples hands separately from face tracking. `SwipeMotion.cs` requires a settled hand, a consistent pose and a vertical swipe, then applies an 850 ms cooldown. Run the synthetic gesture tests and both language layouts before each release. Live video checks need a local user and are excluded from CI.
- `Camera.cs` uses visible-light cameras. `Sensing.cs` keeps one pending delivery. Near a page turn it samples more frequently for up to 480 ms. A sustained tilt cannot extend this burst. `Face.cs` releases the mesh after five seconds without a face. `Net.cs` writes directly to a reused tensor and holds one Windows loader reference to the system runtime per session. Release the session and its native buffers before releasing that reference. Keep frames out of logs.
- `ResourceTests.cs` exercises pending image disposal with synthetic frames and a simulated UI queue. On hosts with the system ONNX Runtime it also checks load failures, repeated model lifecycles, overlapping inference sessions and shutdown from a worker thread.
- `PhotoStore.cs` saves only with permission. The photo quota applies even if warnings are disabled. `Replay.cs` talks only to local OBS on port 4455. Keep credentials in memory.
- `WheelRouter.cs` routes real vertical wheel events only between supported office windows on opposite monitors. It starts its callback on demand. Invalidate stale directions immediately, release the hook when routing ends and leave pointer position and focus untouched.
- `Calibration.cs` keeps three fresh numeric poses and commits their median only when steady and sufficiently separated from the other display. The preview uses the saved pitch for the current screen. A user can try an angle in Work mode without turning a guide page.
- `Assistants.cs` manages game selection and guide pages. `GuideWindow.cs` keeps the game in focus. `GuideMotion.cs` checks raw head direction alongside the filtered target. It allows up to 620 ms of uncertain direction after a confirmed look. A turn still needs two compatible readings at least 220 ms apart, followed by a cooldown and a return to neutral before another turn. Tests cover sampling at 4 and 7 Hz, missing faces, direction changes and all four thresholds.
- `GuideUpdates.cs` watches only while a guide is displayed. Add written content through JSON. Compile a new `IGameGuideProvider` into the application only when a different source is needed.

## Release review

Run `pwsh -File .\release.ps1` after changing the program, guides, models, packaging scripts or manuals. Commit both ZIPs, `SHA256SUMS.txt`, `BUILD.sha256` and the matching sources together. Before rebuilding, `tests/ReleaseParity.ps1` checks that the two downloads use one executable, have the correct languages and match the inputs recorded by the release script. The read-only GitHub Actions workflow runs this check, builds both editions on Windows and stores the fresh pair together as a CI artifact. It does not change the files on the main branch.

Keep the unmodified ONNX files and their notices under `vendor/models`. Keep the AForge.NET DLLs replaceable and ship their notices, source location and GPL/LGPL texts from `vendor/camera-bin`. Check the source link in `AForge-NOTICE.txt` when packaging. Exclude dependency caches, development executables, debug output, test portraits, local settings, private custom guides and photos from both ZIPs. Include the built-in game guides and the two language-specific Markdown documents in each ZIP. Check the extracted tree, the language setting and archive digests before publishing.

## 中文维护速查

使用 PowerShell 7 在项目根目录运行上述脚本。简体中文输出位于 `dist/VisionDesk`，英文输出位于 `dist/VisionDesk-en-US`。两个语言包共用同一程序和本地用户数据。启动时读取 `language.txt`，界面文案使用 `L.T(zh, en)`，内置攻略分别来自 `guides` 和 `guides-en`。发布时两份 ZIP 内的使用指南统一命名为 `README.md`，攻略接入指南统一命名为 `guides-api.md`。

普通构建无需人像。可选模型测试和性能测试需自备获准使用的 `tests/FaceSample.jpg`。不要提交人像、偏好、个人照片、开发缓存或测试程序。性能测试使用静态图片模拟输入，不包含真实摄像头驱动、实际游戏负载或真实滚轮操作。

新增功能应验证独立开关、总开关和远程会话三条停止路径。离座仅暂停计时。发布时运行 `pwsh -File .\release.ps1`，把两份压缩包、`downloads/SHA256SUMS.txt`、`downloads/BUILD.sha256` 和对应源码放在同一提交。GitHub Actions 会先检查两版程序是否一致、下载包是否与构建时的源码匹配，再重新构建并一并留存，不会自动改写主分支。
