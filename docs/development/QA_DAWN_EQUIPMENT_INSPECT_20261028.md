# 实时手持、身份与最小窗口实机验证

2026-10-28，INFRA / RESEARCH候选。用户允许本轮屏幕测试，原普通档、正式主线和原脏工作树未修改。普通QA13测试失败另见[QA13记录](QA_DAWN_QA13_20261028.md)，本条是隔离节点检查。

## 源码与自动检查

- Dawn只读捕获`f1f43e1`，整合Studio `d895779`后为`66ce58793d25a623b71e7137b4a37258d2e97f54`。只追加Inspect字段，未改变玩法、库存、伤害、时间或存档。
- 本机Debug/Release完整构建均0错误，各267/267检查通过（原253 + 6实际消费者/捕获边界 + 8摘要投影）。31shader缓存有效、无重新编译；20条警告来自既有游戏及历史测试文件，本次文件无编译警告。日志`.dev-studio/qa/qa13-20261028/inspection-*-*.log`。
- 远端Dawn `40617057052 success`，PR head66ce587，实际checkout `067947b0bceb780b4676e9373934db5292ad9892`，Release267/267。Studio a7ff15a的`40617279436 success`，checkout `621fd37fcabcfa7cab5d26ac63494d9a60e70381`，Release76/76、Node记录器8/8，守护28/11另计。合并checkout不是PR head。

## 真实会话

工具使用Dawn66ce587本机Release构建，`--repo C:/AuraEngineStudio`。真实“构建并启动”先构建所选Dawn Debug游戏，再写`studio-build.json`；stamp来源66ce587、`dirtySource=true`是当时本轮QA文档/证据未提交，不宣称干净包。第一次显示旧cbe stamp的问题没有带入本条新会话。

会话目录`C:/AuraEngineStudio/.dev-studio/sessions/20261028-015058-375ad45ac06743b8bcad26b07bf733c9`，实际/报告PID15412；诊断ID `cc97ea59a3784565b0da9f2e023fef6e`，SaveId `39b9090eb3c9419789bf670fdb033e3f`。节点`dawn.flight_ready`，developer、IsFixture=true、Debug，观察启用/暂停均false；**不是normal、不是Release普通完整旅程**。

| 真实动作 | 原始诊断与可见摘要 |
| --- | --- |
| 初态有铜刃、实际手持原木 | [状态](evidence/20261028/equipment/wood-state.json) / [画面](evidence/20261028/equipment/wood-summary.png)：selectedSlot0、heldItemId=dawn.wood、材料无实例ID；飞行选用packed:4 |
| 恢复游戏，实际点第5快捷槽 | [状态](evidence/20261028/equipment/blade-state.json) / [画面](evidence/20261028/equipment/blade-summary.png)：selectedSlot4、铜刃packed:2；铜翼仍packed:4 |
| 实际点第8空快捷槽 | [状态](evidence/20261028/equipment/empty-state.json) / [画面](evidence/20261028/equipment/empty-summary.png)：selectedSlot7，heldItemId及heldInstanceId显式null；摘要为“空槽”，并非“未提供” |
| 保存并停止 | [末帧](evidence/20261028/equipment/exited-state.json) / [画面](evidence/20261028/equipment/empty-exited.png)：exited、退出0，实时指标清空，明确“末次手持” |

实例是当前飞行消费者按库存顺序选用的铜翼，不叫独立“已装备”。GUI的真实木→铜刃→空槽切换与纯投影测试互补，未从库存或旧磁盘槽反推。

## 最小尺寸与发现的小缺口

通过原生系统菜单大小调整，分别压至WPF声明的最小宽1040/高680，截图可见区域为1028×674（窗口非客户区/捕获边界与逻辑尺寸分开）。[最小摘要](evidence/20261028/equipment/minimum-summary.png)同时保留五行、原JSON与滚动条；[侧栏](evidence/20261028/equipment/minimum-sidebar.png)实际滚动到底，捕获和远端信息按钮可见。没有把最小窗口只编译当GUI通过，也不把这次操作当不同DPI机器测试。

实机发现实例ID只保留前12字会让两个fixture实例显示相同前缀；完整tooltip原本可核对。根随后在Studio26cb768改为头7/尾8，中间省略，Release构建0错误/0警告。**本条截图为该最终缩写微调前的GUI；新头尾缩写尚未重新截图**。功能数据/空槽与上述最小布局已实测，最后格式的人工目检仍可补。

UIA仍会缓存上一段文本，截图显示空槽时树可能仍写铜刃；本条用新截图和状态JSON共同核查。没有读取或归档带认证token的session.json。

## 时序、安全与剩余项

真实时序见[记录器说明](QA_TOOL_LATENCY_20261028.md)及[JSONL](evidence/20261028/equipment/input-timing.jsonl)。按X关闭工具后，输入API已返回，但随后的刷新因窗口不存在失败；记录器正确保留unknown，不自动重试。另查窗口列表及进程确认工具/游戏均已退出。UI构建留下的MSBuild子节点30716经路径、启动时间及nodemode身份核对后仅结束该自有进程，没有全局停.NET或操作用户程序。

构建16秒/15秒，工具/游戏有界登记守护；本次预检独显52～53°C，温差余量34～35，未触发热停止或关机。CPU/Intel核显/SSD温度未知；游戏渲染仍报告Intel OpenGL，不能宣称整机保护完整。

仍未测：新字段在Release实际GUI、normal模式的新Inspect、多铜翼的GUI换序、损坏数据GUI、最终缩写新画面、其他机器/DPI/显卡、硬件键盘与声音实听。默认Release守卫至结局、美术/动画整体展示品质、参与者对照实验及人工Review仍未完成。267/76/8各自只证明对应检查范围。
