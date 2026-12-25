# 支持与反馈

## 先看这里

1. 确认版本：AudioHub「关于」页 / exe 属性。
2. 确认 Windows 10/11 x64、.NET Framework 4.8。
3. 用 `ADB-TEST.bat` 看 adb 是否能列出设备。
4. 看 `AudioHubData\boot.log` 和 `AudioHubData\error.log`。

## 反馈渠道

- **Bug / 功能请求**：GitHub Issues（请使用模板）
- **使用问题 / 玩法 / 设备兼容**：GitHub Discussions
- **QQ 群**：`457795236`（AudioHub 测试反馈群；进群先看公告；群文件会放最新 release）
- **邮箱**：`2631887565@qq.com`（点击复制后按反馈格式填写）
- **安全漏洞**：不要公开贴，见 [SECURITY.md](SECURITY.md)

> 维护者是个人，回复是尽力而为，不承诺 SLA。

## 崩溃 / 报错反馈

**不要拍屏或截屏错误页面。**

1. 在错误窗口点「导出崩溃日志」。
2. 把 `AudioHubData\crash\*.zip` 发到 GitHub Issues / QQ 群 / 邮箱。
3. 按 [反馈格式.md](反馈格式.md) 填写版本、Windows、设备、连接方式、复现步骤、期望/实际。

崩溃日志会自动脱敏 IP、设备序列号、用户名；不包含 `config.json`，也不会截屏。

## 提交问题时请附上

- AudioHub 版本（例如 1.8.0-beta）
- Windows 版本（`winver`）
- 手机/平板型号、Android 版本
- 连接方式：自动 / USB / adb tcpip / 无线调试配对 / 手动 IP
- 复现步骤、期望结果、实际结果
- `AudioHubData\boot.log` 最后 30 行
- `ADB-TEST.bat` 的完整输出
- `AudioHubData\error.log`（如果有）
- 崩溃/报错：`AudioHubData\crash\*.zip`
- 普通界面截图或录屏（可选；错误页不要截图）

## 隐私提醒

日志/截图里可能出现：

- 设备序列号（如 `FY...`）
- 内网 IP（`192.168.x.x`）
- Wi-Fi 名称
- Windows 用户名

请先打码再发。**绝对不要**上传：

- `%USERPROFILE%\.android\adbkey`
- `%USERPROFILE%\.android\adbkey.pub`
- 任何 `*.pfx` / 证书私钥 / 密码

## 常见问题

**没有声音**
先看卡片是否“投音中 · 音频流转”、速度是否不是 `—`；再检查手机媒体音量、Windows 输出设备是否选到 H9。

**一启动就没声音 / 冒出旧 scrcpy 窗口**
0.4.1 已修复：启动不自动开投音、单实例、清理残留 scrcpy、设备启动完成前不拉流。升级后重试。

**SmartScreen 提示发布者未知**
自签名版本在其他机器上不会被信任；点“更多信息 → 仍要运行”。公开分发建议 OV 证书或 Microsoft Store，见 [README 的自签名说明](README.md#自签名说明)。
