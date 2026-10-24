# 修改生效方式与验收矩阵 · 2026-10-24

Issue #9 / Draft PR #10，晨岛关联 Issue #11 / Draft PR #12。依据已批准的工作台需求，说明现有修改生效路径，不定义玩法或新增刷新功能。本次只读核查 Studio `ec8e8a1` 与 Dawn `5ea9115` 的代码和既有 QA；下表区分代码支持与实际操作证据，不把所有类别写成已通过。

## 先分清两个按钮

- **保存并快速重启**：正常保存退出后，捕获完整 `Profiles`，按勾选项重新构建，再恢复到新会话。晨岛保留原 SaveId、世界和旅程进度；下拉框选着别的节点也不会代替该进度。
- **进入所选测试节点**：保存并离开当前世界，再进入所选节点。晨岛创建该节点的测试初态；它用于复现检查点，不是继续原进度。仅切节点也不会把源码中的新资源复制进当前会话。

正常停止失败或构建失败时，应先处理工作台显示的错误，不能把旧产物继续运行当作新修改生效。

## 分类矩阵

以下“构建并重启”均指保持“启动／重启前增量构建”勾选；普通玩家资料不作为测试输入。

| 修改类别 | 现有生效路径 | 当前证据与待测状态 |
| --- | --- | --- |
| 游戏 C# | 先保存停止旧进程，再构建游戏程序集并启动新进程；运行中的代码不自动替换。需要保留当前资料时用保存并快速重启。 | **已有实测**：地图布局、模式说明栏的代码修改已重建并在真实 GUI 显示。快速重启保存实际进度另有 QA02 证据，不等于每种代码修改都已覆盖。 |
| 晨岛 PNG | `Content/Demo/Dawn` 文件随构建复制至输出；启动时再复制整个输出 `Content` 到新会话。绘制模块加载并缓存 PNG，因此源码修改需构建并重启。 | **复制与加载路径已核查**。新风涡 PNG 已构建，实机场景确认待主任务 QA08 补验；本表不先记通过。 |
| 晨岛 CSV | 修改 `Content/Demo/Dawn/Config` 后构建并重启；新场景初始化读取新会话中的 CSV。恢复已有存档仍保留其已保存状态，不能用重新创建节点夹具冒充存档继续。 | **代码路径已核查；逐类变更实测待做**。现有生产、节点 QA 不能替代“修改 CSV 后生效”的专项证据。 |
| 游戏 `.resx`／本地化文字 | `.resx` 编译为游戏资源，按当前界面语言由 ResourceManager 读取；修改后重新构建并重启游戏。 | **已有实测**：地图短名的 `.resx` 修改已重建，QA07 的 1280／1920 地图实见新名称。此证据不覆盖所有语言与所有文字。 |
| 工作台本地化 | `AuraEngine.DevStudio/Strings.resx` 编译进工作台，由 `StudioText` 读取。先保存停止游戏并关闭旧工作台，再重新构建、打开新版本；游戏重启按钮不会更新工作台自身。 | **代码路径已核查；修改文案后重开专项实测待做**。已有中文界面和独立包窗口证据只证明原文案能显示。 |
| 引擎 Profiles CSV | `AuraEngine.ConfigurationTable/Profiles/ConfigurationTables/table_item.csv` 构建复制至输出。选择“新建隔离测试资料”时，工作台复制输出表；恢复副本及快速重启则保留副本里的旧表，不覆盖为新输出。 | **复制与读取路径已核查；逐类变更及功能效果实测待做**。验证新输出表应保存停止后选择“新建隔离测试资料”；不能承诺旧副本自动采用新表。 |

## 代码依据与测试来源

- 工作台构建、Content 复制及新资料／副本分支：`AuraEngine.DevStudio/StudioController.cs` 的 `BuildSourceAsync`、`LaunchAsync`；快速重启：`MainWindow.cs` 的 `Restart`；副本完整复制：`AuraEngine.DevStudio.Core/StudioModels.cs` 的 `SnapshotStore`。
- Dawn 分支：`AuraEngine/AuraEngine.csproj` 复制 `Content/Demo/Dawn/**`；`DawnModule.LoadCatalog`、`DawnSession.Initialize` 读取 CSV；`DawnWorldArt.GetTexture`、`DawnCanvas.Texture` 加载缓存 PNG；`DawnCanvas.cs` 中 `DawnText` 读取 `DawnStrings.resx`；`State/DawnLaunchState.cs` 区分副本继续和节点初态。上述 Dawn 文件位于 `AuraEngine/Demo/Dawn/Runtime` 下。
- 工作台文字：`AuraEngine.DevStudio/App.cs` 的 `StudioText`。引擎表：`AuraEngine.ConfigurationTable.csproj` 的复制项与 `ConfigurationTableServices.cs` 中的 Profiles 读取路径。
- [QA02 独立工具包实测](QA_STUDIO_PACKAGE_20261023.md)：实际构建晨岛、拾书后快速重启，保留 SaveId 与已拾书状态；同会话模式说明栏在 1280／1920 显示并检查点击遮挡。这是开发资料，不是普通玩家完整路线。
- Dawn 分支的 `docs/development/QA_STUDIO_DAWN_20261021.md`：八节点按钮操作、完整副本两次继续，源副本 178 文件哈希未变。`QA_DAWN_QA07_20261024.md` 与 `QA_DAWN_MAP_20261024.md`：地图代码及文字修改后的构建、实际双分辨率显示。QA07 使用已完成章节的普通档延续，不是新档全程。

本次文档核查没有启动程序或执行构建。后续专项验证应记录修改文件、构建来源、按钮步骤、会话与可观察结果，并在恢复测试修改后再构建；待测项只有取得相应证据后才更新状态。QA08 的 Release 普通玩家完整路线另行记录，不由本矩阵或开发节点结果替代。
