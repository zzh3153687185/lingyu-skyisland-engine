# 临时实体持久化审查（2026-10-20）

`EntityTemplate.Persistent` 默认 true；DawnPropTemplate 显式 false。EntityBuffer.Add 仅将持久实体 GUID 写入模板映射；新建 WorldEntity 仅为持久模板创建 FileBuffer entry 与 BeforeSave 回调。临时实体的 FlushToProfile、Dispose、Delete 均允许空 profile，仍保留运行时实体查询与模板清理调用。静态审查未发现新建临时实体绕过这两处过滤落盘的路径，未改底层代码。

新增 `EntityPersistenceTests` 用生产 World、EntityBuffer 和 FileBuffer，在 GUID 临时目录实际创建、保存及关闭；直接解析磁盘 ebuf.dat 与实体文件，测试临时实体保持运行时可见但不写 GUID／文件、重复 Dispose 不落盘，以及默认持久实体与临时实体混合时文件和 metadata 兼容、World.Dispose 保存最新数据。不是重新实现持久化规则的镜像测试。

为绕开图形初始化，夹具仅设置生产 IdTables 所需 LoadedAssemblies；不调用渲染、资源初始化或世界生成。测试类禁止并行，结束停止实际世界 tick 线程、还原当前目录／程序集列表／GlobalProfile 并清理自身临时目录。本 Agent 按构建互斥约定未构建或运行新增测试，结果由 Root 统一构建后记录。

限制：未验证完整世界重新打开、截图或绘制生命周期。旧存档若曾把现已改为临时的模板 GUID 写入 metadata，此改动不会自动迁移或清除旧项；本轮不迁移存档。最小实机补验是使用全新会话进入 Dawn、等待场景道具出现、正常保存退出，确认 Entities 不新增 DawnProp 文件，重开后由场景重建道具；普通玩家实体仍应恢复位置和状态。

追加时钟回归：复用同一无图形真实 World 夹具，由实际 EveryTick 回调在生产 WorldTimeUpdate 之后采样；关闭 TimeFlow 后连续三个真实 tick 数值不变，再开启并检查下一 tick 增长。同步读取实际 ITimeInteracter 与未初始化 UI 的 SinglePlayerInteractManager.TimeFlow，验证读取不改变开关；只反射构造生产适配器，不替换时钟实现。测试等待有时限，结束先停止实际 tick，再释放同步事件。本 Agent 未构建／运行此新增用例，交由 Root 统一验证。
