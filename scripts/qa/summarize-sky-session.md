# 离线统计实机操作日志

`node scripts/qa/summarize-sky-session.mjs session-a.jsonl session-b.jsonl`：每个文件代表一个独立运行，按命令行顺序输出各运行的 JSON 汇总，不打印路径、截图标识或截图内容。单个输入文件上限 4 MiB，超出会拒绝。输入支持 schema 2 JSON 数组和逐行 JSON；记录必须按同一 recorder 的 sequence 递增，混入非递增序列会拒绝。sequence 间隔可能意味着记录丢失，不能据此推断完整采样。

输出分别汇总观察耗时、上次观察结束至输入调用前的间隔、输入 API 耗时和随后的画面刷新耗时（毫秒），包含有效数、中位数、范围与未知数。统计包含失败调用的已知耗时，失败按记录的 `failurePhase` 另列；`unknownOutcome` 是记录结果未知的数量，不能等同游戏内失败或成功次数。输入 API 返回不代表游戏已响应，刷新成功不证明期望状态已发生；该工具不能推断真实战斗结果或 AI 效率。

`observationUsability` 只统计完成的观察或刷新中，记录器标记为可用、不可用或缺少布尔标志的数量；失败结果另计入 `unknownOutcome`。该字段不证明画面内容符合预期。决策间隔包含日志写入和调用间等待，并非纯推理时间。

新版记录器的输入记录含 `observationSequence`，指向它实际使用的同一记录器上一次观察或刷新的序号；旧日志可能没有该字段。它不含截图标识，不能证明来源条目成功写入、会话未混合或游戏状态正确，仍需核验日志与操作记录。

`sourceObservationLink` 对输入记录分别计数：本文件中找到更早且标记可用的来源为 `resolved`；有序号但找不到或不符合上述条件为 `unresolved`；缺少有效序号为 `unavailable`。这只能发现部分缺失与不一致，不能证明记录确属同一会话，也不能证明游戏操作成功。

运行 `node --test scripts/qa/summarize-sky-session.test.mjs` 可验证统计，无需 GUI、游戏、构建或新依赖。不要将不同运行的记录拼成一个文件；工具无法证明 session 身份、窗口状态、日志未丢失或来源真实性，试验记录与人工核实仍由执行者负责。
