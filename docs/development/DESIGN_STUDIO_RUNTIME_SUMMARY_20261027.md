# 工作台只读运行摘要候选

状态：INFRA / RESEARCH 候选，代码与测试已写，**本轮没有运行 dotnet、测试或 GUI**。用户电脑正在使用，根任务承诺低负载，验证交给后续远端 CI 与实际界面验收；不能写成测试通过或完成交付。

## 依据与最小范围

主任务已经批准只读摘要，研究问题为 R03 模式混淆、R04 携带不等于手持、R05 旧 UI 树、R07 读错会话。实施起点 Studio `a170c25`；安全守护和配置 reader 由其他任务持有，本子任务不修改它们、工程引用、CI、进度或命令协议。

实际读取的历史证据是 `C:/AuraEngineStudio/.dev-studio/sessions/20261025-230142-000bfd8d432749e7b0e93b7409514cb3/state.json`：`status=exited`，但 `inspectors.dawn.inputMode=Flight`、`flight.flying=true`；因此退出末帧不能被当成现在飞行。其后 `20261025-231500-4649aa192f8f4ca996614b64f5c10c18/state.json` 同样已经退出，旧版也没有新 `ui` 或手持字段。这些是历史文件证据，不是当前进程或 GUI 正常的证明。

只在原“运行数据”页顶部放五个换行文本块，下面仍为可复制的原始 JSON。原 FPS、内存与场景卡保留；不添加编辑器、命令、手动调参或新采样器，不改变500ms定时器。

## 五行内容及事实来源

1. **会话**：Controller 的当前版本、会话目录短名和实际进程 PID/运行状态/退出码，与 `state` 的 runtime sessionId、报告 PID、诊断状态并列。完整会话目录在 tooltip。目录名后缀不是 runtime sessionId，不做此类相等判断。
2. **时效**：UTC 发布时间与固定当前时间之差。运行中只报告年龄，不自定“几秒就卡死”。未来时间显示时钟异常；缺失/错误时间为未知。进程退出或诊断明确结束时标“末次数据”，清实时指标，仍保留原始数据可核查。
3. **模式**：`RunKind` 的普通/开发标记独立于 `ui.qaObservation.enabled/paused`；后两项使用可空布尔，缺失或 null 不等于 false。normal 不证明 Release、无观察或已通关。构建配置和 IsFixture 尚未由当前 Inspect 报告，明确说明未报告。
4. **操作**：只转述 `inputMode` 与新只读 `ui.overlay/hasFocus/worldTimeFlow/awaitingInputRelease`。退出时标“末次操作”；不根据缺字段猜测失焦、暂停或世界仍在推进。旧版本没有 `ui` 时逐项显示未提供。
5. **手持与装备**：当前 Inspect 不输出实时 `_handSlot`、实际手持实例或独立装备字段；模型的 inventory 也不含选中槽。本行固定明确“本版本未提供”，不从背包铜刃/铜翼或磁盘 SelectedSlot 反推实时装备。

无诊断协议、无会话、不支持的 schema、不完整根结构、PID不符或实际 PID 未提供时，不采用其指标或 Dawn 模式。身份错误的原始 JSON 仍可核查。字段类型错误只降为未提供并显示警示，不让整页抛错。

## 文件

- `AuraEngine.DevStudio.Core/RuntimeSummary.cs`：纯投影，输入仅 `JsonElement?`、`RuntimeControllerContext` 与 `nowUtc`，不访问文件、进程、环境或网络。
- `AuraEngine.DevStudio/MainWindow.cs`：运行数据页五行、读到新会话/无数据/读取异常时清旧指标，使用纯投影取代不检查类型的指标转换。原 JSON 保留，计时器及命令路径不变。
- `AuraEngine.DevStudio/StudioController.cs`：仅增加本控制器持有进程的只读 `ProcessId`。
- `AuraEngine.DevStudio/Strings.resx`：摘要及未知/末次/身份警示文案。
- `AuraEngine.Test/StudioRuntimeSummaryTests.cs`：13项无窗口、无游戏的纯投影测试，固定 UTC 当前时间；根审补缺失/空版本与会话身份，以及未知/未来时间不显示实时指标。
- 本说明。

## 检查与未测

已写的测试覆盖：退出残留飞行；诊断已结束而进程仍在的两个独立事实；目录不等于runtime ID；新会话空数据不沿用旧投影；PID/版本不符与缺 PID；UTC时区等价、未来时间；缺/坏时间；normal/developer与观察开关独立组合；缺/null/错型观察；未知schema/根/模块错误/数值错型；无协议与无会话；背包物品不推断手持、不修改输入。

**以上测试未执行；没有编译结果。** 本轮仅完成资源 XML/唯一键/引用与差异空白等静态核对，不把静态阅读当作 GUI 或自动检查通过。根任务可在远端 CI 编译运行这些测试。

根后续验证：远端40359298810（PR head2559663、checkoute0070418d98f5c1c6a730e565fe4fa5b436f882d）Release构建及68/68通过，其中运行摘要13例通过。根审额外要求空版本/会话不能作为已核身份，未知或未来时间不能显示实时指标。前段“未执行”描述编写时点，现有结果仅证明编译和纯投影；下列GUI仍未验收。

后续 GUI 必须实际核查：五行与原 JSON 在常用窗口和最小1040×680尺寸均可读；新会话等待时旧指标清空；退出后仍保存旧 Flight 原文但明确末次；进程/诊断状态差异同时可见；旧 Inspect 没有 ui 时显示未提供。还需新截图、当前会话文件和发布时间交叉核查，不以摘要或 UIA 树单一通道证明 GUI 已刷新。

没有读取 `session.json` 或凭据，没有启动/停止游戏、播放声音、控制桌面、运行本机 dotnet、提交或推送。此候选只提高人工核实可读性，尚未获得实际参与者对照实验或效率改善结论。
