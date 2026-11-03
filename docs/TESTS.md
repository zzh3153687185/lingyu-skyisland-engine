# 引擎测试基线

本清单审查的是原 AuraEngine 的测试程序集，不代表《灵域天空岛》玩法验收。自动门禁只运行明确标记 `CI` 的测试；其余原测试仍保留，待各自的前置条件和断言完善后再决定是否纳入。

| 测试 | 当前作用与风险 | 处理 |
|---|---|---|
| `MathUtilContractTests`（2 项） | 检查实际引擎数学工具的正模和倒平方根数值契约；无需图形设备或文件。 | 加入 `CI`，在 Windows 本地和 PR 构建后运行。 |
| `DevelopmentOptionsTests`（16 个 case） | 验证玩家与开发入口隔离、绝对会话路径、节点语法及参数拒绝。 | 加入 `CI`，解析不写文件。 |
| `WorldTickLifecycleTests`（8 个 case） | 验证时钟频率换算、停止等待、异常可见和线程退出。 | 加入 `CI`，不初始化图形世界。 |
| `StudioSnapshotTests`（14 个 case） | 验证状态字节两次恢复、拒绝覆盖和路径越界、资料身份检查及源码指纹。 | 加入 `CI`，在 GUID 独占临时目录运行并清理。 |
| `ChunkGenerating.WorldCreate` | 初始化图形和全局游戏状态，生成随机种子地图，并向当前目录写入 9 个 `chunk_*.txt`。原代码对一维数组调用 `GetLength(1)`，必然抛错。 | 修正数组遍历并断言尺寸；仍排除自动门禁，待图形环境和输出隔离方案明确后人工验证。 |
| `CreateSampleMod.Create` | 调用 `ModConfig.CreateSampleMod` 创建模组文件；没有对内容或清理的断言。 | 保留为人工样例生成步骤，不进入 CI。 |
| `SlotTest.Test` | 初始化图形、世界和容器，调用 `FlushToProfile(true)`；只打印取出结果。 | 保留，待文件隔离、断言和全局状态处理后再评估。 |
| `TestRenderManager.TestRenderProductionPool` | 依赖图形设备，分配渲染目标并循环记录时间、显存评分；评分没有通过阈值。 | 保留为图形性能实验，不进入 CI。 |
| `TestSerialize.TestDeserializePerformance` | 仅测 `System.Text.Json` 性能并打印结果，未测试引擎行为或断言。 | 保留为手工实验，不进入 CI。 |
| `TypePerformanceTest.RunTest` | 进行大量反射创建，将 `types.json` 写入当前目录，再读取；无结果断言。 | 保留为手工性能实验，不进入 CI。 |
| `SquareRootAlgorithmTest`（2 项） | 性能测试进行大量计算；精度测试只打印数值，两者使用测试文件内的算法副本。 | 保留为手工实验；实际引擎 `MathUtil.InvSqrt` 由独立契约测试覆盖。 |

原程序集开启方法级并行。涉及 `GameStates` 等共享状态的原测试不能假定可并行、可在无头 CI 上运行。筛选执行不等于宣称其余测试通过，也不等于画面、输入、存档或游戏流程已经 QA。
