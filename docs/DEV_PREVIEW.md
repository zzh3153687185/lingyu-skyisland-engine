# 开发预览与可重复测试状态（候选方案）

关联 [Issue #6](https://github.com/zzh3153687185/lingyu-skyisland-engine/issues/6) 和 [Issue #7](https://github.com/zzh3153687185/lingyu-skyisland-engine/issues/7)。这是工程辅助入口，不定义玩法。它在独立英文路径工作树中运行，所有测试资料存于被 Git 忽略的 `.dev-preview/`；正常安装目录、旧引擎工作树和正式存档不作为测试输入。

## 使用

在仓库根目录运行：

```powershell
.\scripts\dev-preview.ps1 -Action Run
```

脚本以 Debug 配置增量构建并打开游戏。首次需要恢复工程工具；已有构建时可用 `-NoBuild`。运行目录为 `.dev-preview/run/`，其 `Profiles` 与普通启动的存档隔离；`Content` 指向刚构建的资源目录。输出日志在 `.dev-preview/logs/`。请在关闭游戏后再捕获或恢复状态：

```powershell
.\scripts\dev-preview.ps1 -Action Capture -Snapshot menu_baseline
.\scripts\dev-preview.ps1 -Action Run -Snapshot menu_baseline
.\scripts\dev-preview.ps1 -Action List
```

`Run -Snapshot` 在启动前恢复该测试副本；原运行资料会移到 `.dev-preview/history/`，便于回看。快照名只能用英文字母、数字、下划线和连字符。脚本不会清理历史副本，也不会操作其他目录的 `Profiles`。配置表在每次运行时从构建产物同步到隔离环境；同一测试状态的资源与代码版本仍须在 QA 记录里注明。不要在游戏运行时捕获快照，否则文件可能只写了一部分。

## 各类修改何时生效

| 修改对象 | 当前可依赖的方式 | 还缺什么 |
|---|---|---|
| C# 代码 | 关闭测试游戏，再运行脚本增量构建和启动 | 没有代码热更新 |
| 由 MGCB 处理的资源 | 重新构建和启动 | 未证明能在运行中刷新 |
| PNG 贴图 | 重新构建和启动 | 原有 Ctrl+R 只调用 `ReloadTexture("Reloads")`，仓库没有 `Content/Reloads`；不得称其为可用贴图热重载 |
| 配置表 CSV | 重新构建和启动，脚本同步隔离环境中的表 | 未验证运行中读取新值；配置语义仍由正式依据决定 |
| 音频文件 | 重新构建和启动 | 未验证播放中的资源重载 |

这条路径省去重复配置工具和误用正常存档，并允许从固定测试资料开始；修改 C# 后仍需关闭正在运行的进程。是否要进一步做运行时资源刷新，先以具体资源的实测结果和资源生命周期调查为依据。

## 验证边界

已核查基线存在全局 `mgfxc` 3.8.5 与工程 MonoGame 3.8.4 系列不匹配的启动失败。开发脚本改用构建工具包内同版本的 `mgfxc.dll`，未新增依赖。缓存按编译器区分，避免沿用错误产物。该修复仅用于当前脚本入口；直接双击或用其他启动方式仍可能选到机器上不同版本的编译器。

初步验证应记录提交、机器、构建、启动、画面、退出、快照恢复两次的结果。已在一台 Windows 机器看到菜单画面；**尚未**用真实世界状态验证存档恢复、进入世界、Ctrl+R、音频、不同分辨率和另一位同学的复现。上述项目留在 Issue 的验收中，不因本脚本可启动而视为通过。
