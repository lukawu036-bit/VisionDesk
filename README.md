# <img src="docs/VisionDesk.png" width="42" height="42" alt="" align="center"> VisionDesk

**Windows 11 x64 · v0.5.0 · English / 简体中文**

Scroll a document on the screen you face while you keep typing on the other one. In a game, glance at a guide on your second screen and tilt your head to turn the page. VisionDesk estimates head direction locally with a color webcam.

在右屏写作时，转头就能用滚轮翻阅左屏的资料。游戏时，面向副屏可提亮攻略卡，低头或抬头即可翻页。VisionDesk 使用彩色摄像头在本机估算头部朝向。

| Edition / 版本 | Windows x64 | Help / 使用说明 | Add a game / 接入游戏 |
| --- | --- | --- | --- |
| English | [Download ZIP](downloads/VisionDesk-win-x64-en-US.zip?raw=true) | [User guide](README.en.md) | [Guide API](guides-api.en.md) |
| 简体中文 | [下载 ZIP](downloads/VisionDesk-win-x64-zh-CN.zip?raw=true) | [使用指南](README.zh-CN.md) | [攻略接口](guides-api.md) |

[SHA-256 checksums / 文件校验值](downloads/SHA256SUMS.txt) · [Build and test / 构建与测试](DEVELOPMENT.md)

Extract the entire ZIP and launch **VisionDesk.exe**. The two editions share local settings, calibration and bookmarks. Exit one before starting the other. To use both screens, select Extend in Windows, arrange the displays side by side and calibrate in Work mode.

请完整解压后运行 **VisionDesk.exe**。两版共用本机设置、校准结果和攻略进度。切换语言前请先退出正在运行的版本。双屏功能需要在 Windows 中选择扩展模式，将两块屏幕左右排列，再到办公模式完成校准。

![VisionDesk dashboard in English](docs/dashboard-en-US.png)

<details>
<summary>查看简体中文控制台</summary>

![VisionDesk 简体中文控制台](docs/dashboard-zh-CN.png)

</details>

## Controls and privacy / 控制与隐私

- **Master starts off.** Eleven features have individual switches. You can read the 43 built-in guide pages for 13 games and general use without a camera by turning off gestures and other camera features.
- **VisionDesk never locks the PC.** A detected Windows remote session turns sensing off. Switch Master off manually before using third-party remote tools that share the local desktop.
- **Saving photos is optional and off by default.** The default limit is 100 MB. Storage alerts warn at 90% and at the limit. Saving then pauses until you free space or raise the limit. Existing photos stay on your device.
- **总开关每次启动时都关闭。** 11 项功能可分别开关。内置 13 款游戏攻略和一份通用指南，共 43 页。关闭体感和其他用到摄像头的功能后，可手动翻阅攻略。
- **VisionDesk 不会锁定电脑。** 检测到 Windows 远程会话时关闭感知。使用共享本地桌面的第三方远控工具前，请手动关闭总开关。
- **保存照片默认关闭。** 默认上限为 100 MB。容量提醒会在用到 90% 和达到上限时提示清理。空间不足时暂停保存，已有照片不会被自动删除。

## Updates / 版本更新

**0.5.0** adds **Douyin gestures** for the Windows desktop app. Swipe an open hand or a single finger up for the next video or down for the previous one. Start with [Try it](docs/swipe-en-US.png) to see the detected gesture without changing videos.

**0.5.0** 新增「抖音手势翻视频」。在抖音 Windows 电脑版前台播放时，张开手掌或伸出一根手指，上划看下一条，下划看上一条。可以先点[试手势](docs/swipe-zh-CN.png)练习，不会切换真实视频。

**0.4.0** adds [live calibration feedback](docs/calibration-en-US.png) and four page turn angles (6°, **8°** by default, 10° and 13°). The guide tolerates brief gaps in direction tracking during a nod. Closing the camera releases model resources and pending images.

**0.4.0** 新增[实时校准预览](docs/calibration-zh-CN.png)和四档翻页灵敏度（6°、默认 **8°**、10°、13°）。点头时短暂丢失朝向，攻略卡会保留刚才的状态。关闭摄像头后会释放模型和待处理的图像。

The two downloads contain the same executable. A single release command builds the app, checks both interfaces and guide catalogs, and verifies both archives. Updates are manual. Download the new ZIP and extract it into a fresh folder.

两个下载包共用同一份可执行文件。发布脚本会一起构建、测试和校验两版，并核对攻略页及游戏匹配规则。更新时请退出程序，将新版下载并解压到新目录。

See the [model notices](vendor/models/NOTICE.txt) and [AForge.NET notices](vendor/camera-bin/AForge-NOTICE.txt) for third-party sources and licenses. 第三方模型和组件的许可文件随两版一起提供。
