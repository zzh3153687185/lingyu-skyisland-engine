# 晨岛手持与身份只读诊断候选 · 2026-10-28

状态：INFRA / RESEARCH候选。依据为已批准工作台任务及运行摘要缺少实时手持/存档身份的实际QA问题；不增加玩法、装备槽、控制指令或存档字段。实现后仍须由根集中编译、测试及实机核查，本文不表示通过验收。

## 已读事实与取舍

- `DawnSession`实际攻击消费`_handSlot`对应库存槽，不能由“库存中有铜刃”推断已经手持。磁盘`SelectedSlot`只在保存时同步，也不能替代采样当时的`_handSlot`。
- `Equip(glider)`只将所选铜翼实例交换到库存中首个铜翼位置；`DawnSimulation.IsGliderFireTuned`读取首个库存铜翼的调校。没有独立`gliderEquipped`布尔。本候选报告消费者使用的选择规则和实例ID，不制造“已装备”状态。
- `RunKind=normal`与Debug/Release、`IsFixture`以及观察开关是独立信息，不能相互推导。

只追加诊断字段，保留原`inventory`、`runKind`、`checkpointId`、`ui`、飞行及存档逻辑。一次`Inventory.Capture()`同时供装备投影和诊断库存使用；投影仅复制标量，不修改捕获或真实库存，不引用可变物品/元数据对象。

## JSON契约

运行协议已有camelCase序列化，字段位于`inspectors.dawn`：

| 字段 | 来源与含义 |
| --- | --- |
| `saveId: string` | 当前`_save.SaveId`，不是进程sessionId或目录名 |
| `isFixture: boolean` | 当前`_save.IsFixture`，不从runKind猜测 |
| `buildConfiguration: string` | 本项目Debug/Release入口所用真实`DEBUG`编译符号，编译为`Debug`或`Release`；不从环境变量、runKind或路径猜测 |
| `equipment.selectedSlot: integer` | 当前`_handSlot`原值、0基；正常范围0..7，异常值仍保留供工具报警 |
| `equipment.heldItemId: string / null` | 选定快槽的真实物品ID；合法空槽为null。范围外或捕获槽数不足也安全返回null，工具必须结合selectedSlot区分坏数据 |
| `equipment.heldInstanceId: string / null` | 同一选中物品的实例ID；材料没有实例ID，null不表示没有物品 |
| `equipment.flightGliderInstanceId: string / null` | 捕获中首个`dawn.glider`的实例ID；null只表示没有可报告ID，不单独证明没有铜翼 |
| `equipment.flightGliderSelection: string` | 固定`first-inventory-instance`，描述现有消费者，不是独立装备开关 |

合法空槽含有效selectedSlot与显式heldItemId=null。旧协议没有equipment、字段错型、越界selectedSlot以及显式null不是同一个情况，工具侧分别显示未知/数据问题。短于所选槽的异常库存只做安全null降级，单独equipment契约不能证明库存长度有效；当前真实游戏通过既有库存/存档校验，不将测试里的不完整捕获当可加载存档。只读投影返回不可变record，持有字符串和整数；原捕获后续变化不会反向更改已产生的投影。

## 评议与验证范围

该方案能直接回答“哪份档、何种编译、是否夹具、现在拿什么”，同时保留库存原文供核查；与R04携带/手持混淆和R18末次/实时混淆一体。它不提供自动战斗、暂停或改档能力，也不把慢速Debug观察当普通Release节奏通过。当前消费者和装备提示的既有命名没有在本次重构。

新增纯测试应覆盖：背包有铜刃但手持原木、切槽与旧投影隔离、合法空槽/越界及短库存、多个铜翼的顺序与真实`IsGliderFireTuned`选择一致、投影不修改捕获或真实库存、camelCase与null契约和当前构建符号。测试不初始化游戏窗口或图形设备。

未测：本次尚未编译/执行这些测试，未运行新Inspect或GUI；实际手持切换、普通/开发模式、Debug/Release、退出末帧及旧版本兼容需要根补充证据。没有声称诊断字段已经改善参与者效率，也没有新的普通通关结果。
