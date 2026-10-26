# 本次任务主机预检与有界守护

这是已批准的INFRA候选，不是硬件安全保证。只覆盖能可靠读到的NVIDIA温度模式/阈值、C盘剩余空间和可用RAM；CPU、Intel核显和SSD温度目前明确unknown，不能覆盖电池鼓包、液体、风扇堵塞、通风/床被/充电器等物理环境。此前游戏曾报告Intel OpenGL驱动，实际图形负载可能在核显；独显47°C/0%不能保护这部分负载。高负载、UI报错、缺CPU温度或磁盘低容量都不是关机证据。内核/驱动自身保护仍是独立机制，脚本不能替代它。

依据：[NVIDIA Temperature](https://docs.nvidia.com/deploy/nvidia-smi/index.html#temperature)说明T.Limit是下降的摄氏温差余量，不是绝对温度；[Windows shutdown](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/shutdown)说明正的`/t`隐含`/f`。本脚本唯一关机计划为`shutdown.exe /s /t 0`，没有`/f`。普通关机可能被未保存的应用阻塞，不承诺机器一定关掉。

## 使用与默认动作

PowerShell7，无新依赖、不需要管理员安装。先预检（只读探测，输出JSON及独立日志）：

```powershell
pwsh -NoProfile -File scripts/Invoke-HostSafety.ps1 -Mode Preflight -DryRun
```

退出0只表示本次可读指标未达到停任务条件，输出仍是`limited-coverage`；关键GPU/系统探测失败为`unknown`退出10，发现当前热/资源不足为20。不要把这些结果写成“全部硬件安全”。CIM和nvidia-smi每个子探测有5秒上限，失败/超时不记正常。CPU/SSD温度缺失保留unknown；AC/电池读不到是null。

守护必须显式登记本任务进程，最多8项，JSON数组每项含`Pid`、`ExecutablePath`绝对路径、`StartTimeUtc`（对应`Process.StartTime.ToUniversalTime().ToString('o')`）。不按名称搜索、不接管用户程序，不递归杀子进程；每个需停止的本任务子进程也须登记。启动后新产生的子进程不自动纳管。

```powershell
pwsh -NoProfile -File scripts/Invoke-HostSafety.ps1 -Mode Watch -ProcessesFile <本次登记JSON> -GpuId <稳定GPU-UUID> -DurationSeconds 900 -DryRun
```

默认15秒间隔、最多900秒一轮（可显式15～3600秒），不是计划任务、服务或Codex automation。窗口结束/异常/Ctrl+C时也尝试停止已登记负载，避免守护结束后仍留下任务运行；因此不要登记需保留的用户程序。每次复核PID+完整exe路径+StartTime，打开并持有同一进程handle后才停止，PID复用/权限不足/身份不符一律不杀。停止本任务可能丢失其未保存进度，重负载前应先保存。

尚未自动接入全部GUI启动入口。后续AI运行游戏或构建时，须先预检并显式登记本任务守护；CPU/核显温度不可读时，仅安排有界短任务，不据独显正常安排无限无人值守压力。脚本退出后没有持续保护，重新启动负载必须重新预检。

实际停止需去掉`-DryRun`；默认依然不关机。只有本次显式`-AllowEmergencyShutdown`才可能请求关机；不得把该授权写成持久默认，也不应无人审查沿用上次参数。本轮开发/测试禁止真实关机，未执行真实stop。

## 决策与边界

- GPU以UUID锁定。只认单一且合理的legacy绝对温度+绝对slow/shutdown阈值，或当前relative T.Limit+relative slow/shutdown阈值；有MaxOperating relative阈值则优先在其处停负载。target温度永不当关机线。身份/模式/阈值改变清连续计数；缺失、N/A、无效、陈旧、重复时间戳或混杂模式不产生温度动作。
- 当前例子绝对47°C、relative margin40、Shutdown margin-12、Slow margin-2、MaxOperating margin0正常无温度动作；比较的是40和0/-12，而不是47和-12。负margin合法且越负越热。
- 同一可靠热阈值连续2次或RAM<1GiB/C盘<5GiB连续2次，仅停止登记任务。资源不足本身绝不关机；unknown不当作达到阈值。
- 仅在登记负载全部确认停止、冷却至少30秒后，同一可靠GPU shutdown阈值仍连续3次达到，且当次授权开启，才请求普通系统关机。未确认停止/身份不符阻止这一步。DryRun永不执行停进程或关机。
- 守护只保护显式登记负载，不能暂停AI对话或阻止外部再次启动程序。协调者必须遵守停止结果和本轮时限，不在守护到期后继续重负载。

日志位于`.dev-studio/host-safety/<本次GUID>.jsonl`。只记录所测数据、unknown原因、决策和确切动作结果；没有后台常驻或自动续跑。未知覆盖下只安排有界短任务，不能凭独显正常允许无限无人值守压力。尚未自动接入全部GUI入口，后续AI运行重负载前必须显式调用并登记本次进程；本脚本不会改全局策略。对磁盘健康/历史事件，本脚本不宣称覆盖；先前Healthy/无事件不等于以后安全。

## 验证

2026-10-26：`pwsh -NoProfile -File scripts/Test-HostSafety.ps1` 退出0，27项断言通过。纯mock决策/身份测试，加一个仅睡眠子探测的超时验证；不杀登记负载，不运行shutdown。覆盖relative47/40/-12、legacy临界、多次/恢复、缺失/N/A/负余量/陈旧/重复时间戳/混杂/身份/复用、资源不足、冷却、授权和无force参数。

同日18:29执行 `pwsh -NoProfile -File scripts/Invoke-HostSafety.ps1 -Mode Preflight -DryRun`，退出0：NVIDIA45°C、relative42、Stop0/Shutdown-12，C盘约15.04GiB、可用RAM约2.18GiB，AC在线/电池94%；无停任务或关机动作。结论为`limited-coverage`，CPU/Intel核显/SSD温度仍unknown。日志`.dev-studio/host-safety/8370fa2da3d1431b9a92c8328f35d22a.jsonl`。此时读数不是对后续运行的保证。

未测：Watch完整运行生命周期、真实紧急停负载/关机、长时间守护、过热硬件、其他GPU/驱动版本、CPU/核显/SSD温度传感器。不要制造过热来验收。守护时限不含最后一次有超时限制的探针和逐个登记进程的退出等待；应为收尾额外预留时间。
