# 安全策略

## 支持版本

| 版本 | 支持 |
|---|---|
| 1.8.x | ✅ |
| ≤ 1.7.x | ❌（请升级） |

## 报告安全问题

请不要在公开 Issue 里贴可被利用的细节。通过以下方式私下联系：

- 邮箱：`2631887565@qq.com`
- 或 GitHub Security Advisories（仓库 Security 标签页）

请说明：影响版本、复现步骤、影响范围、是否已有公开利用。收到后会尽快确认；修复前请不要公开。

## 软件的攻击面

AudioHub 是一个本机 Windows 桌面外壳（WinForms + WebView2 界面），主要通过 `adb`/`scrcpy` 与设备通信：

- **ADB**：USB 调试或无线调试；无线场景下 5555 端口可能在局域网暴露。
- **scrcpy**：从电脑向设备推送 server 并建立音视频通道。
- **WebView2**：界面由本机 WebView2 Runtime 渲染本地页面；二维码解码使用本地 jsQR，不联网加载远程页面。
- **自签名证书**：`YakuYo` 是自签名，不是公共 CA；不要把它加入受信任根除非你完全理解风险。
- **日志**：`AudioHubData\boot.log` 可能含设备序列号/内网 IP；分享前打码。

## 建议

- 优先 USB 或手机热点，不要把 5555 暴露到公网。
- 只从官方 GitHub Releases 下载，并核对 SHA-256。
- 不要把 `%USERPROFILE%\.android\adbkey` 发给任何人。
- 发现可疑 release/群文件，先在仓库 Issue 确认。
