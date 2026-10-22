# 工作台独立包检查 · 2026-10-23

关联 Issue #9 / Draft PR #10。当前仅完成打包及文件检查，未进行本轮窗口操作。用户可能仍在办公，等待桌面使用确认。

## 已执行

- `scripts/package-studio.ps1 -Version studio-qa01-20261023` 实际生成自包含 Windows x64 工作台，publish 退出 0，构建 0 错误、0 警告。
- 目录 `artifacts/studio/studio-qa01-20261023-win-x64`，清单含 405 个文件、146136824 字节（不计清单自身）；重新计算全部 SHA256，差异 0。
- 确有工作台 exe、Core、Windows Desktop PresentationFramework、hostfxr 和 coreclr；未附带游戏源码、Profiles、`.dev-studio`、Git 资料或玩家日志。启动器显式要求真实引擎仓，不将解压目录误作项目。
- 再次选择同版本目录，脚本在 publish 前拒绝，清单 SHA256 未变；`../outside` 版本参数被校验拒绝。
- 此次 QA01 来源为 dffbba3 加本轮打包脚本及文档，`dirtySource=true`，如实记录，不作为干净最终交付包。
- 提交打包入口后，从干净 3491de7 再封 QA02，publish 0 错误、0 警告，`dirtySource=false`。实际压缩为 `artifacts/studio/studio-qa02-20261023.zip`（65075910 字节），解压至 `qa02-extracted`；重算清单中全部 405 个文件的 SHA256，差异 0。窗口尚未启动，没有将静态封包写成 GUI 通过。

## 未测

解压后实际打开工作台、限制全局运行时仍加载包内 runtime、用真实引擎仓构建启动游戏和恢复测试状态、另一台无 SDK 电脑、不同 GPU/DPI，以及人类 Review 均未在本轮验证。打开工具与构建游戏的依赖分别说明：前者携带运行时，后者仍需要开发环境。

包内带来源元信息、文件哈希和 README。实际运行游戏的行为没有被本次 publish 或静态核验替代；原有 GUI 证据仍只对应此前所测版本和范围。
