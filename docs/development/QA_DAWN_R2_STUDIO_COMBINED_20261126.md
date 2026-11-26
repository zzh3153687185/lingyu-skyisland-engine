# 晨岛 R2 与开发工作台组合候选

## 组合来源

- 晨岛设备定位、生产面板和动效候选：`4de8adb`（PR #71，叠加 R1 #70）。
- 工作台预览状态、会话输出与云海开发预览候选：`5957c6b`（PR #63）。
- 共同祖先：`2e78dec`。本次在独立组合分支合并，Git 无文本冲突。复核 DawnCanvas 保留 PreviewCloud 与 Stroke，DawnSession 保留定位更新及复位，资源文本保留双方新增项。
- 版本清单保留 `id=dawn`、`sourceDirectory=.`、八测试节点及原有恢复协议。标题和 Git 备用引用指向此组合候选。工作台的源码选择优先使用显式本地目录，其次清单目录，最后 Git 引用。用本组合仓开启时，无需指定旧晨岛目录。

## 验证

- 本机 Windows Release 完整解决方案构建通过。
- Release 门禁 438 项，436 通过，2 跳过（主机未授予符号链接创建权限，涉及 cloud-preview staging 与 Git 工作树身份）。无失败。
- 本轮组合版本尚未打开实际窗口。普通玩家完整路线、两档分辨率的生产面板动效、实体键盘、边缘取景、设备拆除和 GPU 云海即时刷新尚待实机。
- 独立包验证应记录同一干净 commit；工作台启动使用独立 .dev-studio 会话，Debug 产物及 launch.json 需与组合检出一致。普通试玩包从独立目录直接以 Release 启动。

## 实机验收顺序

1. 用组合仓启动工作台：选择晨岛 R2 组合候选，先选生产与物流节点，构建并启动。核 launch.json 的 version、node、sourceDirectory、sourceCommit 及 build.commit 和 fingerprint。
2. 在节点中移动与操作相邻装置，检查设备标题、世界括号、遮挡锚钉、拖出取消、复位和静态模式。在 1280×720、1920×1080 分别检查。
3. 用工作台保存、快速重启、恢复同节点并确认实际 SaveId、角色和生产状态连续性。检查普通存档目录无写入。
4. 用开发会话的云海预览执行 A→B→失败→A，验证实际画面、回执、日志、源图及普通存档的一致性；失败可观察，未知结果不自动重试。
5. 启动清洁 Release 普通存档，进行正常玩家完整路线；开发节点观察结果独立记录。

保留两个来源分支与正式主线的现有草稿和人工审查要求。

## 实际控制器运行 QA 与退出缺陷

测试驱动直接调用组合包实际 StudioController 的 LaunchAsync / SendCommandAsync / PreviewCloudAsync / StopAsync / Capture；不经过工作台图形按钮，不注入键盘及鼠标。独立 QA checkout 使用真实 MonoGame Debug 进程和私有测试 Profiles。

- b951627：构建身份、8 个节点运行状态、云海 A→B→无效图拒绝→A、源哈希及构建指纹恢复一致。单节点生产档保存、快照恢复两次进程退出 0；SaveId `9a553acdfdb94c8b8c1c38ac1849c8f1`，位置 (10,-2)，4 设备保持。
- b951627 的八节点连续切换后曾收到 exit complete、状态 exited，但进程未结束，两个 15 秒停止等待失败，只对本会话进程强停并记录 exit -1。未以此快照冒充正常保存。
- QA-only cbf5cfb 的阶段日志确认 Game.Run、runtime.Complete、Game.Dispose、runtime.Dispose 均返回后仍卡住；9e4a335 只释放最后 Dawn 场景，仍卡住。
- 独立代码审查发现 Scene.Leave 缺失场景自有 RenderTarget2D 的显式释放。MonoGame OpenGL 终结器可能在游戏线程结束后同步等待其处理释放请求。没有取得卡住现场堆栈，因此这是结合 A/B 验证的根因候选。
- QA-only e9f5c52：在每次退出场景时释放自有渲染目标、最终 Dawn 场景在保存完成后释放。重复相同的 8 节点+云海回执链，退出 0，随后创建结尾快照，选择新游戏节点恢复实际 `dawn.ending`，SaveId `a6243c15abb54268be754c1601b9a7a4` 保持、位置 (150,0)、5 设备，恢复进程退出 0。
- 当前产品候选保留上述资源所有权释放及最终 Dawn 场景释放，移除诊断日志。RenderProduction 共享目标池保持原管理；已登记和已实际绘制的 Surface 以对象身份去重。新增去重单元测试。仍需对当前产品提交重跑真实控制器、GUI 两档尺寸及普通新玩家全流程。
- Windows 符号链接权限缺失导致两项门禁跳过。新装诊断工具未获系统自动审查批准，未获取托管堆栈。所有 QA 为隔离开发节点，不作为正常玩家完整路线的证据。
