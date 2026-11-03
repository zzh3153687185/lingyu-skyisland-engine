# 守护随登记任务退出而结束

2026-10-28，开发工作台候选补验。本轮Release游戏已退出后，临时协调命令仍因把JSON DateTime与格式化字符串直接比较而未关掉守护；实际重新检查发现后，复用已有`Stop-HostSafetyProcess`清理。问题发生在临时调用方，既有模块UTC ticks身份核验没有回退。

最小改动为`Invoke-HostSafety.ps1`在每轮采样前只读检查登记PID。只有全部已经退出才记录`targets-exited`并结束，仍执行原finally逐项记录。任何PID仍存活（包括复用）、查询未知或仅部分退出，都继续到原有停止条件或时限；不新增停机阈值或关机授权。不在所有目标退出后继续启动NVIDIA/CIM探测，也不增加常驻或启动项。

本机执行：

```powershell
pwsh -NoProfile -File scripts/Test-HostSafety.ps1
pwsh -NoProfile -File scripts/Test-HostSafetyLifecycle.ps1
```

前者28项通过，后者19项通过（原11+新增8）。生命周期测试使用生产脚本的隔离副本，只把硬件采样替换为明确unknown/异常/模拟热数据；所有helper和watch都是测试自身启动并持有句柄的隐藏低负载进程，无游戏/编译器/用户进程/关机。

| 新场景 | 实际结果 |
| --- | --- |
| 安全决策主动停helper | 模拟热数据只停自有helper，随后继续监测到原15秒时限；无提前结束或关机请求；[回执](evidence/20261028/host-lifecycle/safety-stop.jsonl) |
| 一个helper自然退出7 | Watch早于15秒时限结束、自己的ExitCode为0；helper真实ExitCode仍7；日志[targets-exited及already-exited](evidence/20261028/host-lifecycle/early-exit.jsonl) |
| 一个退出、一个仍运行 | 没有提前结束，15秒到期仅停止仍属本次的准确helper；[逐项结果](evidence/20261028/host-lifecycle/mixed-exit.jsonl) |
| 启动守护时目标已退出 | 立即结束，没有sample记录，也没有伪记stopped；[原始日志](evidence/20261028/host-lifecycle/already-exited.jsonl) |

原有错误StartTime/DryRun/超过8项/采样异常/日志目录失败/准确清理检查继续通过，最终无测试helper或watch残留。完整隔离目录`.dev-studio/host-safety/lifecycle-dbc75d646b5545088a507315cda8977c`；脚本测试自身还保留了真实句柄和ExitCode，避免凭“进程不在”猜成功。

Watch退出0是守护的结果，不能当作游戏/构建成功。新轮询最多受采样间隔、已有探针超时及逐项退出等待影响；不是瞬时退出，也没有扩大硬件覆盖。强杀守护/崩溃/断电、真实过热与整机传感器仍未验证。CPU/Intel核显/SSD温度未知，长时无人值守及所有GUI入口自动接入仍待。候选保留人工Review，不自动合主线。
