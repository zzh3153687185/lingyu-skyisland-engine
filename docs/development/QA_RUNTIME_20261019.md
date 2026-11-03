# 游戏侧开发运行时验证记录（2026-10-19）

范围：`codex/dev-studio` 工作树的 `Development/**`、`DesktopGL/Program.cs` 与本地文件协议。验证只支持下列工程结论，不代表 Demo 玩法、美术、完整画面或人工 Review 已验收。

## 自动检查

- `scripts/verify-build.ps1 -Configuration Debug`：成功，0 个错误；最后一次 20 个既有警告，新开发运行时及 Program 无新增编译警告。沿用固定 MGCB 工具版本。
- `scripts/verify-tests.ps1 -Configuration Debug`：26 / 26 通过。其中 16 个参数契约 case，另含已有数学契约和新世界 tick 生命周期测试。
- 参数测试覆盖普通玩家、独立内容模式、显式开发启用、绝对 session、根目录／相对目录拒绝、点分节点、路径字符／空分段拒绝、版本 ID 限制、未知／重复／缺值参数。

## 实机文件协议

使用独立 session `runtime-qa-2fb891752c1a4923960630a53b2a55b3`，进程 34540。原始日志、响应与测试存档保留在本地 `.dev-studio/sessions/`，该目录由 Git 忽略。以下测试通过本地文件命令执行，不使用普通玩家存档。

| 检查 | 结果与证据 |
|---|---|
| 启动与资源加载 | 创建 session.json；state 先 LoadingScene，再 UIScene，初始 main-menu 响应 complete |
| 无效 token | qa0-invalid 返回 error，无执行副作用 |
| 切入测试世界 | qa1-nav 返回 complete；state 为 WorldScene，世界数据及玩家数据由 tick 线程采样 |
| 同时第二条导航 | qa2-nav 明确返回 error，原导航继续完成 |
| 完整异常位置 | 错误日志同时含 Exception.ToString、source 文件、source 行号；不是仅记录 Message |
| 重复命令 ID | 重投 qa1-nav 未重放；原 complete 响应和时间戳保留，日志记录 duplicate |
| 世界返回菜单 | qa3-menu complete；经过 SavingScene，世界设置、全局数据文件已写入 |
| 再次进入同一世界 | qa4-world complete，恢复 session 内同一目录，tick 快照继续推进 |
| 正常退出命令 | qa5-exit complete；最终 state.status=exited，进程已不存在 |
| 状态数据有界 | 最后 state.json 为 973 字节；inspectors.world 带 sampledAtUtc |
| 启动防误用 | 新进程传相对 session 退出码 1；复用已用 session 退出码 1；stderr 含完整错误，未启动游戏或弹窗 |

观测中 draw 约 143 FPS，仅为当前机器诊断值。原引擎玩家 HP/MaxHP 显示 0，照实保留，未为测试改写玩法或数值。

## 尚需整体 QA

- 工作台 UI 与协议整合、用户实际点击流程和视觉检查由主任务继续验证。
- 原生窗口关闭按钮路径已接入 Run 返回后的 PrepareExit，但本记录实机执行的是 exit 命令；应在整体 UI QA 单独关闭窗口复测。
- RegisterShutdownHandler、Demo 节点注册和普通玩家内容入口已具备接口；后续内容模块接入后须实机验证其保存和完整流程。
- 世界 tick 异常报告接口已读取 Failure 并一次完整记录；强制 world callback 崩溃、磁盘空间不足、保存 IO 失败未在图形实机中注入。相关停止／异常保存策略有单元测试覆盖，但不替代上述故障实测。
- 日志 8 MiB 轮换、64 KiB 单 inspector 和 256 KiB 总状态保护已实现；本轮未以大数据负载实机压测。
- 未完成人工 Review、分辨率、GPU 兼容性和打包后运行验收。

本轮没有提交、推送或合并主线。
