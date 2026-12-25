# AudioHub · 多设备音频汇聚

把 Android 手机、平板的声音通过 USB 或 Wi-Fi 汇聚到 Windows，再输出给 Inphic H9（2.4G 接收器）或其他默认音频设备。支持每台设备独立投音/投屏、独立音量、画质/音质设置，以及 WebView2 新界面。

> 当前版本：**1.8.0-beta**  
> 作者：**YakuYo**  
> 平台：Windows 10/11 x64 · .NET Framework 4.8 · WebView2 Runtime

> 下方截图为早期 WinForms 界面；当前版本默认使用 WebView2 新界面，新界面截图待补。

![设备与投音](docs/screenshots/card.png)

## 功能

- 自动发现 Android 手机 / 平板（USB、adb tcpip、无线调试配对、配对码/二维码）
- 每台设备独立「投音」/「投屏」开关
  - 投音：只转发声音，不显示画面
  - 投屏：画面 + 声音
- 每台设备独立音量（0–100%，WASAPI 按进程调节）
- 每台设备独立画质/音质：分辨率、帧率、码率、编码、音质档位、缓冲模式等
- WebView2 新界面（默认）：设备页、网络页、设置页、关于页；`--legacy` 可回退旧 WinForms 界面
- 连接历史：按设备记录名称、型号、地址、最后连接时间与次数，可直接连接/删除
- 网络页与多网络适配：双网卡/双 Wi-Fi、局域网模式与扫描、USB RNDIS 网络共享识别、同网段提示
- 标准 Android 无线调试：配对码、二维码截图导入（本地 jsQR 解码，不联网）
- 小窗 HUD：背景/整体透明度、主题色、详细/简略显示、固定后自动收起
- 浅色 / 深色 / 跟随系统
- 启动时显示开源声明与当前版本更新内容（`--no-notice` 可跳过）
- 启动时不自动打开投音；单实例；自动清理残留 scrcpy

## 运行方式

AudioHub 本身是一个 **C# 桌面外壳（WinForms + WebView2 界面）**，不直接采集或播放音频：

1. 首次运行把内置的 `scrcpy.zip` 解压到 `AudioHubData\tools\scrcpy-win64-v4.1`。
2. 用 `adb` 枚举设备（USB / TCP）。
3. 对每台要转发的设备启动一个 `scrcpy` 进程：
   - 投音：`scrcpy -s <serial> --no-video --no-control`
   - 投屏：`scrcpy -s <serial> --no-control --max-size=1280`
4. scrcpy 负责 ADB 传输、音视频解码和播放；声音进入 Windows 默认输出设备。
5. AudioHub 用 WASAPI 按 scrcpy 进程 ID 调每台设备的音量。
6. 配置与日志保存在 `AudioHubData\`（便携模式）。

所以它依赖的是 **外部进程 + 系统 API**，不是浏览器插件或 Python 包。

默认启动 WebView2 新界面；需要旧界面时可用 `--legacy` 或设置环境变量 `AUDIOHUB_LEGACY=1`。WebView2 初始化失败时会自动回退旧界面。

## 环境要求

- Windows 10/11 x64
- .NET Framework 4.8（Windows 10 1903+ / Windows 11 自带）
- WebView2 Runtime（Windows 11 自带；Windows 10 如未安装需先安装）
- 手机/平板开启开发者选项、USB 调试或无线调试
- 使用投屏/投音前，先在手机上允许 USB 调试授权

## 快速开始

1. 从 [GitHub Releases](https://github.com/YakuYo/AudioHub/releases) 下载安装包（`setup.exe`）或绿色版（`portable.zip`），或按下方[构建](#构建)自行编译；也可以直接双击 `AudioHub.exe`。
2. 首次运行会解压 scrcpy，等待 1–2 秒。
3. 用 USB 连接手机，或按「连接方式」选择 adb tcpip / 无线调试。
4. 点设备卡片上的「投音」或「投屏」。
5. 把 Windows 默认输出设为 Inphic H9 / 2.4G 接收器。

> 启动时所有通道默认关闭，不会自动出声。设备刚重启时卡片会显示“等待设备启动…”，等它自动开始即可。

## 依赖与开源组件

| 组件 | 版本 | 许可证 | 用途 |
|---|---|---|---|
| [scrcpy](https://github.com/Genymobile/scrcpy) | 4.1 | Apache-2.0 | 设备画面/音频转发、ADB 通道 |
| adb / Android platform-tools | 37.0.0 | Apache-2.0 / Android SDK 条款 | 设备枚举、连接、端口转发 |
| FFmpeg 库（avcodec/avformat/avutil/swresample） | 8.1.2 | LGPL-2.1-or-later（已验证非 GPL） | 音视频解码 |
| [SDL3](https://github.com/libsdl-org/SDL) | 3.4.12 | zlib | 音频/视频输出 |
| [libusb](https://github.com/libusb/libusb) | 1.0.30 | LGPL-2.1-or-later | USB 设备访问 |
| Microsoft Edge WebView2 SDK | 1.0.2365.46 | Microsoft WebView2 SDK 许可 | 新界面渲染（Core / WinForms / Loader DLL） |
| .NET Framework | 4.8 | Microsoft | 运行 AudioHub 本体 |

AudioHub 自身代码使用 **Apache License 2.0**。第三方组件的完整许可见 [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) 和 [licenses/](licenses/)。

> **审计结论**：没有 GPL/AGPL。FFmpeg 8.1.2 和 libusb 1.0.30 是 LGPL-2.1-or-later（弱 copyleft），以动态 DLL、未修改方式分发时，不要求 AudioHub 公开源码；需保留 LGPL 全文、版权和源码获取方式，并保证 DLL 可替换。scrcpy/adb 是 Apache-2.0，SDL3 是 zlib。

## 构建

源码在 `app\`，使用 .NET Framework 4.8 的 `csc`：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1 -Deploy
```

界面源码在 `ui\`；`build.ps1` 会从 `ui\host\lib` 取 WebView2 SDK，并把 `AudioHub.exe` 和 WebView2 DLL 输出到仓库根目录。需要正式签名时：

```powershell
# 公共 CA 证书（推荐）
.\app\build.ps1 -Deploy -Sign -Thumbprint <证书指纹>

# 自签名 YakuYo（仅本地开发/测试）
.\app\build.ps1 -Deploy -Sign -SelfSigned
```

签名参数见 `app/sign.ps1` 与 `app/build.ps1`。

安装器源码在 `installer/`（`Setup.cs` / `Uninstall.cs`）：安装包把发行文件以 `payload.zip` 嵌入，生成当前用户安装的 `AudioHub-x.y.z-beta-setup.exe`。

## 自签名说明

当前 release 可以使用 `CN=YakuYo` 的 **自签名证书**：

- 本机已信任该证书时，文件属性会显示发布者 `YakuYo`；
- **其他机器默认不信任**，仍会显示“发布者未知”，SmartScreen 仍可能拦截；
- 自签名不是公开分发的信任方案；想减少拦截需要 OV 代码签名证书，或上 Microsoft Store。

公钥证书在 [certs/YakuYo.cer](certs/YakuYo.cer)。**不要**随意把自签名根证书装到受信任根；只在你理解的机器上使用。

## 反馈与交流

- **Bug / 功能请求**：GitHub Issues（请用模板）
- **使用问题 / 讨论**：GitHub Discussions
- **QQ 群**：`457795236`（AudioHub 测试反馈群；进群先看群公告和 FAQ）
- **邮箱**：`2631887565@qq.com`（按 [反馈格式.md](反馈格式.md) 填写；崩溃请附导出日志）
- **安全问题**：不要公开贴 exploit，见 [SECURITY.md](SECURITY.md)

提交问题前请先看 [SUPPORT.md](SUPPORT.md)，并附上：

- 版本（关于页）、Windows 版本、设备型号/Android 版本、连接方式
- `AudioHubData\boot.log`
- `ADB-TEST.bat` 的输出
- `AudioHubData\error.log`（如果有）

> 日志里可能含设备序列号、内网 IP。发出来前请打码；**永远不要**上传 `%USERPROFILE%\.android\adbkey` 或 `adbkey.pub`。

## 隐私

- AudioHub 不收集遥测、不上传使用数据。
- 它通过本机 adb 与你的设备通信；无线调试/热点场景下请注意局域网安全。
- 配置、日志只在本机 `AudioHubData\`。

## 免责声明

本项目与 Genymobile（scrcpy）、Google（Android/adb）无隶属或背书关系。使用本软件即表示你理解：ADB 调试、无线连接和音频转发有各自的风险，作者不对设备损坏、数据丢失或听力损伤承担责任。请从官方 GitHub Releases 下载，并核对 SHA-256。

## License 与署名

AudioHub 自身代码使用 **Apache License 2.0**，见 [LICENSE](LICENSE)。

- ✅ 允许商业使用、修改、再分发、私有部署
- ✅ 衍生作品**不需要**开源
- ✅ 允许闭源分发，也允许收费
- ⚠️ 分发时必须保留 `LICENSE`、`NOTICE` 和版权声明；修改过的版本要说明改了什么
- ⚠️ 第三方组件（scrcpy/adb/FFmpeg/libusb/SDL3）的许可证仍然必须遵守，见 [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md)

`NOTICE` 里的 **AudioHub · Copyright 2026 YakuYo** 是作者署名。你分发原版或修改版时都要保留它；如果你愿意，也请在 README/关于页写一句：

```text
Based on AudioHub by YakuYo
https://github.com/YakuYo/AudioHub
```

**关于衍生作品开源**：我们非常希望 fork 和衍生作品也开源，但 **Apache-2.0 不强制**，这只是一项请求，不是许可证条件。若你愿意开源，欢迎在 README 里回链本项目。

> 说明：你可以在自己的衍生作品里为**你新增的代码**选择其他许可证，但必须保留 AudioHub 原有代码的 Apache-2.0 义务和 `NOTICE`。第三方项目的署名不能被你自己的许可证豁免；它们和“AudioHub 作者署名”是两套独立的义务。

更细的问答见 [LICENSE-FAQ.md](LICENSE-FAQ.md)，名称/logo 使用见 [TRADEMARK.md](TRADEMARK.md)。

## 文档

- [CHANGELOG.md](CHANGELOG.md)：完整变更记录
- [docs/dev/AudioHub-开发历程.md](docs/dev/AudioHub-开发历程.md)：叙述版开发历程
- [docs/dev/版本历史.md](docs/dev/版本历史.md)：历史版本索引
- [docs/dev/版本规划与命名规则.md](docs/dev/版本规划与命名规则.md)：版本命名与路线
- 旧版本的安装包（如已发布）放在 GitHub Releases，不放进仓库。

## 文档与第三方

文档：CC BY 4.0（除非另有说明）。  
第三方组件：各自许可证，见 [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md)。
