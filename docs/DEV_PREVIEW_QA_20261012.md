# 开发预览首轮验证记录（2026-10-12）

- 任务：[快速预览 #6](https://github.com/zzh3153687185/lingyu-skyisland-engine/issues/6)、[测试状态 #7](https://github.com/zzh3153687185/lingyu-skyisland-engine/issues/7)
- 分支：`codex/dev-preview`；验证基于 `codex/infra-baseline` 后的本分支工作树，合并与人工 Review 尚未完成。
- 环境：Windows 11，.NET SDK 10.0.301，MonoGame 3.8.4.1，构建工具清单中的 `dotnet-mgcb` 3.8.4，Intel OpenGL 4.6。
- 路径：独立英文工作树 `C:\AuraEnginePreview`；测试资料只在被 Git 忽略的 `.dev-preview/`。

| 检查点 | 实际操作与结果 | 状态 |
|---|---|---|
| Debug 构建 | `verify-build.ps1 -Configuration Debug` 完成，0 错误；初次 20 警告，增量构建 6 警告 | 通过 |
| 原启动故障复现 | 直接运行时，本机全局 `mgfxc` 3.8.5 生成的效果与 3.8.4 系列运行库不匹配，随后加载器报错并在 `MGShader` 处退出；进程退出码 `-1073741819` | 已定位；直接启动仍有风险 |
| 隔离开发入口 | `dev-preview.ps1 -Action Run -NoBuild` 使用构建工具包内同版本 `mgfxc.dll`；窗口实际显示《灵域天空岛》主菜单，并通过关闭窗口正常退出 | 本机通过，屏幕截图已检查；仍待用户或同伴复核 |
| 配置资料隔离 | 运行目录 `.dev-preview/run/Profiles` 自动创建；构建产物配置表复制到该目录；正常工作树存档未被用作输入 | 文件路径核查通过 |
| 测试副本 | 用独立 `fixture.txt` 捕获 `fixture_a`，修改后恢复，读取回原内容；再连续恢复两次仍一致，旧运行资料进入 `history` | 文件操作通过；真实世界状态未测 |
| 世界内贴图刷新 | 代码为 `ReloadTexture("Reloads")`，而仓库没有对应目录 | 未测，不视为通过 |
| 资源完整性 | 启动日志仍有 `BlockDuneTop` 找不到 `blk_dunetop` 的警告；磁盘资源命名为 `blk_dune_top.xnb` | 待修或待说明 |
| 世界存档与复现 | 未创建或加载正式世界，未测试连续两次回到同一世界画面 | 未测 |

## 待办与复核

1. 人工在独立测试世界中检查进入、保存、退出、从快照恢复两次；比对画面、角色与世界状态，并确认正常存档不受影响。
2. 对一个具体贴图做修改前后试验，记录它需要增量构建、重启还是可在运行中刷新。当前不能宣称 Ctrl+R 可用。
3. 处理或解释 `BlockDuneTop` 资源名警告，避免世界场景因缺资源失败。
4. 由另一位协作者按[开发预览说明](DEV_PREVIEW.md)独立复现，附画面、日志、提交号和结论，再决定是否合入主线。

本记录只说明当前机器和步骤的结果，不能代替人工 Review、世界内 QA 或发布验收。
