# 工作台状态轮询与共享文件 IO 修复候选

状态：候选已整合。统一Debug/Release各0错误20既有警告、各203 CI分类通过（含本项4例）；新Release工作台两次完整资料恢复与导航/停止GUI已测，未再观察state.write错误。长期压力和具体外部占用者仍未知，不能宣称所有权限错误消除。

## 证据与纠正

会话 `20261021-042224-5fc04c882b564d97b2a5cb4a6eaf72d1` 的真实 `logs.jsonl` 在 04:22:51 UTC 记录 `UnauthorizedAccessException`，堆栈精确指向 `DevelopmentRuntime.WriteAtomicBytes` 的 `File.Move(temporary, path, true)`。同会话后来 `state.json` 持续更新为 running；故 `lastError` 是保留的历史错误，不能单凭它声称运行时持续无法写状态。

实际 Studio 读函数已包含 `FileShare.ReadWrite | FileShare.Delete`，并非遗漏 Delete 共享。读端缺少对暂时 `UnauthorizedAccessException` 的重试；它不继承 `IOException`。写端没有有限重试和 finally 临时文件清理。

目前没有证据识别造成那一次替换拒绝的具体外部句柄或进程；不能断言是 Studio 自身读句柄。候选采用已有目标的专用替换 API 并处理短暂共享冲突，持续权限错误依旧失败并记录，而非保证任何占用下都能成功。

最初 sky UIA tree/document_text 连续返回 04:22:25 的 starting/fps 0，曾被误判为产品界面不刷新。Root 随后用真实截图核对：工作台已经显示运行中、142.9 FPS，JSON 更新时间 04:28:20。由此确认旧值来自 sky UIA 缓存，产品刷新实际正常。未构建的 MainWindow 调度加固已全部撤回，文件保持原样；本项不宣称修复产品定时器，也不把自动化读取缓存写成产品故障。后续 WPF QA 使用新截图核对实时内容与坐标。

## 最小修复

- `DevelopmentAtomicFile` 提取真实写入路径：唯一临时文件；已有目标用 `File.Replace`，首次用 Move；只对 Windows 访问/共享暂态最多再尝试两次，共等待 6ms。最终错误仍由原 PersistState 记录。finally 删除遗留临时文件，不改权限或非原子覆盖旧文件。
- `SharedDiagnosticJson` 提取真实 Studio 读取路径，保留删除共享与 512KiB 上界；暂时共享/访问冲突有限短重试。持续权限拒绝和超大数据仍显式上报，未就绪/无效 JSON 不变成错误游戏状态。
- StudioController 调用同一 Core 读取实现；测试直接用它与真实运行时 writer 竞争，不复制算法。
- 不修改 MainWindow 定时器、UI、日志轮询或调度逻辑；修复仅处理已记录的一次原子发布访问拒绝及相同共享边界。

## 真实文件回归（新增4例，Debug/Release均已通过）

1. 使用生产读端打开旧状态句柄且保持不关闭，真实 writer 替换；旧句柄仍见完整旧版，新读取见完整新版。
2. 120 次真实发布与三条实际读路径并发，核对每版头尾和 8KiB 内容一致，最终版可见，无临时文件遗留。
3. Windows 下外部句柄拒绝 Delete 共享时，失败不破坏目标且清临时文件；释放后可正常发布。
4. 缺失、损坏 JSON、超过 512KiB 的负例行为明确。

## 待集成者实机核验

- 停止游戏与 Studio 后统一构建、执行 CI。重开八节点，新截图中的状态时间戳、FPS、场景、导航回执应与磁盘一致；不要使用已证实可能缓存旧值的 UIA 文本作为唯一依据。
- 实际导航、停止保存、快照恢复期间核对新 state.write 日志。真实 ACL 拒绝仍应有可见错误，不改权限或把错误静默当成功。
- 检查 File.Replace 与短重试后的实际并发运行结果；此修复不保证其他进程拒绝 Delete 共享或永久权限错误时仍能写成功。

集成日志`artifacts/dawn/qa-studio-io-*-20261021.log`；实机场景与两个新session见`QA_STUDIO_DAWN_20261021.md`。未执行的额外临时探针不作证据；通过的是实际生产读写路径的上述4项测试。
