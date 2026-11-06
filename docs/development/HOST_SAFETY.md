# 本次任务主机预检与有界守护

这是已批准的INFRA候选，不是硬件安全保证。只覆盖能可靠读到的NVIDIA温度模式/阈值、C盘剩余空间和可用RAM；CPU、Intel核显和SSD温度目前明确unknown，不能覆盖电池鼓包、液体、风扇堵塞、通风/床被/充电器等物理环境。此前游戏曾报告Intel OpenGL驱动，实际图形负载可能在核显；独显47°C/0%不能保护这部分负载。高负载、UI报错、缺CPU温度或磁盘低容量都不是关机证据。内核/驱动自身保护仍是独立机制，脚本不能替代它。

依据：[NVIDIA Temperature](https://docs.nvidia.com/deploy/nvidia-smi/index.html#temperature)说明T.Limit是下降的摄氏温差余量，不是绝对温度；[Windows shutdown](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/shutdown)说明正的`/t`隐含`/f`。本脚本唯一关机计划为`shutdown.exe /s /t 0`，没有`/f`。普通关机可能被未保存的应用阻塞，不承诺机器一定关掉。

## 使用与默认动作

Watch会在每轮采样前检查登记PID是否全部已经退出；若未发生安全决策停任务，全部退出时记录`targets-exited`并正常结束，不继续空采样到时限。仍有进程存在、PID被复用或状态不可读时继续守护，直到原有停止条件或时限；不会把身份不符当成已停止。检查间隔及探针超时仍会影响发现退出的延迟。该退出0只代表守护自己的生命周期正常，不表示被监测游戏/构建成功；调用者仍应持有自己启动的Process并另存实际ExitCode。

手动收尾须复用`Stop-HostSafetyProcess`并检查返回值；不要把JSON读回的DateTime与格式化字符串直接比较后就记为清理成功。该函数保留进程handle并核PID/路径/UTC ticks，只停止准确登记的本任务进程。日志中应区分守护自然结束与协调者在目标退出后显式清理。

PowerShell7，无新依赖、不需要管理员安装。先预检（只读探测，输出JSON及独立日志）：

```powershell
pwsh -NoProfile -File scripts/Invoke-HostSafety.ps1 -Mode Preflight -DryRun
```

退出0只表示本次可读指标未达到停任务条件，输出仍是`limited-coverage`；关键GPU/系统探测失败为`unknown`退出10，发现当前热/资源不足为20。不要把这些结果写成“全部硬件安全”。CIM和nvidia-smi每个子探测有5秒上限，失败/超时不记正常。CPU/核显/SSD温度缺失保留unknown；AC/电池读不到是null。

守护必须显式登记本任务进程，最多8项，JSON数组每项含`Pid`、`ExecutablePath`绝对路径、`StartTimeUtc`（对应`Process.StartTime.ToUniversalTime().ToString('o')`）。不按名称搜索、不接管用户程序，不递归杀子进程；每个需停止的本任务子进程也须登记。启动后新产生的子进程不自动纳管。

```powershell
pwsh -NoProfile -File scripts/Invoke-HostSafety.ps1 -Mode Watch -ProcessesFile <本次登记JSON> -GpuId <稳定GPU-UUID> -DurationSeconds 900 -DryRun
```

默认15秒间隔、最多900秒一轮（可显式15～3600秒），不是计划任务、服务或Codex automation。窗口结束/异常/Ctrl+C时也尝试停止已登记负载，避免守护结束后仍留下任务运行；因此不要登记需保留的用户程序。每次复核PID+完整exe路径+StartTime，打开并持有同一进程handle后才停止，PID复用/权限不足/身份不符一律不杀。停止本任务可能丢失其未保存进度，重负载前应先保存。

参数/登记校验失败时守护尚未建立，调用方必须自行清理其启动的程序，不能把退出当作已经接管。有效登记后的日志目录或采样异常会进入同一清理路径；日志可写时记录`guard-error`及`guard-ended`，日志不可写时会在输出中警告且保留失败退出码。强制杀死守护进程、系统崩溃或断电不能保证执行`finally`；Ctrl+C尚未实测。必须检查每项最终结果，`identity-mismatch`/`unverified`/`stop-timeout`不表示任务已停止。

尚未自动接入全部GUI启动入口。后续AI运行游戏或构建时，须先预检并显式登记本任务守护；CPU/核显温度不可读时，仅安排有界短任务，不据独显正常安排无限无人值守压力。脚本退出后没有持续保护，重新启动负载必须重新预检。

实际停止需去掉`-DryRun`；默认依然不关机。只有本次显式`-AllowEmergencyShutdown`才可能请求关机；不得把该授权写成持久默认，也不应无人审查沿用上次参数。真实关机本轮始终禁止；生命周期测试只停止测试自身启动的隐藏睡眠子进程，不停止用户程序或真实工作负载。

## 决策与边界

- GPU以UUID锁定。只认单一且合理的legacy绝对温度+绝对slow/shutdown阈值，或当前relative T.Limit+relative slow/shutdown阈值；有MaxOperating relative阈值则优先在其处停负载。target温度永不当关机线。身份/模式/阈值改变清连续计数；缺失、N/A、无效、陈旧、重复时间戳或混杂模式不产生温度动作。
- 当前例子绝对47°C、relative margin40、Shutdown margin-12、Slow margin-2、MaxOperating margin0正常无温度动作；比较的是40和0/-12，而不是47和-12。负margin合法且越负越热。
- 同一可靠热阈值连续2次或RAM<1GiB/C盘<5GiB连续2次，仅停止登记任务。资源不足本身绝不关机；unknown不当作达到阈值。
- 仅在登记负载全部确认停止、冷却至少30秒后，同一可靠GPU shutdown阈值仍连续3次达到，且当次授权开启，才请求普通系统关机。未确认停止/身份不符阻止这一步。DryRun永不执行停进程或关机。
- 守护只保护显式登记负载，不能暂停AI对话或阻止外部再次启动程序。协调者必须遵守停止结果和本轮时限，不在守护到期后继续重负载。

日志位于`.dev-studio/host-safety/<本次GUID>.jsonl`。只记录所测数据、unknown原因、决策和确切动作结果；没有后台常驻或自动续跑。未知覆盖下只安排有界短任务，不能凭独显正常允许无限无人值守压力。尚未自动接入全部GUI入口，后续AI运行重负载前必须显式调用并登记本次进程；本脚本不会改全局策略。对磁盘健康/历史事件，本脚本不宣称覆盖；先前Healthy/无事件不等于以后安全。

## 验证

2026-10-28：新增全部目标退出后的有界收尾，28项决策/身份检查及19项真实低负载生命周期断言通过；自然非零退出、部分退出和启动前退出均有原始回执。详见[本轮QA](QA_HOST_SAFETY_EARLY_EXIT_20261028.md)。这是守护生命周期的验证，不是游戏成功或硬件过热保护的验收。

2026-10-27：`pwsh -NoProfile -File scripts/Test-HostSafety.ps1` 退出0，28项断言通过。纯mock决策/身份测试，加一个仅睡眠子探测的超时验证；不杀登记负载，不运行shutdown。覆盖relative47/40/-12、legacy临界、多次/恢复、缺失/N/A/负余量/陈旧/重复时间戳/混杂/身份/复用、资源不足、冷却、授权和无force参数。新增JSON往返后的时间精度回归：PowerShell可能将`StartTimeUtc`反序列化为`DateTime`，身份检查现在直接转换并比较UTC ticks，不再隐式字符串化而丢失小数精度。

2026-10-26 18:29执行 `pwsh -NoProfile -File scripts/Invoke-HostSafety.ps1 -Mode Preflight -DryRun`，退出0：NVIDIA45°C、relative42、Stop0/Shutdown-12，C盘约15.04GiB、可用RAM约2.18GiB，AC在线/电池94%；无停任务或关机动作。结论为`limited-coverage`，CPU/Intel核显/SSD温度仍unknown。日志`.dev-studio/host-safety/8370fa2da3d1431b9a92c8328f35d22a.jsonl`。此时读数不是对后续运行的保证。

生命周期验证入口为`pwsh -NoProfile -File scripts/Test-HostSafetyLifecycle.ps1`。它将真实脚本复制到忽略目录下的本次GUID目录，仅在副本把采样替换为明确unknown或显式异常；生产脚本没有测试温度入口。不会调用NVIDIA/CIM或请求关机，测试进程全部隐藏、低负载，仅睡眠；测试退出负责清理自己持有的子进程handle。日志和副本保留在`.dev-studio/host-safety/lifecycle-<GUID>/`供核对。

2026-11-01 增加受控 QA 入口 `scripts/qa/Invoke-GuardedProcess.ps1`：先单独完成安全预检，准备全新且为空的输出目录，再传入可执行文件、工作目录、输出目录的绝对路径，以及进程参数数组。它启动并登记自己拥有的进程，清除继承的 `AURA_*` 环境变量，启动 Watch 并在进程退出后以带限轮询等待守护结束。调用示例：

```powershell
& ./scripts/qa/Invoke-GuardedProcess.ps1 -Executable $exe -WorkingDirectory $work -OutputDirectory $emptyDir -ProcessArguments @('--content-mode','dawn') -DurationSeconds 300 -IntervalSeconds 15
```

Job 入口目前无条件拒绝 `-AllowEmergencyShutdown`，即使显式传入也会在启动任何负载前报错：Watch 只能确认登记的启动器，无法独立核实整个 Job 均已停载，因此不能据此允许关机。上文独立 Watch 的关机逻辑仅适用于它能够逐一登记和核验的目标，不适用于该进程树场景。`result.json` 记录进程退出码、是否由调用器强制停止、守护结果和错误；`watch` 子目录保留采样和动作日志。正常等待超时返回 `ObservationPending`，不会仅因超时杀死 Watch；必须停止新增负载并继续观察。若 Watch 的输出或日志超限/损坏而不可靠，调用器仅在持有的私有 Job 已确认无进程且句柄已关闭后，才尝试终止自己持有的 Watch，并标记冷却观察未完成；无法核实 Job 已清空时不以此杀 Watch，也不宣称安全。操作系统或会话外部终止进程仍可能中断观察。Watch 本身只探测 C 盘余量，重负载前仍需检查实际资源所在的 D 盘。独立测试为 `scripts/qa/Test-GuardedProcess.ps1` 与 `scripts/qa/Test-HostSafetyCoordinator.ps1`，只启动本测试登记的低负载进程（包括短暂有界的输出超限注入），以隔离副本模拟采样，不发出关机命令。旧 `.dev-studio/qa` 下 20 秒后强停守护的历史包装只保留作证据，不得复制复用。

2026-11-01 进程树保护候选：受控入口不再先直接启动负载。它启动一个受控、阻塞等待的启动器，将其分配给只属于本次调用的匿名 Windows Job，启用关闭 Job 句柄时终止成员；核实归属、Watch 的首条完整采样及未要求停载后，才通过私有管道允许执行目标。采样指标为 unknown 时仍按 unknown 记录，不能据此声称硬件安全。常规 `CreateProcess` 创建的子孙默认加入该 Job。运行期间调用器另行读取 Watch 的停载、错误和采样信号；日志持续不可读或采样停滞时也尝试停止本次 Job。停载、调用器异常或正常根进程退出后，调用器检查并停止剩余 Job 成员；清理查询或停止失败时先请求关闭 Job 句柄，再等待输出及 Watch。自身进程退出时操作系统关闭其 Job 句柄。Job 分配或首条采样无法验证时不释放目标。`registered.json` 记录 Watch 监控的启动器身份，`target.json` 记录真实目标身份，`result.json` 记录 Job 分配与已能取得的清理结果；句柄关闭调用完成不等于已经独立验证所有工作均已停止。

**尚未解决的安全限制：**调用器自身卡死且仍持有 Job 句柄时，Watch 只能尝试停止登记的启动器，不能保证其他 Job 成员停止；若两者卡死、系统调用无响应、文件系统或系统故障，亦无全树停载保证。不得依赖此候选进行无人值守的多进程高负载。调用器与启动器的每路标准输出/错误改为最多保留 131072 个字符，超限后继续排空管道并报错触发 Job 停载；截断不是成功，日志仍只在结束后写入。调用器对 Watch JSONL 每次最多读取 262144 字节，仅在文件变化时重新解析；超限或持续无法解析则停载。读取不是增量解析，长时间性能、极端文件增长、系统故障和 Watch 自身继续写日志仍未验证，不代表 Watch 输出文件有全局硬上限。

适用范围必须明确：Windows Job 不是全机进程追踪器，WMI `Win32_Process.Create` 创建的进程、事先存在的编译服务器或由其他服务代表发起的工作未必属于 Job；禁止把这些外部进程算进已受控范围。Windows 对子进程归属与 Job 句柄的规定见 [Microsoft Job Objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects)。构建须尽量关闭服务器复用，并核对实际子进程与输出；仍不能声称所有外部服务负载均能停载。CPU、核显、SSD 温度缺失、D 盘容量监测、真实高温与关机也不因本修改得到解决。

隔离测试（见 `scripts/qa/Test-GuardedProcess.ps1`）使用独立低负载睡眠进程：模拟安全停载后，私有 Job 中的两级后代退出，Job 外的测试控制进程仍存活；模拟分配失败时负载未启动；模拟调用器自身被终止时 Job 内三级进程退出、Watch 自然结束。测试不制造真实高温或发送关机指令，不替代实际游戏、构建、打包、其他 Windows 环境及人工 Review。

本次候选在 2026-11-01 的隔离回归通过 36 项断言，日志位于 `.dev-studio/host-safety/guarded-caller-f29f9e866a33471e9fc5292462bb801a/`。回归还模拟首样本过热、低资源、缺失、格式错误、过期，Watch 无法结束启动器，以及 Job 查询或终止出错。未测试调用器自身持续卡死、真实设备危险条件或真实关机，不能据此视为无人值守安全验收。

2026-10-27本轮最终执行退出0、11项通过：入口超过8项拒绝；两组15秒Watch分别验证正常到期仅停准确登记进程、错误StartTime不停止、DryRun保留；采样异常和日志目录初始化失败仍清理准确登记进程；可写JSONL记录原因与最终真实结果；最终无自有helper/watch残留。证据目录`.dev-studio/host-safety/lifecycle-56b376fb682b4070af070b750af1e90b/`。首轮验证揭示时间精度导致的错误拒绝，已用上述修复及28项模拟断言覆盖；没有误停其他进程。

未测：真实热/资源触发的紧急停工作负载、真实关机、长时间守护、Ctrl+C、过热硬件、其他GPU/驱动版本、CPU/核显/SSD温度传感器。不要制造过热来验收。守护时限不含最后一次有超时限制的探针和逐个登记进程的退出等待；应为收尾额外预留时间。

2026-11-01 输出上限候选：隔离回归含目标 stdout/stderr 超限和后代停载共 42 项通过，记录 `.dev-studio/host-safety/guarded-caller-70ba8a22cf474516b220bd72d5392efa/`；另用定向轮次覆盖 Watch stdout 与损坏并超限的 JSONL，两种情况停止 Job，含基线和 crash 检查共 12 项通过，记录 `.dev-studio/host-safety/guarded-caller-dd2486c4f7b34407bdd983307bda4749/`。两轮检查有重叠，不应相加；曾出现定向夹具缺少 normal 基线导致 crash 测试失败，已补基线后重跑。未实际运行游戏或构建、未模拟真实温度、卡死或关机，仍不可宣称无人值守安全。

首样本之前若已有停载、守护错误、守护结束、目标退出或关机请求记录，拒绝启动；放行前再次检查 Watch 进程仍在，但读取日志与发送启动信号之间不是原子操作。运行中的样本时间必须可解析、处于允许年龄且递增；系统 UTC 时钟回拨可能触发保守停载，不能凭旧样本继续。

2026-11-01 安全边界补测：隔离夹具在有效 sample 后写入停载、错误、结束、目标退出、关机请求记录，均未释放负载；含基线及崩溃检查 16/16，记录 `.dev-studio/host-safety/guarded-caller-fb4f3a8adca84d788d40aef8e50d93a4/`。另在目标及其后代实际启动后，注入 Watch 输出/日志超限、过期/未来/格式错误/倒退时间戳；均停止该测试 Job，目标身份损坏也保留故障结果。含基线 22/22，记录 `.dev-studio/host-safety/guarded-caller-cfa2fc2df4b4456097427bf59914c789/`；检查之间有重叠。等待期间若 Watch 变得不可靠，只有在该私有 Job 已核实清空并关闭后才能尝试终止调用器持有的 Watch，结果显式标记 `TerminatedUnreliable`、冷却观察未完成；无法核实清空则不杀 Watch，按实际状态记录 `ObservationPending` 或退出，并禁止启动新负载。系统时间回拨可能按保守策略停止；文件读取与释放信号仍非原子，不提供无人值守保证。

新增 `WatchJournalComplete` 将 Watch 进程退出与日志结构完整性分开：首条必须为 `start`，记录的 RunId 一致，正常结束末条必须为 `guard-ended`；即使 Watch 退出码为 0，缺终结或混入错误 RunId 也标为观察不可验证并返回错误。该字段仅表示检查过的日志结构，不证明温度覆盖、冷却充分或设备安全。启动前和冷却期持续畸形日志会在确认 Job 已清空后结束失效 Watch；记录中分别说明观察不完整。日志异常宽限使用单调 Stopwatch，样本 UTC 时间用于时效与递增校验，UTC 回拨可能保守停载。日志读取与启动信号仍不是原子操作。

RunId/终结结构版定向隔离回归 28/28，含正常退出、模拟热停与冷却、启动/冷却畸形日志、错误 RunId、缺终结及运行中缺字段等；记录 `.dev-studio/host-safety/guarded-caller-2fd99fa0686a484ba0c6410234317110/`。其后将解析宽限改用单调计时，需以之后的回归为准。首次热停回归曾暴露调用器对单次热读数过早停载、导致 Watch 提前退出的问题，已改回遵循其明确的 `StopTask` 决策并复测。

采用单调时钟后的末轮定向回归 13/13 通过，覆盖启动前持续畸形、冷却期持续畸形、运行期 Watch 日志超限、正常基线与 supervisor 退出；记录 `.dev-studio/host-safety/guarded-caller-17c6d898dc324be9909a0e5e3574602c/`。该轮与其他轮次存在重复；没有模拟系统时钟回拨，也未验证长时间、真实硬件危险或自动关机。
