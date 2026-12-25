# 许可证常见问题

## 1. 我可以商用吗？

可以。AudioHub 使用 **Apache-2.0**，允许商业使用、修改、再分发、私有部署和收费分发。

## 2. 我修改后必须开源吗？

**不需要。** Apache-2.0 不是 copyleft，衍生作品可以闭源。

我们**非常希望**衍生作品也开源，但这只是请求，不是许可证条件。若你愿意，欢迎在 README 里注明并回链本项目。

## 3. 我必须署名 YakuYo 吗？

分发时你必须保留：

- `LICENSE`
- `NOTICE`（其中包含 `AudioHub · Copyright 2026 YakuYo`）
- 原代码中的版权/许可声明

这满足 Apache-2.0 的署名/通知义务。它**不要求**在 App 启动页或 UI 上强制展示作者；在 README/关于页写 “Based on AudioHub by YakuYo” 是请求，不是强制条件。

如果你想要“衍生作品必须在 UI 显著位置展示作者”这种更强的、可强制执行的条款，那就不再是标准 Apache-2.0，而需要自定义附加条款；这会影响 OSI 兼容性和采用率，本项目不推荐。

## 4. 为什么还要保留 scrcpy/FFmpeg 等第三方署名？不是说不包含其他项目吗？

“作者署名”指 **AudioHub 的作者 YakuYo**；第三方项目的署名是**它们自己的许可证要求**，不能由 AudioHub 的许可证豁免：

- scrcpy / adb：Apache-2.0，保留 LICENSE/NOTICE
- FFmpeg / libusb：LGPL-2.1-or-later，保留 LGPL 全文、版权、源码获取方式
- SDL3：zlib，保留许可证

你可以在 README 的“作者”位置只写 YakuYo，把第三方声明放在单独的 `THIRD_PARTY_LICENSES.md` / `licenses/` 里；但不能删除它们。

## 5. 我可以用 AudioHub 的名字/logo 吗？

见 [TRADEMARK.md](TRADEMARK.md)。简单说：可以指代原项目；修改版不要暗示官方背书，建议写 “Based on AudioHub by YakuYo”。

## 6. 我可以把 AudioHub 改成 MIT/GPL 再发布吗？

不能单方面去掉原有代码的 Apache-2.0 义务。你可以：

- 保留 AudioHub 原有代码的 Apache-2.0 + NOTICE；
- 为你自己新增的代码选择其他许可证；
- 但整个衍生作品仍需满足第三方许可证（FFmpeg/libusb 的 LGPL 等）。

## 7. 为什么不用 MIT / CC BY / AGPL / 自定义协议？

- **MIT**：也能商用/修改/再分发，但没有 Apache 的明确专利授权和 NOTICE 机制；署名通常只在版权行。
- **CC BY 4.0**：适合文档/图片，不适合软件代码；没有专利条款，和 LGPL/构建脚本混用容易产生误解。
- **AGPL/GPL**：会强制衍生作品开源/网络服务开源，和“衍生作品开源不强制”的目标冲突。
- **自定义“必须署名 + 希望开源”**：会变成非标准许可证，GitHub 无法识别，企业用户和贡献者会犹豫；不建议。

## 8. 我只想要“必须保留作者名”，不想强制 UI 展示，怎么做？

就用 **Apache-2.0 + NOTICE**。这是最标准、最容易被 GitHub/企业法务识别的做法。

## 9. 衍生作品开源有什么好处？

- 别人可以审计、修 bug、适配新设备；
- 你的项目生态更大，反馈更多；
- 但不强制，尊重闭源商用/内部修改的需求。

## 10. 这份 FAQ 是法律意见吗？

不是。它是工程层面的许可证说明；正式商用/大规模分发前建议让熟悉开源合规的人复核第三方许可证（尤其 Android SDK 条款和 FFmpeg 构建）。
