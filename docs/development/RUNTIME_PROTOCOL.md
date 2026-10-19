# 开发运行时本地协议 v1

该协议只在明确传入 `--development` 时启用。普通玩家运行不创建会话、命令目录或监听端口。

## 启动

```powershell
AuraEngine.DesktopGL.exe --development --dev-session C:\absolute\unique-session --dev-version engine --dev-node main-menu
```

`--dev-session` 必须为绝对目录，每次进程启动使用新目录。启动器先准备 `<session>/runtime/Content`（可为只读资源目录联接）及 `<session>/runtime/Profiles/ConfigurationTables`；已有存档副本放 `<session>/runtime/Profiles`。运行时将工作目录固定为 `<session>/runtime`，因此不会读写正常玩家的 Profiles。运行时通过独占 `session.lock` 防止并行复用，拒绝已有 `session.json` 的目录。

内置节点：`main-menu`、`engine-world`。后者在本会话内创建／恢复确定种子的 `studio-engine-world` 测试世界，不复制普通玩家存档。资源加载完成并实际到达菜单后才执行初始节点。

## 文件

- `session.json`：由运行时创建；字段 `schemaVersion`, `sessionId`, `token`, `processId`, `timestampUtc`, `version`, `initialNodeId`, `runtimeDirectory`, `nodes`, `contentMode`。
- `state.json`：约每 500ms 通过临时文件重命名替换，最大 256 KiB；`schemaVersion`, `sessionId`, `timestampUtc`, `processId`, `status`, `version`, `nodeId`, `scene`, `fps`, `managedMemoryBytes`, `uptimeSeconds`, `updateCount`, `nodes`, `inspectors`, `navigation`, `lastError`。
- `logs.jsonl`：结构化 UTC 日志，完整异常 `ToString()` 和有 PDB 时的 `source.file/line/method`。8 MiB 轮换，保留 `.1` 至 `.3`；单个完整异常不裁剪。控制台普通行按 16 KiB 分段。
- `commands/<id>.json`：启动器写入临时文件，再原子重命名为 `.json`。
- `responses/<id>.json`：命令状态；字段 `schemaVersion`, `sessionId`, `id`, `status`, `error`, `timestampUtc`。

读取原子替换文件时，请使用允许删除／替换的文件共享模式或每次短时打开，并容忍启动初期文件暂缺。`state.status` 为 `loading/running/stopping/exited/crashed/terminated`；强制杀进程不保证最后一次状态写入，启动器仍须检查真实进程状态。

## 命令

```json
{"sessionId":"读取 session.json","token":"读取 session.json","id":"唯一字母数字标识","type":"navigate","payload":{"nodeId":"engine-world"}}
```

`id` 须与文件名相同，为 1–64 位 ASCII 字母、数字、`-` 或 `_`。同一会话中不得重复使用命令 ID；重复文件被丢弃并记录，保留原响应且不重复执行。`nodeId` 是逻辑名称，可用点分段（如 `dawn.cave`），总长不超过 96，每段遵守上述标识符规则，并须已注册；不具有路径语义。版本及内容模式 ID 不允许点。单文件不超过 16 KiB，每次游戏 Update 最多处理 8 条。本地 token 用于防止跨会话误投递，不作为对同账户恶意进程的安全边界。无网络监听、任意脚本、文件路径参数或动态代码执行。

- `navigate`：`payload.nodeId`；先响应 `queued`，最终替换为 `complete` 或 `error`。已有导航时明确返回 `error`。场景修改均在游戏 AfterUpdate 线程执行；从世界离开先经 SavingScene 保存并停止世界，再进入新节点。准备就绪判定有 60 秒超时。
- `inspect`：立即发布运行数据并响应 `complete`。世界数据通过 tick 线程采样，因此可能比 UI 数据晚一帧，含 `sampledAtUtc`。
- `exit`：保存当前世界，响应 `complete` 表示已接受正常退出；启动器仍须等待真实进程结束。强制终止只能由启动器显式执行。

## 内容模块注册

在 `Program.cs` 调用 `DevelopmentRuntime.Start(args)` 前注册：

```csharp
DevelopmentRuntime.RegisterNode("dawn.cave", enterOpening, () => openingIsReady, cleanupIfNeeded);
DevelopmentRuntime.RegisterInspector("dawn", () => safeSerializableSnapshot);
DevelopmentRuntime.RegisterContentMode("dawn", enterPlayerMainMenu);
DevelopmentRuntime.RegisterShutdownHandler(savePlayerProgress);
```

节点进入／就绪／清理回调和自定义 inspector 在游戏更新线程执行。自定义 inspector 需自行遵守其数据所有权，单个快照最大 64 KiB；异常保留到日志并在快照内标识，不能以异常隐去状态。涉及世界数据应采用 tick 线程快照；内置 `inspectors.world` 已这样实现。

普通玩家可使用 `AuraEngine.DesktopGL.exe --content-mode dawn`。此路径等待基础资源加载完成后执行注册的内容入口，不启用命令通道、不产生开发状态、不要求 session。内容模块需要在打包入口注册，并自行提供玩家主菜单及退出流程。`RegisterShutdownHandler` 用于正常退出及窗口关闭保存；每次成功退出前执行一次，任意保存失败会完整记录并以失败状态退出，不会假报保存成功。

## 当前边界

本协议不提供 C# 代码热替换、游戏逻辑任意暂停／单步或从异常后恢复执行。未捕获异常记录完整堆栈并以非零码退出；ProcessExit 只写最后已知状态，不在其他线程保存世界。资源或配置重载必须由明确支持的模块实现并验证。
