# Windows 构建与验证

## 前提

- .NET 10 SDK。
- 将仓库 clone 到纯英文路径。当前原版的字体内容管线在中文路径下出现 FreeType 错误；同一提交通过英文路径联接可成功构建。这是已复现的工程限制，不要求所有人创建固定的 `C:\AuraEngineDev` 联接。
- 可访问 NuGet；首次恢复 MonoGame 内容工具会耗时。工具版本来自 `AuraEngine/.config/dotnet-tools.json`，不依赖全局安装的 `mgcb.exe`。

## 构建

在仓库根目录运行：

```powershell
.\scripts\verify-build.ps1 -Configuration Release
```

脚本依次恢复解决方案、恢复清单固定版本的 MGCB，并构建解决方案内全部工程（包含开发工作台及其 Core）；任何一步失败都会返回错误。`Debug` 可用作本机调试配置。桌面程序位于 `AuraEngine.DesktopGL/bin/<配置>/net10.0/`，但“构建成功”不等于界面、存档或玩法验收成功。

日常通过 [开发工作台](development/DEV_STUDIO.md) 启动和复现测试点。工作台使用 `scripts/verify-game.ps1 -Configuration Debug`，共享同一固定 MGCB 构建过程，但只构建游戏工程，避免覆盖正在运行的工作台。完整 CI 仍使用默认的解决方案构建；修改工作台自身后先关闭它，再运行 `Start-DevStudio.cmd` 重建工具。

构建后运行经过筛选的自动测试：

```powershell
.\scripts\verify-tests.ps1 -Configuration Release
```

CI 在 Windows 上先运行构建脚本，再运行同一测试脚本。只执行标记为 `CI` 的无图形测试；快照测试使用每例独立的临时目录并清理，不读写普通玩家存档。[测试清单](TESTS.md)列出了原有测试为何不进入自动门禁。不要直接把全量 `AuraEngine.Test` 的结果当作当前项目质量结论。

2026-09-26 已从本仓独立 clone 到英文路径运行该脚本并通过；线上 Windows 构建也通过。桌面程序仅做了 8 秒启动存活检查，尚未人工检查画面、交互或存档。

## 人工检查记录

每次需记录 Git 提交、系统与 SDK、使用的配置、构建结果及警告。涉及界面时，另在目标机器启动构建产物，检查目标分辨率、文本可读性、输入和退出。发布包应从干净 clone 构建，在解压后的目录再次运行；不要直接把 `bin` 目录存在当成发布验收。
