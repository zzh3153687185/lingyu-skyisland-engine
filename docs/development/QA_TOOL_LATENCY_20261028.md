# AI实机操作耗时记录候选

这是INFRA / RESEARCH的小型采样工具，对应研究台账R01的实时操作延迟。它不自主选择窗口、坐标或动作，不循环玩游戏，不发送文本，不接触认证、网络或存档。游戏仍是协作方法的验证载体；工具时序不能替代展示质量、玩家体验和人工Review。

## 使用边界

`scripts/qa/sky-session-recorder.mjs`只包装官方`sky.get_window_state`、`sky.click`和`sky.press_key`。调用者先按computer-use技能初始化`@oai/sky`，从实际返回对象选定唯一合法目标窗口，确认截图确为目标、电脑可用及本次安全守护，再把真实`sky`传入。模块检查窗口形状及后续身份相等，不宣称能证明对象来源或截图内容正确。

保留技能规定的两cell节奏：第一cell观察并停下，人工/模型读取画面；第二cell只做一个已决定动作并立即刷新。不连续拼接多个输入，不自动重试。任何绕过模块的输入、焦点/布局改变或其他工具交互后，调用`invalidate()`，在新cell重新观察。

以下例子中的 `engineRepoRoot` 必须指向**包含本记录器版本的实际引擎工作树根目录**。默认读取 `nodeRepl.cwd`；若当前目录是协调仓、其他版本或失效目录，请先把该变量改成目标引擎工作树的绝对路径。导入前检查文件是否存在，并通过 `pathToFileURL` 处理空格、中文和平台路径，不依赖某台电脑的盘符或目录联接。请先按当前环境初始化 `sky` 并选出唯一的真实 `studio` 窗口；本例只展示记录器使用，不代替窗口身份和用户占用检查。

```js
globalThis.engineRepoRoot = nodeRepl.cwd; // 若非目标引擎工作树根目录，改为它的绝对路径。
globalThis.nodePath = await import('node:path');
if (!nodePath.isAbsolute(engineRepoRoot)) throw new Error('请填写引擎工作树根目录的绝对路径');
globalThis.recorderPath = nodePath.join(engineRepoRoot, 'scripts', 'qa', 'sky-session-recorder.mjs');
await (await import('node:fs/promises')).access(recorderPath);
globalThis.recorderUrl = (await import('node:url')).pathToFileURL(recorderPath).href;
globalThis.createRecorder = (await import(recorderUrl)).createSkySessionRecorder;
globalThis.latencyRecords = [];
globalThis.recorder = createRecorder({
  sky,
  sink: record => { latencyRecords.push(record); },
  tags: { version: '填写实际构建', mode: '填写实际模式', resolution: '填写实测尺寸', scenario: 'Studio-summary' },
});
// cell 1：先观察，读完输出后停止。
globalThis.sample = await recorder.observe(studio, { include_screenshot: true, include_text: true });
nodeRepl.write(sample.state.accessibility?.tree ?? '');
```

另一个cell，填刚才实际观察到的索引（不照抄示例数字）：

```js
globalThis.sample = await recorder.click({ state: sample.state, element_index: observedIndex }, { include_screenshot: true, include_text: true });
nodeRepl.write(JSON.stringify({ timing: sample.record, logStatus: sample.logStatus }));
```

坐标动作必须同时给当前截图的`screenshotId`、`x`、`y`。按键接口为`recorder.pressKey({ state: sample.state, key: 'Escape' }, refreshOptions)`，拒绝Windows/Meta快捷键。模块只提供这三种主动调用及`invalidate()`；没有调度器、自动恢复或键鼠后台线程。

### 可选的过期观察保护

创建 recorder 时，调用者可额外提供 `maxDecisionGapMs: limitChosenByCaller`，其中值为自行决定的有限、非负毫秒数；不提供时保持原有行为，不自动设定阈值。输入前从上次观察或刷新完成的 monotonic 时间计算间隔，恰好等于阈值允许，超过阈值或时钟回退、无法得到有效间隔时拒绝。拒绝会使旧观察失效，必须重新观察和判断；它发生在调用 sky 输入 API 之前，不会发送点击或按键，也不会自动刷新或重试。

拒绝记录为 `outcome='rejected-before-input'`、`inputAttempted=false`、`inputOutcome='not-attempted'`，包含阈值、可测决策间隔、来源序号及拒绝原因；`decision-gap-unknown` 表示时间不可测，`stale-observation` 表示超过阈值。sink 出错仍以 `logStatus='failed'` 披露，调用者应保留错误中的记录。此保护只避免根据超过调用者阈值的观察发送输入，不降低工具或模型延迟；即使没有超过阈值，画面也可能已变化，API 返回不证明游戏已响应。调用者仍须核对画面和结果，焦点/布局变动仍需主动 invalidate。

不论阈值是否启用，调用者注入的时钟读数异常或类型无效时，不发送新输入；若发生在输入前，记录 `clock-unavailable` 的未尝试拒绝，若发生在观察时则报告 `failurePhase='clock'` 并要求重新观察。若输入 API 已返回后时钟才失效，保留 `inputAttempted=true` 与 `api-acknowledged`，不自动重试；实际游戏效果仍未知。不可测的时间为 null，锁会释放，旧观察不可复用。

启用阈值时，还会检查每次观察、输入 API 及随后的刷新各自的起止单调时间：回退或无法计算时不产生可用于下一次输入的观察。观察阶段异常不会发送输入；输入或刷新阶段异常无法撤销已发输入，应依据实际 API 返回保留 `inputOutcome`，并重新观察。未启用阈值时，有限时钟回退仍沿用原有行为：该耗时记为 null，不能将其解释为零耗时。

### 可选的日志接收等待上限（候选）

创建记录器时可显式设置 `sinkTimeoutMs` 为 `0..2147483647` 的整数毫秒；未设置时保持原来等待 sink 的行为。仅当提供了 sink 时生效。该选项限制记录器等待 **异步日志 sink** 的时间：超时返回 `logStatus='timeout-unknown'`，表示写入是否发生未知，不表示写入失败、取消或终止。调用者必须保留本次返回值或 `SkyRecorderError` 中的 `record` 和 `logStatus`，人工核对并标明日志可能缺失；不能因超时重复输入。

为避免单个 recorder 跟踪的未完成写入被反复累积，该写入未实际完成前，后续新事件不会再调用 sink，立即返回 `logStatus='blocked-pending'`；当前事件的 record 仍返回给调用者。先前写入迟到成功或失败后，后续事件才可再次尝试写入；两种结果都不会改变已经返回的 `timeout-unknown`。由于被阻挡事件没有自动补写，输出可能缺项，若调用者自行补写，可能改变顺序或产生重复，应按序号人工核对。迟到拒绝已由模块接收，不会自动重试或变成未处理的 Promise 拒绝。

以上“最多一个未完成写入”只适用于**同一个 recorder 实例所跟踪的 sink 返回值**，且前提是该返回的 Promise 确实代表写入结束。不同 recorder 的写入互不受控；如果 sink 启动后台任务后提前返回或 resolve，后续后台副作用仍可能累积、乱序，记录器无法侦测或约束。这是可用性保护，不是完整审计门禁：如果观察的 sink 超时而调用者忽略 `logStatus`，仍可能发送下一次输入，后续记录也可能被 `blocked-pending` 跳过。需要强制完整审计时，上层必须自行明确实现失败即停止、保留记录及重新观察的策略；本模块尚未提供这一门禁。

启用 `sinkTimeoutMs` 时，传给 sink 的 record 是独立深拷贝，内部用于下次记录的截图尺寸与返回给调用者的 record 也分别隔离；sink 迟到或调用者修改 record 不会更改已确认输入结果或内部 capture。该保护不改变传给调用者的真实 `state` 对象契约，也不代表画面没有变化。未启用超时时保留原来的共享 record 行为，不把它误写成已隔离。

该上限不终止同步阻塞的 JavaScript sink、不约束 `sky` 观察或输入 API、游戏进程、调度暂停或硬件状态；超时后的观察不自动证明画面仍有效，布局或焦点变化仍需 `invalidate()`、重新观察并判断。输入 API 已返回时保留 `api-acknowledged`，不称为游戏已响应；失败路径同样保留原始输入结果。`observationUsable` 依旧是捕获完成时的状态，不是稍后交付时画面仍然有效的证明。

候选本地验证：`node --unhandled-rejections=strict --test scripts/qa/sky-session-recorder.test.mjs scripts/qa/summarize-sky-session.test.mjs` 共 55 项通过；测试使用假 sky 和受控 Promise，包括迟到成功/失败尝试修改确认输入、嵌套截图尺寸以及调用者返回记录、未完成写入期间的后续事件和旧图拒绝。尚无真实 sky、游戏或远端 CI 的该候选证据，不以本地测试代替人工 Review。

## 记录内容与解释

10/28后续候选升级schemaVersion=2：`capture`只保存本次sky返回的截图数及各帧width/height，`observationCapture`保存该次输入所依据的旧观察尺寸，坐标输入另记所选截图的`inputFrame`。大小缺失/无效保持null，刷新失败时新capture仍null；最多保存16帧尺寸并标记截断，不保存截图ID、URL、内容或其他字段。旧schema1日志保持原样，不回填。

这些字段是**sky捕获图的逻辑边界**，不是游戏backbuffer、物理屏幕、DPI或渲染分辨率。调用者的resolution标签仍是声明，不随窗口自动改写，不能与实际capture混为一项；版本/模式也仍需另外核对。它补的是R20所见标签失效的观测缺口，没有自动识别画面内容、加速操作或消除实时控制间隔。

该升级本机14/14检查通过，另有实际游戏5条观察/输入采样，完整记录了小→大→小窗口尺寸及关闭后的capture=null；见[尺寸采样QA](QA_CAPTURE_METADATA_20261028.md)。下方8项与旧5步数字保留原时点，不倒改历史记录。

后续失效竞态修正：`invalidate()`增加代次，截图或输入后刷新尚未返回时作废，迟到的结果不能重新成为可输入观察。`observationUsable`表示捕获完成时是否接受该观察；调用者仍须通过记录器做下一步检查。它不会撤回已发出的输入，也不会省略其后刷新；捕获结果可供核实，失效后必须新cell重新observe。新增两个受控Promise回归，Node总16/16本机通过；真实UI补验另记，旧14项及历史日志不回填。

- 每次操作记录UTC、monotonic起止、操作类别、窗口ID、应用basename以及显式标签。白名单标签为version/build/mode/resolution/scenario，不自动推测版本、分辨率、模式或暂停状态。
- `observeMs`是一次观察API耗时；`decisionGapMs`是前一次返回观察到输入调用开始的间隔，包含模型、工具传输、记录写出和外部等待，**不能称纯模型推理时间**。
- `inputApiMs`是一个输入API的等待时间，不证明游戏已经采纳动作；`refreshMs`是随后的刷新API耗时。`api-acknowledged`只表示API已正常返回，实际效果还需读取新画面和游戏诊断。
- 默认不记录输入键值、坐标、索引、窗口标题、完整进程路径、异常消息、屏幕文本、截图payload、会话JSON或token。sink由调用者提供，模块自身不读写磁盘和网络；调用者不得在标签或sink中加入凭据。截图仍由官方sky正常返回供当次观察，模块不会复制截图进日志。
- 输入开始前旧state立即失效。输入失败或刷新失败均抛`SkyRecorderError`，`retrySafe=false`、`state=null`，记录失败阶段；输入API失败时结果未知，刷新失败时保留API已返回这一事实但应用效果仍未知。必须新cell观察后重新判断，不能复用旧坐标。
- sink失败单独以`logStatus='failed'`返回/附在错误上，不重试输入，不把已发生输入说成没有发送。若输入与sink同时失败，错误仍保留`inputOutcome='unknown'`。成功刷新但sink失败仍有新state，操作者须保存返回的record或明确标记证据缺失。
- 缺少/旧观察、截图ID不符和并发操作在调用sky前拒绝。UTC可能被系统校时，耗时用monotonic；逆行或无效monotonic差值记null，不伪装成0。

## 验证与待采样

纯Node测试入口：`node --test scripts/qa/sky-session-recorder.test.mjs`，使用已有Node 20或更新运行时、固定时钟与合法形状的假sky，不安装npm依赖、不启动GUI、游戏或.NET。本机根复核8/8通过、退出0；CI另设相同检查，真实远端结果另记。这个QA脚本不影响普通游戏包的运行依赖。涵盖一个输入与紧接刷新、观察过期、输入/刷新失败失效、sink失败与未知结果、当前截图校验、敏感payload不进日志及并发拒绝。

2026-10-28实际使用已有runtime `C:/Users/97216/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/bin/node.exe` 执行上述入口：**8/8通过，退出0**，最后一轮约124ms。失败用例还核对输入失败的已耗API时间及刷新失败的已耗刷新时间，未知的是应用效果，不把已知等待时间抹成空白。没有安装依赖或访问真实sky。

本次子任务尚未进行真实GUI采样；根任务需要在实际新Studio界面采集3–5步，把真实构建/模式/尺寸和各条耗时记录附在此文或QA证据中。此处不预填延迟，不将假sky耗时当实测，更不据3–5步宣称整体效率提高。

## 根实机采样补记

2026-10-28 09:50，工作台为Dawn66ce587本机构建的Release；电脑空闲，WPF初始1280×850。按顺序实际打开版本菜单、选晨岛、打开节点菜单、选飞行准备、点击构建启动，前五次输入数据如下（毫秒，四舍五入）：

| 动作 | 观察结束到输入 | 输入API | 随后刷新 |
| --- | ---: | ---: | ---: |
| 打开版本 | 3925 | 123 | 264 |
| 选择晨岛 | 3517 | 121 | 163 |
| 打开节点 | 4321 | 121 | 275 |
| 选择节点 | 4184 | 121 | 163 |
| 构建并启动 | 5017 | 121 | 576 |

这是单次小样本描述，不代表均值、效率改善或纯推理耗时；点击构建的API返回也不等于异步构建已完成。随后真实游戏两次恢复和木→铜刃→空槽操作的日志另留在Dawn `docs/development/evidence/20261028/equipment/input-timing.jsonl`。结束时共34条观察/输入记录，两个调用者各有独立sequence，联合键应含scenario，不能只用sequence去重。

关闭工具那次输入API已返回、刷新失败（目标窗口已经不存在）；记录保留unknown及refresh阶段，另用实际窗口列表/进程退出核实关闭，不重发点击。它是“输入结果与观测结果分开”的真实案例，不是游戏崩溃。

**标签限制**：本次工作台标签在初始化后没有随尺寸改变；后续最小窗口调整的记录仍带初始尺寸标签，因此不能据该标签宣称当时仍1280×850。只以上表前五步作同尺寸样本；其余尺寸以相应截图和调整记录为准。后续操作者改变尺寸、模式或版本后必须作废旧观察，并创建带新标签的记录器，不能把自填标签当自动测量或事后改原始日志。

数据足以表明本次几个简单交互也存在秒级观察—输入间隔，不能回填为此前QA13未采样步骤的延迟，不能证明全部实时游戏不可由AI测试；默认Release连续节奏仍需独立验收。

## 2026-11-09 过期观察保护真实安全菜单验证

候选源码 `8fccc7773d69be01ce6a6432f4089b6e8288ecfc`，使用已恢复的 `774ab04` 自包含 Release 游戏包与单独普通测试副本，在标题和开场安全画面通过真实 `sky` 操作。日志不含截图内容、坐标、窗口标题或完整路径。

- 阈值 1000ms，观察后间隔 13322.95ms，试图点击新游戏：保护报告 `rejected-before-input`、`stale-observation`、`inputAttempted=false`，随后重新观察仍在标题；见 [拒绝证据](evidence/20261109/stale-guard/expired.jsonl)。
- 独立记录器阈值 60000ms，观察后间隔 14071.02ms，点击继续旅程：输入 API 已确认，新画面实际进入开场对白；见 [时限内证据](evidence/20261109/stale-guard/within-limit.jsonl)。数值仅为测试条件，不是推荐的通用安全阈值。

日志落盘成功，窗口请求正常关闭并确认游戏进程退出。该测试只证明这两次安全菜单路径；不说明时间阈值能发现所有画面变化或实现实时战斗，不替代受击、焦点丢失、游戏内真实响应或人工审查。

## 可选审计门禁候选：记录不完整后锁定后续输入

`createSkySessionRecorder` 的 `requireAudit` 默认 `false`；显式设为 `true` 时，必须同时提供 `sink` 和 `sinkTimeoutMs`。记录器返回的任何 `logStatus` 如果不是 `written`，就把本记录器永久置为审计锁定，作废现有观察；之后 `click` / `pressKey` 会在调用 sky 前拒绝，并在错误上给出 `auditLocked=true`、`inputAttempted=false`、`retrySafe=false`。`isAuditLocked()` 可检查该状态。继续调用 `observe` 仅供检查；即便后续记录写入成功，或此前异步写入迟到完成、`invalidate()` 被调用，也不能自动解除锁定。

调用方必须保留导致锁定的返回值或 `SkyRecorderError` 的原始 `record` 和 `logStatus`，停止本轮并将证据不完整标记为不可评估；核对结果、明确处理缺失或重复记录后，才可由负责人决定是否创建新 recorder 开始新一轮，并重新观察。新 recorder 是独立实例，不会自动修复或补齐先前记录；不能将旧结果伪装成完整日志。**该门禁只拦截通过该 recorder 的后续输入**，不能阻止调用者直接使用 sky、另建实例或外部程序操作。

这是事后写入保护：如果日志在一次输入已发生后失败或超时，门禁无法撤销该输入、不能证明应用已执行，也不能保证 sink 已持久化或取消迟到副作用；原结果仍保留 `api-acknowledged` 或 `unknown`，不得自动重放。sink 返回的 Promise 必须真实代表写入完成；同步阻塞、提前 resolve、其他 recorder、sky 自身卡住或游戏状态变化不受此功能覆盖。未启用 `requireAudit` 保持现有默认行为；没有人工核验、真实 GUI / 游戏试验或针对生产审计的安全保证。

本机受控假 sky / Promise 的严格 Node 回归覆盖：观察写入失败时零输入、已经发生输入后的超时、迟到成功/失败不自动解锁、并发与失效、正常写入允许输入，以及异常输入的结果不被日志失败掩盖。测试仅证明上述脚本边界，远端与真实场景另记。

`observationUsable` 保留既有含义：**采样完成那一刻**观察是否可用，并不预见其后日志写入的结果。因此，首次采样完成后 sink 失败或超时，返回的 `record.observationUsable` 仍可为 `true`，但外层结果会给出 `auditLocked=true`，旧观察已被作废且任何输入都拒绝。门禁锁定后新采样的 `record.observationUsable=false`；在启用门禁的成功返回值及相关 `SkyRecorderError` 上，`auditLocked` 表示返回时的门禁状态。未启用门禁的返回格式保持原样。

**汇总边界**：发送到 sink 的记录快照是在 sink 返回或超时之前构造的，不能含有事后才知道的返回状态。如果该写入超时后迟到成功，日志中可能有采样时 `observationUsable=true` 的条目，而返回结果已报告 `auditLocked=true`；不能事后假称已同步修改持久记录。必须另行保留结果侧的 `logStatus` / `auditLocked`，和原日志一起交接；若结果侧证据缺失则整轮不可评估。现有汇总器只处理记录流，不知道返回时门禁状态，其“观察可用”统计只指采样当时，不能证明后续输入被允许或审计完整。
