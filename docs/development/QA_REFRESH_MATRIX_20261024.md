# 修改生效方式与验收矩阵 · 2026-10-24

Issue #9 / Draft PR #10，晨岛关联 Issue #11 / Draft PR #12。依据已批准的工作台需求，说明现有修改生效路径，不定义玩法或新增刷新功能。初次只读核查 Studio `ec8e8a1` 与 Dawn `5ea9115` 的代码和既有 QA；本次补录从 Dawn `6da837c` 建立的独立 QA 树真实 A→B 刷新实测。下表区分实际覆盖与仍未验证的边界。

## 先分清两个按钮

- **保存并快速重启**：正常保存退出后，捕获完整 `Profiles`，按勾选项重新构建，再恢复到新会话。晨岛保留原 SaveId、世界和旅程进度；下拉框选着别的节点也不会代替该进度。
- **进入所选测试节点**：保存并离开当前世界，再进入所选节点。晨岛创建该节点的测试初态；它用于复现检查点，不是继续原进度。仅切节点也不会把源码中的新资源复制进当前会话。

正常停止失败或构建失败时，应先处理工作台显示的错误，不能把旧产物继续运行当作新修改生效。

## 分类矩阵

以下“构建并重启”均指保持“启动／重启前增量构建”勾选；普通玩家资料不作为测试输入。

| 修改类别 | 现有生效路径 | 当前证据与待测状态 |
| --- | --- | --- |
| 游戏 C# | 先保存停止旧进程，再构建游戏程序集并启动新进程；运行中的代码不自动替换。需要保留当前资料时用保存并快速重启。 | **专项实测通过**：仅在 `DawnSession.Inspect` 增加 `refreshProbe`，真实快速重启后数据面板 A→B，SaveId、背包、生命与位置保留。另有地图布局及 QA02 的既有证据。 |
| 晨岛 PNG | `Content/Demo/Dawn` 文件随构建复制至输出；启动时再复制整个输出 `Content` 到新会话。绘制模块加载并缓存 PNG，因此源码修改需构建并重启。 | **本次标记实测通过**：隔离树的 `press-v1.png` 由原压机字节换成现有箱子 PNG 字节，构建并快速重启后原压机位置实际显示箱子图像；运行 Content 哈希吻合。仅证明该 PNG 刷新路径，新风涡与普通玩家路线仍由 QA08 单独记录。 |
| 晨岛 CSV | 修改 `Content/Demo/Dawn/Config` 后构建并重启；新场景初始化读取新会话中的 CSV。恢复已有存档仍保留其已保存状态，不能用重新创建节点夹具冒充存档继续。 | **名称字段专项实测通过**：`items.csv` 中 `dawn.stone` 只改 name 为“验收石料A/B”，快速重启继续同一资料后显示 B；数值字段未改，本次不推广为所有配置字段的覆盖。 |
| 游戏 `.resx`／本地化文字 | `.resx` 编译为游戏资源，按当前界面语言由 ResourceManager 读取；修改后重新构建并重启游戏。 | **Title 专项实测通过**：HUD“晨岛验收A”→“晨岛验收B”，有两张原生截图。恢复世界的历史 `displayName` 仍为 A；新资料为 B，不能将旧世界名当作资源未刷新。另有 QA07 地图文字证据，未覆盖所有语言与所有文字。 |
| 工作台本地化 | `AuraEngine.DevStudio/Strings.resx` 编译进工作台，由 `StudioText` 读取。先保存停止游戏并关闭旧工作台，再重新构建、打开新版本；游戏重启按钮不会更新工作台自身。 | **Heading 专项实测通过**：先正常停止游戏、关闭 A 工作台，构建 Studio B，再打开真实窗口，根任务确认 Heading 为“刷新验收B”；本项另有成功构建日志，未另留工作台原生截图。 |
| 引擎 Profiles CSV | `AuraEngine.ConfigurationTable/Profiles/ConfigurationTables/table_item.csv` 构建复制至输出。选择“新建隔离测试资料”时，工作台复制输出表；恢复副本及快速重启则保留副本里的旧表，不覆盖为新输出。 | **文件复制与保留专项实测通过**：A 的完整快照及 B 恢复会话仍保留 A 表，新建隔离资料采用 B 表。只改 TAB 表第4列名字；现有解析器分隔符配置与表不符，尚未验证玩法解析效果，也未修该既有问题。 |

## 本次隔离 A→B 实测

实测树为 `C:\AuraEngineRefreshQA`，分支 `codex/qa-refresh-matrix`，基线 `6da837cac1b6b4aeaa400ea419b7ed23164a4815`；游戏及工作台均从该树构建。`development/versions.json` 中 dawn 的 `sourceDirectory` 固定为 `.`，没有指向真实 Dawn 源树。本次使用既有 `dawn.automation` 开发节点的新建隔离资料，不是普通玩家路线。

### 操作与会话

1. 应用 A 标记，按现有固定 MGCB 路径流程构建游戏及工作台，在真实工作台启动 A。A 会话为 `20261024-072421-e3e994581ec24754b7c24bcd18923471`。
2. 保留 A 正在运行时的 state、journey、文件哈希与原生截图，再只修改隔离源为 B。在真实工作台保持“启动／重启前增量构建”勾选并点击“保存并快速重启”。该操作正常停止 A，建立完整快照 `restart_20261024_072551_603`，构建 B 并从此快照启动恢复会话 `20261024-072601-2fd93f56f6514208bc87ce92e74c50ec`。B 的 `launch.json` 明确记录该快照和隔离 sourceDirectory。
3. A/B `refreshProbe` 分别为 A/B，SaveId 均为 `709d5605d8f847a79ab86d2e22dc3933`。保留的 state 中背包（含实例元数据）逐项一致，HP 均为 100，位置均为 `(10,-2)`。模拟生产时间可继续推进，本次没有要求整个旅程文件字节不变。根任务在真实窗口看到 HUD Title B、石料名字 B、原压机位置的箱子图像。
4. 正常保存停止后选择“新建隔离测试资料”，得到会话 `20261024-072905-a0589df20ddc477494030a60d11880ff`，SaveId 为 `55e082d216db420eb61c3c07c1e2ea6c`，Profiles 表采用 B，世界初始 `displayName` 为“晨岛验收B”。B 恢复会话的 `displayName` 仍为“晨岛验收A”，这是沿用保存的历史世界名；HUD Title 已实见 B。
5. 正常停止游戏、关闭 A 工作台，单独构建 Studio B，再打开真实工作台，根任务确认 Heading“刷新验收B”后正常关闭。工作台 B 构建为 0 警告、0 错误，日志为 `C:\AuraEngineRefreshQA\artifacts\refresh-matrix\logs\20261024-152943-279-B-Studio.log`。

A/B 两次游戏停止的退出码 0 来自根任务真实工作台观察；三次会话的磁盘 state 均为 `exited`、`lastError=null`，并有 `session.exited` 日志及退出命令 `complete` 响应，未将不存在的磁盘 exitCode 字段当作证据。

### 文件与截图证据

本机证据根目录为 `C:\AuraEngineRefreshQA\artifacts\refresh-matrix`，保留 `gui-A-state.json`、`gui-A-journey.json`、`gui-A-hashes.json`、对应三份 B 文件及 `gui-B-new-profile.json`；[结果清单](C:/AuraEngineRefreshQA/artifacts/refresh-matrix/final-results.json) 包含证据哈希、会话、进度对比和恢复构建记录。它们是本机隔离验收资料，没有将其伪装成仓库已提交附件。

| 文件 | A 运行会话 SHA256 | B 恢复运行会话 SHA256 |
| --- | --- | --- |
| runtime/Profiles/ConfigurationTables/table_item.csv | `2F486B7E14464B3F09C567BED2CE74D9B7566463116E215287433A2450E7B169` | `2F486B7E14464B3F09C567BED2CE74D9B7566463116E215287433A2450E7B169` |
| runtime/Content/Demo/Dawn/Config/items.csv | `F4532B36A059730E80C6158781135AD25931C77286FC4BD668A4BB20C436F9B8` | `FF64C471417B055F0E980758373558B435CE82E4D5323B8BB123EC2C337214E0` |
| runtime/Content/Demo/Dawn/Art/press-v1.png | `68FD936621295526B173D73A05073BB8E24660DD9E7B7136173E7BB83FAE5A0E` | `D75EA15D02F5F050BE38EBF222EA58E38DB23A393CFC3D576B2444A486E8CDB3` |

A 表标记为 `item_table_id=1`、`namespace_identifier=wood`、`item_display_chinese`（1基第4列）“验收木材A”；新资料采用“验收木材B”，表哈希为 `9C1E71152823414A8F968D0926A35B294E5C318F26E16B8A15B7493C96E6681A`。TAB 分隔、BOM、换行和其他字段均保留。快照中的表仍为 A；收尾时快照 Profiles 的 29 个文件与 A 正常退出后的源 Profiles 逐文件哈希全部相等，且收尾前后这 29 个文件没有变化，清单为 `source-A-snapshot-hashes.json`。

- [A 原生截图](C:/AuraEngineRefreshQA/.dev-studio/sessions/20261024-072421-e3e994581ec24754b7c24bcd18923471/captures/dawn-20261024-072459-0951.png)：1280×720，HUD Title A、压机原图；SHA256 `81B4CB637102945F02D36935230FFD42F9BEA739133F45BA9DE5098FE7DE8874`。
- [B 原生截图](C:/AuraEngineRefreshQA/.dev-studio/sessions/20261024-072601-2fd93f56f6514208bc87ce92e74c50ec/captures/dawn-20261024-072739-6377.png)：1280×720，HUD Title B、同一压机路径显示箱子图像；SHA256 `824A5643686507D26BBA6846EDD58A9A32F54F7F41DD228FCB8A3FD4E44109DE`。两图为既有会话原生捕获，没有重绘或合成截图。

### 恢复与边界

所有隔离程序正常关闭后运行 `Set-RefreshProbe.ps1 -Phase Original`，再构建 Game/Studio。7 个原文件与 `original-hashes.json` 中的原字节 SHA256 全部吻合；tracked 差异只剩 manifest 的 dawn `sourceDirectory="."` 隔离设置。游戏恢复构建为 0 错误、6 条既有警告，31 个着色器有效；工作台为 0 警告、0 错误，日志分别为 `logs/20261024-153255-090-Original-Game.log`、`logs/20261024-153303-620-Original-Studio.log`。恢复后的输出 items、press、Profiles 表哈希匹配原源文件。7 份 GUI 数据、2 张原生截图及 A 源快照均保留，未删除、提交或推送。

本次验证的是 **Restart 内置完整快照恢复**，没有额外在下拉框显式选择已有快照再恢复一遍，不能将这一步记为已测。Profiles CSV 的现有 `ConfigurationTableServices` 配置 `Delimiter="|"`，而该文件实际为 TAB 分隔，初始化仅创建 reader、未枚举记录；本次只证明文件复制与保留，没有证明该表名称的玩法解析或界面功能效果，也未修改解析器。其余 CSV 字段、其他语言、故障恢复和普通玩家全程仍不在本专项覆盖内。

## 代码依据与测试来源

- 工作台构建、Content 复制及新资料／副本分支：`AuraEngine.DevStudio/StudioController.cs` 的 `BuildSourceAsync`、`LaunchAsync`；快速重启：`MainWindow.cs` 的 `Restart`；副本完整复制：`AuraEngine.DevStudio.Core/StudioModels.cs` 的 `SnapshotStore`。
- Dawn 分支：`AuraEngine/AuraEngine.csproj` 复制 `Content/Demo/Dawn/**`；`DawnModule.LoadCatalog`、`DawnSession.Initialize` 读取 CSV；`DawnWorldArt.GetTexture`、`DawnCanvas.Texture` 加载缓存 PNG；`DawnCanvas.cs` 中 `DawnText` 读取 `DawnStrings.resx`；`State/DawnLaunchState.cs` 区分副本继续和节点初态。上述 Dawn 文件位于 `AuraEngine/Demo/Dawn/Runtime` 下。
- 工作台文字：`AuraEngine.DevStudio/App.cs` 的 `StudioText`。引擎表：`AuraEngine.ConfigurationTable.csproj` 的复制项与 `ConfigurationTableServices.cs` 中的 Profiles 读取路径。
- [QA02 独立工具包实测](QA_STUDIO_PACKAGE_20261023.md)：实际构建晨岛、拾书后快速重启，保留 SaveId 与已拾书状态；同会话模式说明栏在 1280／1920 显示并检查点击遮挡。这是开发资料，不是普通玩家完整路线。
- Dawn 分支的 `docs/development/QA_STUDIO_DAWN_20261021.md`：八节点按钮操作、完整副本两次继续，源副本 178 文件哈希未变。`QA_DAWN_QA07_20261024.md` 与 `QA_DAWN_MAP_20261024.md`：地图代码及文字修改后的构建、实际双分辨率显示。QA07 使用已完成章节的普通档延续，不是新档全程。

原始文档核查仅做只读分析；本次新增的真实操作、构建、证据和恢复范围如上。QA08 的 Release 普通玩家完整路线仍单独记录，不由本矩阵或开发节点结果替代。
