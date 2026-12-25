# 第三方组件与许可证

AudioHub 自身代码使用 **Apache License 2.0**。发布二进制或源码时，请保留本文件、`NOTICE`、`LICENSE` 以及 `licenses/` 下的许可证文本。

## 审计结论

- **没有 GPL / AGPL / SSPL 等强 copyleft 组件。**
- scrcpy、adb、scrcpy-server、SDL3、zlib 都是宽松许可证，不要求 AudioHub 开源。
- **FFmpeg 和 libusb 是 LGPL-2.1-or-later**：属于弱 copyleft。只要以**动态 DLL、未修改、可替换**的方式分发，并附 LGPL 许可证和对应源码获取方式，就**不要求 AudioHub 公开源码**。
- 如果静态链接 FFmpeg/libusb，或修改了它们，义务会升级；本项目没有这样做。

## 组件清单

| 组件 | 随附版本 | 许可证 | 用途 | 上游 |
|---|---|---|---|---|
| scrcpy | 4.1 | Apache-2.0 | 设备音视频转发、ADB 通道 | https://github.com/Genymobile/scrcpy |
| scrcpy-server | 4.1 | Apache-2.0 | 运行在 Android 端的采集服务 | 同上 |
| adb / Android platform-tools | 37.0.0 | Apache-2.0；同时受 Android SDK 条款约束 | USB/TCP 设备枚举、端口转发 | https://developer.android.com/tools/releases/platform-tools |
| FFmpeg（avcodec 62 / avformat 62 / avutil 60 / swresample 6） | **8.1.2** | **LGPL-2.1-or-later** | 音视频解码 | https://ffmpeg.org |
| SDL3 | **3.4.12** | zlib | 音频/视频输出 | https://github.com/libsdl-org/SDL |
| libusb | **1.0.30** | LGPL-2.1-or-later | USB 设备访问 | https://github.com/libusb/libusb |
| Microsoft Edge WebView2 SDK | **1.0.2365.46** | Microsoft WebView2 SDK 许可（BSD 风格） | 新版界面宿主（Core / WinForms / Loader DLL） | https://learn.microsoft.com/microsoft-edge/webview2/ |
| jsQR | **1.4.0** | MIT | Web 界面二维码图片解码 | https://github.com/cozmo/jsQR |
| .NET Framework | 4.8 | Microsoft 运行时条款 | AudioHub 运行环境 | https://dotnet.microsoft.com |

## 许可证证据（本机随包二进制）

- `avcodec-62.dll` 内嵌字符串：`libavcodec license: LGPL version 2.1 or later`，`FFmpeg version 8.1.2`；构建参数中没有 `--enable-gpl`。
- scrcpy 包内 `LICENSE.txt` 为 Apache License 2.0。
- `libusb-1.0.dll` 版权字段：`GNU LGPL v2.1 or later`，版本 1.0.30。
- `SDL3.dll` 版本 3.4.12，SDL 使用 zlib 许可证。
- `adb.exe` 由 Google LLC 签名，版本 37.0.0，AOSP adb 为 Apache-2.0。

## 分发时的义务

### Apache-2.0（AudioHub、scrcpy、adb）

- 保留 `LICENSE` 与版权/归属声明。
- 如果你修改了 scrcpy 或 adb 的源码，必须说明修改并保留原许可证。
- 不要用 Genymobile / Google 的名义暗示官方背书。
- AudioHub 自身代码同样以 Apache-2.0 发布；派生作品需保留 `NOTICE`（如有）。

### LGPL-2.1（FFmpeg、libusb）

- 以**动态链接**方式随 scrcpy 分发 DLL，保持 DLL 可被用户替换。
- 随包提供 LGPL-2.1 全文、版权声明和**对应源码获取方式**（链接到 scrcpy 的构建脚本、FFmpeg/libusb 源码标签，并附 `licenses/SOURCE-OFFER.txt` 书面要约）。
- 如果修改了 FFmpeg/libusb，必须公开修改后的库源码。
- 不要把 FFmpeg/libusb 静态编译进自己的 exe，除非按 LGPL 要求提供可重链接的目标文件。
- 已确认本次 FFmpeg 8.1.2 是 LGPL 构建（非 GPL）；如果未来替换为 GPL 构建，整个分发需满足 GPL。

### zlib（SDL3）

- 保留 zlib 许可证与“不得声称是原始作者”的声明。
- 允许商业使用、修改和再分发。

### adb / Android SDK

- adb 源码为 Apache-2.0；platform-tools 二进制同时受 Android SDK 条款约束。
- 保留 Google 的版权/NOTICE，不要单独把 adb 当作自己的作品发布。
- 如果只分发 scrcpy 官方包中的 adb，按 scrcpy/Android 上游声明处理。

### .NET Framework

- AudioHub 不打包 .NET Framework；要求用户系统已安装 4.8。
- 如果未来做自包含发布，需遵守 Microsoft 的可再分发条款。

### Microsoft Edge WebView2 SDK

- 随包携带 `Microsoft.Web.WebView2.Core.dll`、`Microsoft.Web.WebView2.WinForms.dll`、`WebView2Loader.dll`。
- 保留 `licenses/WebView2-LICENSE.txt` 与 `licenses/WebView2-NOTICE.txt`。
- WebView2 Runtime 由用户系统提供，不随包分发；缺少运行时新版界面会提示并回退旧界面。

### jsQR

- `ui/jsqr.js` 为 jsQR 1.4.0，MIT 许可。
- 保留 `licenses/jsQR-LICENSE.txt` 与 `ui/jsqr.LICENSE.txt`。

## 发布前检查

- [ ] `LICENSE`（Apache-2.0）在仓库根目录
- [ ] `NOTICE` 包含 AudioHub 与第三方归属
- [ ] `licenses/Apache-2.0.txt`
- [ ] `licenses/LGPL-2.1.txt`（从 GNU 官方页面下载全文；仓库中的占位说明不能替代）
- [ ] `licenses/zlib.txt`
- [ ] `licenses/WebView2-LICENSE.txt`、`licenses/WebView2-NOTICE.txt`、`licenses/jsQR-LICENSE.txt`
- [ ] FFmpeg/libusb 的源码版本与获取链接写清楚
- [ ] release zip 中包含 `licenses/`、`NOTICE`、`README.md`
- [ ] 不包含 `AudioHubData\config.json`、日志、设备序列号、`%USERPROFILE%\.android\adbkey`
- [ ] 不包含任何 `*.pfx` / 私钥 / 证书密码

> 本文件是工程说明，不构成法律意见；正式公开发布前建议让熟悉开源合规的人复核 FFmpeg 的具体构建许可证。
