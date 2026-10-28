# 截图尚未结束时的显式失效

2026-10-28，Issue #9 / Draft PR #10。代码审查发现：旧`invalidate()`只清空current，若截图或输入后刷新仍在await，迟到的结果会再次写回current，丢失调用者的失效意图。本例是静态发现并用受控Promise复现的竞态，不归因于之前普通档死亡。

最小修复在记录器内增加失效代次。每次观察/输入启动时记代次，返回时一致才接受为下次输入依据；`observationUsable`记录捕获完成时是否接受。显式作废后的迟到画面仍可供核实，但current保持空，下次必须新cell重新观察。已发出的一个输入不会被撤回，刷新也不省略；没有取消系统输入或实时暂停游戏的能力。

本机Node16/16通过：原14项保持，新增两项精确覆盖“observe pending时作废”和“已发一次输入、refresh pending时作废”。分别验证迟到结果不准再输入、输入计数仍0/1、没有重试，新观察能恢复正常操作。CI会使用相同入口，远端另核。

## 真实API补验

启动既有Studio QA03自包含工具，仅工作台、没有游戏/构建。使用当前记录器包装官方sky：

1. 从唯一返回窗口选中工具，在一次observe尚未返回时显式invalidate；结果为`observed`且`observationUsable=false`，确切捕获仍保留。
2. 新cell重新observe，结果`observationUsable=true`；[画面](evidence/20261028/capture-invalidation/fresh-tool.png)。没有在失效坐标上尝试真实输入；拒绝旧state的安全负例只在假sky测试中执行。
3. 根据新画面点击原生X，API返回、刷新失败；记录false/unknown且不重发。监督器持真实句柄核工作台ExitCode0、非强停、守护自然退出0。

[原始3条记录](evidence/20261028/capture-invalidation/input-timing.jsonl)、[进程身份](evidence/20261028/capture-invalidation/studio-owned.json)、[退出](evidence/20261028/capture-invalidation/studio-exit.json)。监督器复用字段GameStarted/GameExited在本例指其目标工作台进程，不表示启动了游戏。工具二进制为QA03/a7b66e4，新增逻辑在外部JS记录器；不冒称新WPF构建或游戏功能测试。

预检独显43°C、可用RAM约4.18GiB，CPU/Intel/SSD温度未知；约71秒有界工具进程已结束，没有常驻/开机项/风扇或电源修改。真实刷新中断的外部人工输入、其他平台及多人误操作复现仍待；该修复不保证当前屏幕一直静止，后续再次失焦/改布局仍须作废和重观察。
