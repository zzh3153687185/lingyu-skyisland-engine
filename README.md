# 灵域天空岛 · 引擎代码仓

**晨岛 Demo 最新集成：** [demo/dawn](https://github.com/zzh3153687185/lingyu-skyisland-engine/tree/demo/dawn) · [当前版本与协作说明](docs/development/DAWN_INTEGRATION.md)。

本仓保存《灵域天空岛》的 C#、MonoGame、Content 和工程检查。项目由主策个人主导，受邀协作者按任务参与。玩法依据和任务流程在私有协调仓 `lingyu-skyisland-team`；此处的上游引擎能力不代表本项目的玩法已经完成。

本仓从原 AuraEngine 的 `29f15d22674b9e766500a6b9d2ae10885088a5b8` 建立。原作者提交历史保留；后续改动只进入本仓。来源、候选改动取舍和当前验证见 [基线记录](docs/BASELINE.md)。

在 Windows 上请将仓库 clone 到纯英文路径，例如 `C:\dev\lingyu-skyisland-engine`。安装 .NET 10 SDK 后运行：

```powershell
.\scripts\verify-build.ps1
```

详细环境、检查和已知限制见 [构建说明](docs/BUILD.md)；提交与 Review 见 [贡献说明](CONTRIBUTING.md)。`upstream` 是原作者仓库，只作读取参考；日常任务分支推送到本仓 `origin`。

开发时的隔离运行和测试状态副本见[开发预览说明](docs/DEV_PREVIEW.md)。该入口仍需人工复核世界内的效果，不代表游戏功能已验收。
