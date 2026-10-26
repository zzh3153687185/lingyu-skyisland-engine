# 工作台独立包检查 · 2026-10-23

关联 Issue #9 / Draft PR #10。2026-10-23/24用户已明确允许桌面测试，除静态封包外补做以下窗口验证。仍不是全部工作台终验。

## 已执行

- `scripts/package-studio.ps1 -Version studio-qa01-20261023` 实际生成自包含 Windows x64 工作台，publish 退出 0，构建 0 错误、0 警告。
- 目录 `artifacts/studio/studio-qa01-20261023-win-x64`，清单含 405 个文件、146136824 字节（不计清单自身）；重新计算全部 SHA256，差异 0。
- 确有工作台 exe、Core、Windows Desktop PresentationFramework、hostfxr 和 coreclr；未附带游戏源码、Profiles、`.dev-studio`、Git 资料或玩家日志。启动器显式要求真实引擎仓，不将解压目录误作项目。
- 再次选择同版本目录，脚本在 publish 前拒绝，清单 SHA256 未变；`../outside` 版本参数被校验拒绝。
- 此次 QA01 来源为 dffbba3 加本轮打包脚本及文档，`dirtySource=true`，如实记录，不作为干净最终交付包。
- 提交打包入口后，从干净 3491de7 再封 QA02，publish 0 错误、0 警告，`dirtySource=false`。实际压缩为 `artifacts/studio/studio-qa02-20261023.zip`（65075910 字节），解压至 `qa02-extracted`；重算清单中全部 405 个文件的 SHA256，差异 0。窗口尚未启动，没有将静态封包写成 GUI 通过。

## 未测

另一台无 SDK 电脑、不同 GPU/DPI、异常压力及人类 Review 仍待。打开工具与构建游戏的依赖分别说明：前者携带运行时，后者仍需要开发环境。

## 实际窗口与焦点补验

从QA02解压目录的Start-DevStudio.cmd传入C:\AuraEngineStudio，PATH限制为Windows/System32、DOTNET_ROOT指向不存在的隔离路径、关闭全局多层查找。实际工作台显示版本、节点、副本和操作按钮；读取进程Modules，hostfxr/coreclr/PresentationFramework均位于解压包内。没有借用全局SDK启动窗口。

与另一个QA06游戏窗口切换时，游戏从设备面板进入显式失焦暂停；回焦不自动继续。实际点击保存游戏截图后恢复先前设备面板并写出原生1280截图。此项检查不代表已用该工具包重新构建或恢复游戏。

包内带来源元信息、文件哈希和 README。实际运行游戏的行为没有被本次 publish 或静态核验替代；原有 GUI 证据仍只对应此前所测版本和范围。

## 2026-10-24 实际构建与恢复

同一QA02解压工作台传入C:\AuraEngineStudio，以正常开发环境选择晨岛源码C:\AuraEngineDawn。实际“仅构建”成功：0错误、6项既有警告、31效果缓存有效、4.23秒；再构建并启动隔离新游戏，运行数据正常更新，声音后端available=true（未实听）。

会话20261023-181807-b8059063e6014f0dae8a12b8225849b0中真实拾书，书后对白尚未完成，内存书1而旧磁盘BookAcquired仍false。实际按保存并快速重启，旧游戏退出0，增量构建1.72秒、0错误0警告，新会话20261023-181953-1939f471637a4b14b4e928c8a2f3aeb1仍同SaveId 22bd4c7c435f49cbaf721297e064090e，磁盘BookAcquired=true、书1、(-18,-12)，未按new_game重置。前后摘要保存在Dawn artifacts/dawn/qa-studio-portable-before/after-restart-20261024.json。这是开发档，不是普通旅程。

之后真实工作台切入automation，导航complete且实见设备；失焦显式暂停，新模式说明栏1280/1920不压快捷栏、左键/右键不穿透。原生图位于新会话captures/dawn-20261023-182424-8642.png及182458-3286.png。最后按保存并停止，session.exited已记录。
