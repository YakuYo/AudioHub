# 贡献指南

感谢你愿意改进 AudioHub。这是一个个人维护的 Windows 小工具，提交前请先开 Issue 讨论较大改动。

## 环境

- Windows 10/11 x64
- .NET Framework 4.8
- `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`
- PowerShell 5.1（构建/签名脚本）

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1
```

- 不带 `-Deploy`：生成 `AudioHub_new.exe`（给 `应用更新.bat`）
- 带 `-Deploy`：直接生成 `AudioHub.exe` 并备份上一版

源码是 C# 5 / WinForms，没有 NuGet 依赖；新增依赖前请先讨论许可证和体积。

## 目录

- `app\`：源码、构建/签名脚本、图标、内置 scrcpy.zip
- `certs\`：自签名公钥证书（私钥绝不入库）
- `licenses\`：第三方许可证
- `docs\screenshots\`：界面截图

## 代码约定

- 保持 C# 5 语法（csc 4.8 默认编译器）。
- UI 颜色统一走 `Ui` 主题变量，不要写死深色/浅色。
- 新增等待操作时复用 `LoadingSpinner` / `LoadingCard` / `DeviceCard.SetBusy`。
- 修改设备启动/停止逻辑时，注意 `MainForm.EnsureStarted` / `StopDevice` 的等待和 Busy 锁。
- 日志不要输出 ADB 私钥、设备序列号以外的敏感信息。

## 提交 PR

- 先跑一次构建；涉及设备连接时附 `boot.log` 关键片段。
- 不要提交 `AudioHubData\`、`backup\`、日志、`AudioHub.exe`、`AudioHub_new.exe`。
- 不要提交 `*.pfx`、证书密码、`%USERPROFILE%\.android\adbkey`。
- 提交信息用简洁的英文/中文均可，说明「改了什么、为什么」。
- 通过提交即表示同意以 Apache-2.0 许可证贡献代码。

## 签名

- 本地测试可用 `.\app\build.ps1 -Deploy -Sign -SelfSigned`（YakuYo 自签名）。
- 正式 release 建议 OV 证书或 Microsoft Store；详见 `签名说明.md`。
- 签名后不要再修改 exe。
